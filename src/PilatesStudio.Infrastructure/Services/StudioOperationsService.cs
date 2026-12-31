using System.Net;
using System.Text;
using PilatesStudio.Application.DTOs;
using PilatesStudio.Application.Interfaces;
using PilatesStudio.Application.Security;
using PilatesStudio.Domain.Entities;
using PilatesStudio.Domain.Enums;
using PilatesStudio.Domain.Rules;

namespace PilatesStudio.Infrastructure.Services;

/// <summary>
/// Triển khai toàn bộ nghiệp vụ Bước 5 & Bước 6:
/// - Module 4: Đăng ký gói tập & Thu học phí trực tiếp (Không giỏ hàng), Công nợ, Hoàn tiền, Đối soát
/// - Module 5: Quản lý HLV, Chấm công, Dạy thay 2 bước, Bảng lương & Hoa hồng
/// - Module 6: Thông báo (Template đa ngôn ngữ, Giờ yên tĩnh 22:00-07:00, Nhật ký & Chi phí)
/// - Module 7: Dashboard theo vai trò & Báo cáo doanh thu thu về vs ghi nhận
/// </summary>
public sealed class StudioOperationsService : IStudioOperationsService
{
    private readonly InMemoryStudioStore _store;
    private readonly ICurrentUserContext _user;
    private readonly ICrmAndPackageService _crmPkg;

    public StudioOperationsService(InMemoryStudioStore store, ICurrentUserContext user, ICrmAndPackageService crmPkg)
    {
        _store = store;
        _user = user;
        _crmPkg = crmPkg;
    }

    // =========================================================================
    // MODULE 4: ĐĂNG KÝ GÓI TẬP, THU HỌC PHÍ & QUẢN LÝ VOUCHER (PS-01..PS-14)
    // =========================================================================

    private static string EffectiveCampaignKey(Voucher v) =>
        !string.IsNullOrWhiteSpace(v.CampaignKey) ? v.CampaignKey : v.Id;

    private static string EffectiveCampaignName(Voucher v) =>
        !string.IsNullOrWhiteSpace(v.CampaignName) ? v.CampaignName : v.Name;

    public IReadOnlyList<Voucher> GetVouchers(VoucherUsageType? usageType = null, string? statusFilter = null, string? searchKeyword = null)
    {
        PermissionMatrix.EnforceRead(_user.CurrentRole, AppFeature.VoucherManagement, "Quản lý Voucher (Chỉ Quản lý)");
        var today = DateOnly.FromDateTime(_user.SimulatedNow.DateTime);
        var query = _store.Vouchers.AsEnumerable();

        if (usageType.HasValue)
            query = query.Where(v => v.UsageType == usageType.Value);

        if (!string.IsNullOrWhiteSpace(statusFilter) && statusFilter != "All")
        {
            if (Enum.TryParse<VoucherStatus>(statusFilter, out var st))
                query = query.Where(v => v.ComputeStatus(today) == st);
        }

        if (!string.IsNullOrWhiteSpace(searchKeyword))
        {
            var kw = searchKeyword.Trim();
            query = query.Where(v => v.Code.Contains(kw, StringComparison.OrdinalIgnoreCase)
                                  || v.Name.Contains(kw, StringComparison.OrdinalIgnoreCase)
                                  || v.CampaignName.Contains(kw, StringComparison.OrdinalIgnoreCase));
        }

        return query.OrderByDescending(v => v.CreatedAtUtc).ToList();
    }

    public IReadOnlyList<VoucherGroupSummaryDto> GetVoucherGroups(VoucherUsageType? usageType = null, string? statusFilter = null, string? searchKeyword = null)
    {
        PermissionMatrix.EnforceRead(_user.CurrentRole, AppFeature.VoucherManagement, "Quản lý Voucher (Chỉ Quản lý)");
        var today = DateOnly.FromDateTime(_user.SimulatedNow.DateTime);

        var groups = _store.Vouchers
            .GroupBy(EffectiveCampaignKey, StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                var list = g.OrderBy(x => x.CreatedAtUtc).ToList();
                var rep = list[0];
                int usedCount;
                int unusedCount;
                int availableToDispense;
                int dispensedPending;

                if (rep.UsageType == VoucherUsageType.SingleUse)
                {
                    usedCount = list.Count(v => v.UsedCount >= 1);
                    unusedCount = list.Count(v => v.UsedCount == 0);
                    availableToDispense = list.Count(v => v.ComputeStatus(today) == VoucherStatus.Active && !v.IsDispensed);
                    dispensedPending = list.Count(v => v.ComputeStatus(today) == VoucherStatus.Active && v.IsDispensed);
                }
                else
                {
                    usedCount = list.Sum(v => v.UsedCount);
                    unusedCount = list.Sum(v => v.RemainingUses);
                    availableToDispense = list.Count(v => v.ComputeStatus(today) == VoucherStatus.Active);
                    dispensedPending = 0;
                }

                VoucherStatus groupStatus;
                if (list.All(v => v.IsLocked))
                    groupStatus = VoucherStatus.Locked;
                else if (rep.UsageType == VoucherUsageType.SingleUse)
                {
                    if (availableToDispense > 0 || dispensedPending > 0) groupStatus = VoucherStatus.Active;
                    else if (usedCount == list.Count) groupStatus = VoucherStatus.UsedUp;
                    else if (list.All(v => today > v.ValidUntil)) groupStatus = VoucherStatus.Expired;
                    else groupStatus = rep.ComputeStatus(today);
                }
                else
                {
                    groupStatus = rep.ComputeStatus(today);
                }

                return new VoucherGroupSummaryDto(
                    CampaignKey: g.Key,
                    CampaignName: EffectiveCampaignName(rep),
                    RepresentativeVoucherId: rep.Id,
                    UsageType: rep.UsageType,
                    DiscountType: rep.DiscountType,
                    DiscountValue: rep.DiscountValue,
                    MaxDiscountVnd: rep.MaxDiscountVnd,
                    MinTuitionVnd: rep.MinTuitionVnd,
                    ValidFrom: rep.ValidFrom,
                    ValidUntil: rep.ValidUntil,
                    ApplicableFormat: rep.ApplicableFormat,
                    OnlyForNewMembers: rep.OnlyForNewMembers,
                    MaxUsesPerMember: rep.MaxUsesPerMember,
                    TotalCodeCount: list.Count,
                    UsedCount: usedCount,
                    UnusedCount: unusedCount,
                    AvailableToDispenseCount: availableToDispense,
                    DispensedPendingCount: dispensedPending,
                    Status: groupStatus,
                    IsLocked: list.All(v => v.IsLocked),
                    CreatedAtUtc: list.Max(v => v.CreatedAtUtc));
            })
            .AsEnumerable();

        if (usageType.HasValue)
            groups = groups.Where(g => g.UsageType == usageType.Value);

        if (!string.IsNullOrWhiteSpace(statusFilter) && statusFilter != "All")
        {
            if (Enum.TryParse<VoucherStatus>(statusFilter, out var st))
                groups = groups.Where(g => g.Status == st);
        }

        if (!string.IsNullOrWhiteSpace(searchKeyword))
        {
            var kw = searchKeyword.Trim();
            var matchedKeys = _store.Vouchers
                .Where(v => v.Code.Contains(kw, StringComparison.OrdinalIgnoreCase)
                         || v.Name.Contains(kw, StringComparison.OrdinalIgnoreCase)
                         || v.CampaignName.Contains(kw, StringComparison.OrdinalIgnoreCase))
                .Select(EffectiveCampaignKey)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            groups = groups.Where(g => g.CampaignName.Contains(kw, StringComparison.OrdinalIgnoreCase) || matchedKeys.Contains(g.CampaignKey));
        }

        return groups.OrderByDescending(g => g.CreatedAtUtc).ToList();
    }

    public IReadOnlyList<Voucher> GetAvailableVouchersForRegistration()
    {
        var today = DateOnly.FromDateTime(_user.SimulatedNow.DateTime);
        return _store.Vouchers
            .Where(v => v.UsageType == VoucherUsageType.MultiUse && v.ComputeStatus(today) == VoucherStatus.Active)
            .OrderBy(v => v.Code)
            .ToList();
    }

    public IReadOnlyList<VoucherRedemption> GetVoucherRedemptions(string? voucherId = null, string? campaignKey = null)
    {
        PermissionMatrix.EnforceRead(_user.CurrentRole, AppFeature.VoucherManagement, "Lịch sử sử dụng Voucher");
        var q = _store.VoucherRedemptions.AsEnumerable();
        if (!string.IsNullOrWhiteSpace(voucherId))
            q = q.Where(r => r.VoucherId == voucherId);
        if (!string.IsNullOrWhiteSpace(campaignKey))
        {
            var voucherIds = _store.Vouchers
                .Where(v => EffectiveCampaignKey(v).Equals(campaignKey, StringComparison.OrdinalIgnoreCase))
                .Select(v => v.Id)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            q = q.Where(r => voucherIds.Contains(r.VoucherId));
        }
        return q.OrderByDescending(r => r.RedeemedAtUtc).ToList();
    }

    public VoucherValidationResultDto ValidateVoucher(string? voucherCode, string packageDefinitionId, string? memberId = null)
    {
        var def = _store.PackageDefinitions.FirstOrDefault(p => p.Id == packageDefinitionId);
        if (def is null)
            return new VoucherValidationResultDto(false, 0, "Chưa chọn gói tập.");

        if (string.IsNullOrWhiteSpace(voucherCode))
            return new VoucherValidationResultDto(true, 0, "Không áp mã voucher.");

        var cleanCode = voucherCode.Trim().ToUpperInvariant();
        var voucher = _store.Vouchers.FirstOrDefault(v => v.Code.Equals(cleanCode, StringComparison.OrdinalIgnoreCase));
        if (voucher is null)
            return new VoucherValidationResultDto(false, 0, $"Mã voucher '{cleanCode}' không tồn tại.");

        var today = DateOnly.FromDateTime(_user.SimulatedNow.DateTime);
        if (voucher.IsLocked)
            return new VoucherValidationResultDto(false, 0, $"Mã voucher '{voucher.Code}' đã bị Quản lý khóa tạm thời ({voucher.LockReason}).", voucher);

        if (today < voucher.ValidFrom)
            return new VoucherValidationResultDto(false, 0, $"Mã voucher '{voucher.Code}' chưa tới ngày hiệu lực ({voucher.ValidFrom:dd/MM/yyyy}).", voucher);

        if (today > voucher.ValidUntil)
            return new VoucherValidationResultDto(false, 0, $"Mã voucher '{voucher.Code}' đã hết hạn từ {voucher.ValidUntil:dd/MM/yyyy}.", voucher);

        if (voucher.UsageType == VoucherUsageType.SingleUse && voucher.UsedCount >= 1)
            return new VoucherValidationResultDto(false, 0, $"Mã voucher dùng 1 lần '{voucher.Code}' đã được sử dụng hết lượt (1/1).", voucher);

        if (voucher.UsedCount >= voucher.MaxTotalUses)
            return new VoucherValidationResultDto(false, 0, $"Mã voucher '{voucher.Code}' đã hết tổng số lượt sử dụng ({voucher.UsedCount}/{voucher.MaxTotalUses}).", voucher);

        if (def.PriceVnd < voucher.MinTuitionVnd)
            return new VoucherValidationResultDto(false, 0, $"Mã '{voucher.Code}' yêu cầu học phí gói tối thiểu {voucher.MinTuitionVnd:N0} đ.", voucher);

        if (voucher.ApplicableFormat.HasValue && voucher.ApplicableFormat.Value != def.Format)
            return new VoucherValidationResultDto(false, 0, $"Mã '{voucher.Code}' chỉ áp dụng cho gói tập hình thức {ClassScheduleRules.FormatShort(voucher.ApplicableFormat.Value)} (Gói đang chọn là {ClassScheduleRules.FormatShort(def.Format)}).", voucher);

        if (!string.IsNullOrWhiteSpace(memberId))
        {
            var memberUsedCount = _store.VoucherRedemptions.Count(r => r.VoucherId == voucher.Id && r.MemberId == memberId);
            if (memberUsedCount >= voucher.MaxUsesPerMember)
                return new VoucherValidationResultDto(false, 0, $"Học viên này đã sử dụng mã '{voucher.Code}' đủ giới hạn ({memberUsedCount}/{voucher.MaxUsesPerMember} lần).", voucher);

            if (voucher.OnlyForNewMembers)
            {
                var hasAnyOrder = _store.RegistrationOrders.Any(o => o.MemberId == memberId);
                if (hasAnyOrder)
                    return new VoucherValidationResultDto(false, 0, $"Mã '{voucher.Code}' chỉ dành cho học viên đăng ký gói lần đầu.", voucher);
            }
        }

        long discount = voucher.DiscountType == VoucherDiscountType.Percent
            ? Math.Min(def.PriceVnd * voucher.DiscountValue / 100, voucher.MaxDiscountVnd > 0 ? voucher.MaxDiscountVnd : def.PriceVnd)
            : Math.Min(voucher.DiscountValue, def.PriceVnd);

        var typeLabel = voucher.UsageType == VoucherUsageType.SingleUse ? "1 mã dùng 1 lần" : $"Nhiều lần • Hạn {voucher.ValidUntil:dd/MM/yyyy}";
        return new VoucherValidationResultDto(
            true,
            discount,
            $"Hợp lệ ({typeLabel}): Giảm {discount:N0} đ – {voucher.Name}",
            voucher);
    }

    private string GenerateUniqueVoucherCodeUnsafe(string? prefix = null, HashSet<string>? reservedCodes = null)
    {
        const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"; // Bỏ O, 0, I, 1 tránh nhầm lẫn
        var cleanPrefix = string.IsNullOrWhiteSpace(prefix)
            ? "SORA"
            : Sanitize(prefix).ToUpperInvariant().Replace(" ", "");

        for (var attempt = 0; attempt < 40; attempt++)
        {
            var chars = new char[6];
            for (var i = 0; i < chars.Length; i++)
            {
                chars[i] = alphabet[Random.Shared.Next(alphabet.Length)];
            }
            var candidate = $"{cleanPrefix}-{new string(chars)}";
            if (!_store.Vouchers.Any(v => v.Code.Equals(candidate, StringComparison.OrdinalIgnoreCase))
                && (reservedCodes is null || !reservedCodes.Contains(candidate)))
            {
                return candidate;
            }
        }
        return $"{cleanPrefix}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";
    }

    public string GenerateUniqueVoucherCode(string? prefix = null)
    {
        lock (_store.SyncLock)
        {
            return GenerateUniqueVoucherCodeUnsafe(prefix);
        }
    }

    public ServiceResult<string> CreateOrUpdateVoucher(CreateOrUpdateVoucherRequest req)
    {
        try
        {
            if (!_user.IsAuthenticated)
                return ServiceResult<string>.Fail("Vui lòng đăng nhập để quản lý voucher.");
            PermissionMatrix.EnforceWrite(_user.CurrentRole, AppFeature.VoucherManagement, "Tạo/Cập nhật Voucher");

            if (string.IsNullOrWhiteSpace(req.Name))
                return ServiceResult<string>.Fail("Tên chương trình ưu đãi là bắt buộc, vui lòng đặt tên chương trình.");

            if (req.DiscountValue <= 0)
                return ServiceResult<string>.Fail("Giá trị giảm giá phải lớn hơn 0.");

            if (req.DiscountType == VoucherDiscountType.Percent && req.DiscountValue > 100)
                return ServiceResult<string>.Fail("Tỷ lệ phần trăm giảm giá không được vượt quá 100%.");

            if (req.ValidUntil < req.ValidFrom)
                return ServiceResult<string>.Fail("Ngày kết thúc hiệu lực phải lớn hơn hoặc bằng ngày bắt đầu.");

            lock (_store.SyncLock)
            {
                if (string.IsNullOrWhiteSpace(req.Code))
                    req.Code = GenerateUniqueVoucherCodeUnsafe(req.UsageType == VoucherUsageType.SingleUse ? "VIP1" : "SORA");

                var cleanCode = Sanitize(req.Code).ToUpperInvariant().Replace(" ", "");
                var cleanName = Sanitize(req.Name);

                var duplicate = _store.Vouchers.FirstOrDefault(v =>
                    v.Code.Equals(cleanCode, StringComparison.OrdinalIgnoreCase) &&
                    v.Id != req.ExistingVoucherId);
                if (duplicate is not null)
                    return ServiceResult<string>.Fail($"Mã voucher '{cleanCode}' đã tồn tại trong hệ thống.");

                var maxTotal = req.UsageType == VoucherUsageType.SingleUse ? 1 : Math.Max(1, req.MaxTotalUses);
                var maxPerMember = req.UsageType == VoucherUsageType.SingleUse ? 1 : Math.Max(1, req.MaxUsesPerMember);

                if (string.IsNullOrWhiteSpace(req.ExistingVoucherId))
                {
                    var voucherId = $"vch-{Guid.NewGuid().ToString("N")[..6]}";
                    var voucher = new Voucher
                    {
                        Id = voucherId,
                        Code = cleanCode,
                        Name = cleanName,
                        CampaignKey = $"camp-{Guid.NewGuid().ToString("N")[..8]}",
                        CampaignName = cleanName,
                        UsageType = req.UsageType,
                        DiscountType = req.DiscountType,
                        DiscountValue = req.DiscountValue,
                        MaxDiscountVnd = req.DiscountType == VoucherDiscountType.FixedAmountVnd ? req.DiscountValue : Math.Max(0, req.MaxDiscountVnd),
                        MinTuitionVnd = Math.Max(0, req.MinTuitionVnd),
                        ValidFrom = req.ValidFrom,
                        ValidUntil = req.ValidUntil,
                        MaxTotalUses = maxTotal,
                        MaxUsesPerMember = maxPerMember,
                        ApplicableFormat = req.ApplicableFormat,
                        OnlyForNewMembers = req.OnlyForNewMembers,
                        IsDispensed = false,
                        CreatedBy = _user.CurrentActorName,
                        CreatedAtUtc = _user.SimulatedNow.ToUniversalTime()
                    };
                    _store.Vouchers.Insert(0, voucher);

                    RecordAudit(
                        "CREATE_VOUCHER",
                        "Voucher",
                        voucher.Id,
                        req.Reason,
                        "Trống",
                        $"{voucher.Code} ({voucher.UsageType}, Hạn {voucher.ValidFrom:dd/MM}–{voucher.ValidUntil:dd/MM/yyyy}, Max={voucher.MaxTotalUses})");

                    _store.MarkChanged("vouchers", "auditLogs");
                    return ServiceResult<string>.Ok(voucher.Id, $"Đã tạo chương trình '{voucher.CampaignName}' (Mã {voucher.Code}).");
                }
                else
                {
                    var existing = _store.Vouchers.FirstOrDefault(v => v.Id == req.ExistingVoucherId);
                    if (existing is null) return ServiceResult<string>.Fail("Không tìm thấy voucher cần sửa.");

                    var key = EffectiveCampaignKey(existing);
                    var siblings = _store.Vouchers
                        .Where(v => EffectiveCampaignKey(v).Equals(key, StringComparison.OrdinalIgnoreCase))
                        .ToList();

                    var before = $"{EffectiveCampaignName(existing)} | {existing.UsageType} | Exp={existing.ValidUntil:dd/MM/yyyy}";
                    if (siblings.Count == 1)
                    {
                        existing.Code = cleanCode;
                    }

                    foreach (var v in siblings)
                    {
                        v.Name = cleanName;
                        v.CampaignName = cleanName;
                        v.DiscountType = req.DiscountType;
                        v.DiscountValue = req.DiscountValue;
                        v.MaxDiscountVnd = req.DiscountType == VoucherDiscountType.FixedAmountVnd ? req.DiscountValue : Math.Max(0, req.MaxDiscountVnd);
                        v.MinTuitionVnd = Math.Max(0, req.MinTuitionVnd);
                        v.ValidFrom = req.ValidFrom;
                        v.ValidUntil = req.ValidUntil;
                        if (v.UsageType == VoucherUsageType.MultiUse)
                        {
                            v.MaxTotalUses = Math.Max(v.UsedCount, maxTotal);
                            v.MaxUsesPerMember = maxPerMember;
                        }
                        v.ApplicableFormat = req.ApplicableFormat;
                        v.OnlyForNewMembers = req.OnlyForNewMembers;
                    }

                    RecordAudit(
                        "UPDATE_VOUCHER",
                        "Voucher",
                        key,
                        req.Reason,
                        before,
                        $"{cleanName} ({siblings.Count} mã) | Exp={req.ValidUntil:dd/MM/yyyy}");

                    _store.MarkChanged("vouchers", "auditLogs");
                    return ServiceResult<string>.Ok(existing.Id, $"Đã cập nhật chương trình '{cleanName}' ({siblings.Count} mã).");
                }
            }
        }
        catch (SecurityAccessDeniedException ex)
        {
            return ServiceResult<string>.Fail(ex.Message);
        }
    }

    public ServiceResult<List<string>> GenerateSingleUseVoucherBatch(BatchCreateVoucherRequest req)
    {
        try
        {
            if (!_user.IsAuthenticated)
                return ServiceResult<List<string>>.Fail("Vui lòng đăng nhập để phát hành voucher.");
            PermissionMatrix.EnforceWrite(_user.CurrentRole, AppFeature.VoucherManagement, "Phát hành lô Voucher 1 lần");

            if (string.IsNullOrWhiteSpace(req.Name))
                return ServiceResult<List<string>>.Fail("Tên chương trình ưu đãi là bắt buộc, vui lòng đặt tên chương trình.");

            if (req.DiscountValue <= 0)
                return ServiceResult<List<string>>.Fail("Giá trị giảm giá phải lớn hơn 0.");

            if (req.DiscountType == VoucherDiscountType.Percent && req.DiscountValue > 100)
                return ServiceResult<List<string>>.Fail("Tỷ lệ phần trăm giảm giá không được vượt quá 100%.");

            if (req.ValidUntil < req.ValidFrom)
                return ServiceResult<List<string>>.Fail("Ngày hết hạn phải lớn hơn hoặc bằng ngày bắt đầu.");

            var count = Math.Clamp(req.Count, 1, 200);
            var prefix = string.IsNullOrWhiteSpace(req.Prefix)
                ? "VIP1"
                : Sanitize(req.Prefix).ToUpperInvariant().Replace(" ", "");
            var campaignName = Sanitize(req.Name);
            var campaignKey = $"camp-{Guid.NewGuid().ToString("N")[..8]}";

            var createdCodes = new List<string>(count);
            var reservedSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            lock (_store.SyncLock)
            {
                for (var i = 0; i < count; i++)
                {
                    var code = GenerateUniqueVoucherCodeUnsafe(prefix, reservedSet);
                    reservedSet.Add(code);

                    var voucher = new Voucher
                    {
                        Id = $"vch-{Guid.NewGuid().ToString("N")[..6]}",
                        Code = code,
                        Name = campaignName,
                        CampaignKey = campaignKey,
                        CampaignName = campaignName,
                        UsageType = VoucherUsageType.SingleUse,
                        DiscountType = req.DiscountType,
                        DiscountValue = req.DiscountValue,
                        MaxDiscountVnd = req.DiscountType == VoucherDiscountType.FixedAmountVnd ? req.DiscountValue : Math.Max(0, req.MaxDiscountVnd),
                        MinTuitionVnd = Math.Max(0, req.MinTuitionVnd),
                        ValidFrom = req.ValidFrom,
                        ValidUntil = req.ValidUntil,
                        MaxTotalUses = 1,
                        MaxUsesPerMember = 1,
                        ApplicableFormat = req.ApplicableFormat,
                        OnlyForNewMembers = req.OnlyForNewMembers,
                        IsDispensed = false,
                        CreatedBy = _user.CurrentActorName,
                        CreatedAtUtc = _user.SimulatedNow.ToUniversalTime()
                    };
                    _store.Vouchers.Insert(0, voucher);
                    createdCodes.Add(code);
                }

                RecordAudit(
                    "BATCH_CREATE_SINGLE_USE_VOUCHERS",
                    "Voucher",
                    campaignKey,
                    req.Reason,
                    "0 mã",
                    $"Tạo chương trình '{campaignName}': {createdCodes.Count} mã dùng 1 lần (tiền tố {prefix})");
            }

            _store.MarkChanged("vouchers", "auditLogs");
            return ServiceResult<List<string>>.Ok(createdCodes, $"Đã tạo thành công '{campaignName}' gồm {createdCodes.Count} mã tự sinh dùng 1 lần.");
        }
        catch (SecurityAccessDeniedException ex)
        {
            return ServiceResult<List<string>>.Fail(ex.Message);
        }
    }

    public ServiceResult<DispenseVoucherResultDto> DispenseVoucherCodes(string campaignKey, int count)
    {
        try
        {
            if (!_user.IsAuthenticated)
                return ServiceResult<DispenseVoucherResultDto>.Fail("Vui lòng đăng nhập để lấy mã voucher.");
            PermissionMatrix.EnforceWrite(_user.CurrentRole, AppFeature.VoucherManagement, "Lấy mã Voucher");

            if (count < 1)
                return ServiceResult<DispenseVoucherResultDto>.Fail("Số lượng mã cần lấy phải tối thiểu là 1.");

            lock (_store.SyncLock)
            {
                var today = DateOnly.FromDateTime(_user.SimulatedNow.DateTime);
                var group = _store.Vouchers
                    .Where(v => EffectiveCampaignKey(v).Equals(campaignKey, StringComparison.OrdinalIgnoreCase))
                    .ToList();

                if (group.Count == 0)
                    return ServiceResult<DispenseVoucherResultDto>.Fail("Không tìm thấy chương trình voucher.");

                var rep = group[0];
                var campaignName = EffectiveCampaignName(rep);

                if (rep.UsageType == VoucherUsageType.SingleUse)
                {
                    var available = group
                        .Where(v => v.ComputeStatus(today) == VoucherStatus.Active && !v.IsDispensed)
                        .OrderBy(v => v.CreatedAtUtc)
                        .ThenBy(v => v.Code, StringComparer.OrdinalIgnoreCase)
                        .ToList();

                    if (available.Count == 0)
                        return ServiceResult<DispenseVoucherResultDto>.Fail("Chương trình này đã hết mã chưa sử dụng khả dụng để lấy.");

                    if (count > available.Count)
                        return ServiceResult<DispenseVoucherResultDto>.Fail($"Số lượng yêu cầu ({count}) vượt quá số mã khả dụng còn lại ({available.Count}).");

                    var picked = available.Take(count).ToList();
                    var nowUtc = _user.SimulatedNow.ToUniversalTime();
                    var batchId = $"PHIEN-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";
                    foreach (var p in picked)
                    {
                        p.IsDispensed = true;
                        p.DispensedAtUtc = nowUtc;
                        p.DispensedBy = _user.CurrentActorName;
                        p.DispenseBatchId = batchId;
                    }

                    RecordAudit(
                        "DISPENSE_VOUCHER_CODES",
                        "Voucher",
                        campaignKey,
                        $"Lấy {picked.Count} mã chưa sử dụng từ '{campaignName}'",
                        $"Khả dụng={available.Count}",
                        $"Còn lại={available.Count - picked.Count}");

                    _store.MarkChanged("vouchers", "auditLogs");

                    var result = new DispenseVoucherResultDto(
                        campaignKey,
                        campaignName,
                        picked.Select(p => p.Code).ToList(),
                        available.Count - picked.Count,
                        VoucherUsageType.SingleUse,
                        rep.ValidUntil);
                    return ServiceResult<DispenseVoucherResultDto>.Ok(
                        result,
                        $"Đã lấy {picked.Count} mã chưa sử dụng từ '{campaignName}' (Còn {result.RemainingAvailableCount} mã khả dụng).");
                }
                else
                {
                    var available = group.Where(v => v.ComputeStatus(today) == VoucherStatus.Active).ToList();
                    if (available.Count == 0)
                        return ServiceResult<DispenseVoucherResultDto>.Fail("Mã voucher dùng nhiều lần này đã hết hạn, hết lượt hoặc đang bị khóa.");

                    if (count > available.Count)
                        return ServiceResult<DispenseVoucherResultDto>.Fail($"Chương trình dùng nhiều lần chỉ có {available.Count} mã dùng chung khả dụng (còn {available.Sum(v => v.RemainingUses)} lượt chưa dùng).");

                    var picked = available.Take(count).ToList();
                    var nowUtc = _user.SimulatedNow.ToUniversalTime();
                    var batchId = $"PHIEN-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";
                    foreach (var p in picked)
                    {
                        p.IsDispensed = true;
                        p.DispensedAtUtc = nowUtc;
                        p.DispensedBy = _user.CurrentActorName;
                        p.DispenseBatchId = batchId;
                    }
                    RecordAudit(
                        "DISPENSE_VOUCHER_CODES",
                        "Voucher",
                        campaignKey,
                        $"Lấy mã dùng nhiều lần từ '{campaignName}'",
                        $"Còn {available.Sum(v => v.RemainingUses)} lượt",
                        $"Đã lấy mã hiển thị cho Quản lý");

                    _store.MarkChanged("vouchers", "auditLogs");

                    var result = new DispenseVoucherResultDto(
                        campaignKey,
                        campaignName,
                        picked.Select(p => p.Code).ToList(),
                        available.Count,
                        VoucherUsageType.MultiUse,
                        rep.ValidUntil);
                    return ServiceResult<DispenseVoucherResultDto>.Ok(
                        result,
                        $"Đã lấy mã '{picked[0].Code}' (Còn {picked[0].RemainingUses} lượt chưa sử dụng).");
                }
            }
        }
        catch (SecurityAccessDeniedException ex)
        {
            return ServiceResult<DispenseVoucherResultDto>.Fail(ex.Message);
        }
    }

    public IReadOnlyList<VoucherDispenseSessionDto> GetVoucherDispenseSessions()
    {
        PermissionMatrix.EnforceRead(_user.CurrentRole, AppFeature.VoucherManagement, "Danh sách phiên lấy mã Voucher");
        lock (_store.SyncLock)
        {
            return _store.Vouchers
                .Where(v => v.IsDispensed)
                .GroupBy(v => !string.IsNullOrWhiteSpace(v.DispenseBatchId)
                    ? v.DispenseBatchId!
                    : $"{EffectiveCampaignKey(v)}|{(v.DispensedAtUtc ?? v.CreatedAtUtc).ToUnixTimeSeconds()}",
                    StringComparer.OrdinalIgnoreCase)
                .Select(grp =>
                {
                    var list = grp.OrderBy(v => v.Code, StringComparer.OrdinalIgnoreCase).ToList();
                    var rep = list[0];
                    var usedCount = rep.UsageType == VoucherUsageType.SingleUse
                        ? list.Count(v => v.UsedCount >= 1)
                        : list.Sum(v => v.UsedCount);
                    var unusedCount = rep.UsageType == VoucherUsageType.SingleUse
                        ? list.Count(v => v.UsedCount == 0)
                        : list.Sum(v => v.RemainingUses);

                    return new VoucherDispenseSessionDto(
                        SessionId: grp.Key,
                        CampaignKey: EffectiveCampaignKey(rep),
                        CampaignName: EffectiveCampaignName(rep),
                        UsageType: rep.UsageType,
                        DispensedAtUtc: rep.DispensedAtUtc ?? rep.CreatedAtUtc,
                        DispensedBy: string.IsNullOrWhiteSpace(rep.DispensedBy) ? "Quản lý" : rep.DispensedBy,
                        ValidUntil: rep.ValidUntil,
                        Codes: list.Select(v => v.Code).ToList(),
                        UsedCount: usedCount,
                        UnusedCount: unusedCount);
                })
                .OrderByDescending(s => s.DispensedAtUtc)
                .ToList();
        }
    }

    public ServiceResult<bool> ToggleVoucherLock(string voucherId, bool lockVoucher, string reason)
    {
        try
        {
            if (!_user.IsAuthenticated)
                return ServiceResult<bool>.Fail("Vui lòng đăng nhập.");
            PermissionMatrix.EnforceWrite(_user.CurrentRole, AppFeature.VoucherManagement, "Khóa / Mở khóa Voucher");
            if (string.IsNullOrWhiteSpace(reason))
                return ServiceResult<bool>.Fail("Vui lòng nhập lý do khi khóa hoặc mở khóa voucher.");

            lock (_store.SyncLock)
            {
                var voucher = _store.Vouchers.FirstOrDefault(v => v.Id == voucherId);
                if (voucher is null) return ServiceResult<bool>.Fail("Không tìm thấy voucher.");

                voucher.IsLocked = lockVoucher;
                voucher.LockReason = lockVoucher ? Sanitize(reason) : null;

                RecordAudit(
                    lockVoucher ? "LOCK_VOUCHER" : "UNLOCK_VOUCHER",
                    "Voucher",
                    voucher.Id,
                    reason,
                    lockVoucher ? "Active" : "Locked",
                    lockVoucher ? $"Locked ({voucher.Code})" : $"Active ({voucher.Code})");

                _store.MarkChanged("vouchers", "auditLogs");
                return ServiceResult<bool>.Ok(true, $"Đã {(lockVoucher ? "khóa tạm thời" : "mở khóa")} mã voucher '{voucher.Code}'.");
            }
        }
        catch (SecurityAccessDeniedException ex)
        {
            return ServiceResult<bool>.Fail(ex.Message);
        }
    }

    public ServiceResult<bool> ToggleVoucherGroupLock(string campaignKey, bool lockVoucher, string reason)
    {
        try
        {
            if (!_user.IsAuthenticated)
                return ServiceResult<bool>.Fail("Vui lòng đăng nhập.");
            PermissionMatrix.EnforceWrite(_user.CurrentRole, AppFeature.VoucherManagement, "Khóa / Mở khóa chương trình Voucher");
            if (string.IsNullOrWhiteSpace(reason))
                return ServiceResult<bool>.Fail("Vui lòng nhập lý do khi khóa hoặc mở khóa chương trình voucher.");

            lock (_store.SyncLock)
            {
                var items = _store.Vouchers
                    .Where(v => EffectiveCampaignKey(v).Equals(campaignKey, StringComparison.OrdinalIgnoreCase))
                    .ToList();
                if (items.Count == 0)
                    return ServiceResult<bool>.Fail("Không tìm thấy chương trình voucher.");

                foreach (var v in items)
                {
                    v.IsLocked = lockVoucher;
                    v.LockReason = lockVoucher ? Sanitize(reason) : null;
                }

                var campName = EffectiveCampaignName(items[0]);
                RecordAudit(
                    lockVoucher ? "LOCK_VOUCHER_GROUP" : "UNLOCK_VOUCHER_GROUP",
                    "Voucher",
                    campaignKey,
                    reason,
                    $"{items.Count} mã",
                    lockVoucher ? $"Locked ({campName})" : $"Active ({campName})");

                _store.MarkChanged("vouchers", "auditLogs");
                return ServiceResult<bool>.Ok(true, $"Đã {(lockVoucher ? "khóa tạm thời" : "mở khóa")} chương trình '{campName}' ({items.Count} mã).");
            }
        }
        catch (SecurityAccessDeniedException ex)
        {
            return ServiceResult<bool>.Fail(ex.Message);
        }
    }

    public byte[] ExportVouchersExcel(string? campaignKey = null, IReadOnlyList<string>? onlyCodes = null)
    {
        PermissionMatrix.EnforceRead(_user.CurrentRole, AppFeature.VoucherManagement, "Xuất Excel Voucher");

        List<Voucher> rows;
        Dictionary<string, VoucherRedemption> latestRedemptionByVoucherId;
        var today = DateOnly.FromDateTime(_user.SimulatedNow.DateTime);

        lock (_store.SyncLock)
        {
            var q = _store.Vouchers.AsEnumerable();
            if (!string.IsNullOrWhiteSpace(campaignKey))
                q = q.Where(v => EffectiveCampaignKey(v).Equals(campaignKey, StringComparison.OrdinalIgnoreCase));

            if (onlyCodes is { Count: > 0 })
            {
                var codeSet = onlyCodes.ToHashSet(StringComparer.OrdinalIgnoreCase);
                q = q.Where(v => codeSet.Contains(v.Code));
            }

            rows = q
                .OrderBy(EffectiveCampaignName)
                .ThenBy(v => v.UsedCount > 0 ? 1 : 0)
                .ThenBy(v => v.Code, StringComparer.OrdinalIgnoreCase)
                .ToList();

            latestRedemptionByVoucherId = _store.VoucherRedemptions
                .GroupBy(r => r.VoucherId)
                .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.RedeemedAtUtc).First());
        }

        var columns = new List<OpenXmlExcelBuilder.ExcelColumn>
        {
            new("STT", 7, i => i + 1),
            new("Chương trình ưu đãi", 32, i => EffectiveCampaignName(rows[i])),
            new("Mã Voucher", 20, i => rows[i].Code),
            new("Loại mã", 18, i => rows[i].UsageType == VoucherUsageType.SingleUse ? "Dùng 1 lần" : "Dùng nhiều lần"),
            new("Mức giảm", 20, i => rows[i].DiscountType == VoucherDiscountType.Percent
                ? $"{rows[i].DiscountValue}% (tối đa {rows[i].MaxDiscountVnd:N0}đ)"
                : $"{rows[i].DiscountValue:N0} đ"),
            new("Đơn tối thiểu", 16, i => rows[i].MinTuitionVnd > 0 ? $"{rows[i].MinTuitionVnd:N0} đ" : "Không giới hạn"),
            new("Hiệu lực từ", 14, i => rows[i].ValidFrom.ToString("dd/MM/yyyy")),
            new("Hết hạn", 14, i => rows[i].ValidUntil.ToString("dd/MM/yyyy")),
            new("Đã sử dụng / Chưa sử dụng", 24, i => rows[i].UsedCount > 0 ? "Đã sử dụng" : "Chưa sử dụng",
                StyleSelector: i => rows[i].UsedCount > 0 ? 3 : 2),
            new("Tình trạng lấy mã", 21, i => rows[i].UsageType == VoucherUsageType.MultiUse
                ? "Dùng chung"
                : (rows[i].IsDispensed ? "Đã lấy gửi khách" : "Chưa lấy (Khả dụng)")),
            new("Lượt đã dùng / Tối đa", 19, i => $"{rows[i].UsedCount} / {rows[i].MaxTotalUses}"),
            new("Trạng thái hiệu lực", 18, i => rows[i].ComputeStatus(today) switch
            {
                VoucherStatus.Active => "Đang hiệu lực",
                VoucherStatus.UsedUp => "Đã hết lượt",
                VoucherStatus.Expired => "Đã hết hạn",
                VoucherStatus.Locked => "Đã khóa",
                _ => rows[i].ComputeStatus(today).ToString()
            }),
            new("Học viên sử dụng gần nhất", 24, i => latestRedemptionByVoucherId.TryGetValue(rows[i].Id, out var r) ? r.MemberName : "-"),
            new("Thời điểm sử dụng", 19, i => latestRedemptionByVoucherId.TryGetValue(rows[i].Id, out var r)
                ? r.RedeemedAtUtc.ToOffset(TimeSpan.FromHours(7)).ToString("dd/MM/yyyy HH:mm")
                : "-")
        };

        return OpenXmlExcelBuilder.BuildSingleSheetWorkbook("Danh sach Voucher", rows.Count, columns);
    }

    // =========================================================================
    // ƯU ĐÃI TỰ ĐỘNG THEO TỪNG GÓI HOẶC TOÀN BỘ GÓI (STUDIO PROMOTIONS)
    // =========================================================================

    public IReadOnlyList<StudioPromotion> GetStudioPromotions(bool onlyActive = false)
    {
        var today = DateOnly.FromDateTime(_user.SimulatedNow.DateTime);
        lock (_store.SyncLock)
        {
            var q = _store.StudioPromotions.Where(p => !p.IsDeleted);
            if (onlyActive)
                q = q.Where(p => p.IsEffectiveOn(today));
            return q.OrderByDescending(p => p.IsActive).ThenByDescending(p => p.CreatedAtUtc).ToList();
        }
    }

    public StudioPromotion? GetBestActivePromotionForPackage(string packageDefinitionId)
    {
        var def = _store.PackageDefinitions.FirstOrDefault(p => p.Id == packageDefinitionId);
        if (def is null) return null;

        var today = DateOnly.FromDateTime(_user.SimulatedNow.DateTime);
        lock (_store.SyncLock)
        {
            return _store.StudioPromotions
                .Where(p => p.IsEffectiveOn(today)
                    && (p.ApplyToAllPackages
                        || string.IsNullOrWhiteSpace(p.TargetPackageDefinitionId)
                        || string.Equals(p.TargetPackageDefinitionId, packageDefinitionId, StringComparison.OrdinalIgnoreCase)))
                .OrderByDescending(p => p.CalculateDiscount(def.PriceVnd))
                .FirstOrDefault();
        }
    }

    public ServiceResult<string> SaveStudioPromotion(SaveStudioPromotionRequest req)
    {
        try
        {
            PermissionMatrix.EnforceWrite(_user.CurrentRole, AppFeature.VoucherManagement, "Tạo/cập nhật ưu đãi tự động theo gói");

            var cleanName = Sanitize(req.Name);
            if (string.IsNullOrWhiteSpace(cleanName))
                return ServiceResult<string>.Fail("Vui lòng nhập tên chương trình ưu đãi.");
            if (req.DiscountValue <= 0)
                return ServiceResult<string>.Fail("Mức giảm phải lớn hơn 0.");
            if (req.DiscountType == VoucherDiscountType.Percent && req.DiscountValue > 100)
                return ServiceResult<string>.Fail("Phần trăm giảm không được vượt quá 100%.");
            if (req.ValidFrom > req.ValidUntil)
                return ServiceResult<string>.Fail("Ngày bắt đầu ưu đãi không được sau ngày kết thúc.");
            if (!req.ApplyToAllPackages && string.IsNullOrWhiteSpace(req.TargetPackageDefinitionId))
                return ServiceResult<string>.Fail("Vui lòng chọn gói tập áp dụng hoặc chọn áp dụng cho tất cả gói.");

            var discountDesc = req.DiscountType == VoucherDiscountType.Percent
                ? $"giảm {req.DiscountValue}%" + (req.MaxDiscountVnd > 0 ? $" (tối đa {req.MaxDiscountVnd:N0} đ)" : "")
                : $"giảm {req.DiscountValue:N0} đ";

            lock (_store.SyncLock)
            {
                var targetPkgName = req.ApplyToAllPackages
                    ? "tất cả gói tập"
                    : (_store.PackageDefinitions.FirstOrDefault(p => p.Id == req.TargetPackageDefinitionId)?.Name ?? "gói tập đã chọn");

                var announcement = string.IsNullOrWhiteSpace(req.AnnouncementText)
                    ? $"SORA Pilates đang áp dụng chương trình '{cleanName}' ({discountDesc}) cho {targetPkgName} từ {req.ValidFrom:dd/MM/yyyy} đến {req.ValidUntil:dd/MM/yyyy}. Ưu đãi tự động trừ ngay khi đăng ký gói!"
                    : Sanitize(req.AnnouncementText);

                StudioPromotion promo;
                var isNew = string.IsNullOrWhiteSpace(req.ExistingPromotionId);
                if (isNew)
                {
                    promo = new StudioPromotion
                    {
                        Id = $"prm-{Guid.NewGuid().ToString("N")[..7]}",
                        Name = cleanName,
                        AnnouncementText = announcement,
                        ApplyToAllPackages = req.ApplyToAllPackages,
                        TargetPackageDefinitionId = req.ApplyToAllPackages ? null : req.TargetPackageDefinitionId,
                        DiscountType = req.DiscountType,
                        DiscountValue = req.DiscountValue,
                        MaxDiscountVnd = req.DiscountType == VoucherDiscountType.Percent ? Math.Max(0, req.MaxDiscountVnd) : req.DiscountValue,
                        ValidFrom = req.ValidFrom,
                        ValidUntil = req.ValidUntil,
                        IsActive = req.IsActive,
                        AllowStackWithVoucher = req.AllowStackWithVoucher,
                        CreatedBy = _user.CurrentActorName,
                        CreatedAtUtc = _user.SimulatedNow.ToUniversalTime()
                    };
                    _store.StudioPromotions.Insert(0, promo);
                }
                else
                {
                    var existing = _store.StudioPromotions.FirstOrDefault(p => p.Id == req.ExistingPromotionId);
                    if (existing is null) return ServiceResult<string>.Fail("Không tìm thấy chương trình ưu đãi.");

                    existing.Name = cleanName;
                    existing.AnnouncementText = announcement;
                    existing.ApplyToAllPackages = req.ApplyToAllPackages;
                    existing.TargetPackageDefinitionId = req.ApplyToAllPackages ? null : req.TargetPackageDefinitionId;
                    existing.DiscountType = req.DiscountType;
                    existing.DiscountValue = req.DiscountValue;
                    existing.MaxDiscountVnd = req.DiscountType == VoucherDiscountType.Percent ? Math.Max(0, req.MaxDiscountVnd) : req.DiscountValue;
                    existing.ValidFrom = req.ValidFrom;
                    existing.ValidUntil = req.ValidUntil;
                    existing.IsActive = req.IsActive;
                    existing.AllowStackWithVoucher = req.AllowStackWithVoucher;
                    existing.UpdatedBy = _user.CurrentActorName;
                    existing.UpdatedAtUtc = _user.SimulatedNow.ToUniversalTime();
                    promo = existing;
                }

                // Tùy chọn gửi thông báo tự động vào Hộp thư của toàn bộ học viên khi bật ưu đãi
                var notifiedCount = 0;
                if (req.BroadcastToMembers && promo.IsActive)
                {
                    var activeMembers = _store.Members.Where(m => !m.IsDeleted && m.BranchId == _user.CurrentBranchId).ToList();
                    foreach (var m in activeMembers)
                    {
                        _store.NotificationLogs.Insert(0, new NotificationLog
                        {
                            BranchId = _user.CurrentBranchId,
                            EventType = NotificationEventType.PackageExpiringSoon,
                            Channel = NotificationChannel.InAppPush,
                            RecipientName = m.FullName,
                            RecipientContact = string.IsNullOrWhiteSpace(m.Email) ? m.Phone : m.Email,
                            Content = announcement,
                            DeliveryStatus = "Delivered",
                            CostVnd = 0,
                            SentAtUtc = _user.SimulatedNow.ToUniversalTime()
                        });
                        notifiedCount++;
                    }
                }

                RecordAudit(
                    isNew ? "CREATE_STUDIO_PROMOTION" : "UPDATE_STUDIO_PROMOTION",
                    "StudioPromotion",
                    promo.Id,
                    $"Thiết lập ưu đãi tự động '{promo.Name}' ({discountDesc}) cho {targetPkgName}",
                    isNew ? "Chưa có" : promo.Name,
                    $"{promo.Name} ({promo.ValidFrom:dd/MM}–{promo.ValidUntil:dd/MM/yyyy})");

                _store.MarkChanged("studioPromotions", "notificationLogs", "auditLogs");
                var notifySuffix = notifiedCount > 0 ? $" và đã gửi thông báo tới {notifiedCount} khách hàng." : ".";
                return ServiceResult<string>.Ok(promo.Id, $"Đã lưu ưu đãi tự động '{promo.Name}' ({discountDesc} cho {targetPkgName}){notifySuffix}");
            }
        }
        catch (SecurityAccessDeniedException ex)
        {
            return ServiceResult<string>.Fail(ex.Message);
        }
    }

    public ServiceResult<bool> ToggleStudioPromotion(string promotionId, bool isActive)
    {
        try
        {
            PermissionMatrix.EnforceWrite(_user.CurrentRole, AppFeature.VoucherManagement, "Bật/tắt ưu đãi tự động");
            lock (_store.SyncLock)
            {
                var promo = _store.StudioPromotions.FirstOrDefault(p => p.Id == promotionId);
                if (promo is null) return ServiceResult<bool>.Fail("Không tìm thấy chương trình ưu đãi.");
                promo.IsActive = isActive;
                promo.UpdatedBy = _user.CurrentActorName;
                promo.UpdatedAtUtc = _user.SimulatedNow.ToUniversalTime();
                RecordAudit("TOGGLE_STUDIO_PROMOTION", "StudioPromotion", promo.Id, isActive ? "Bật ưu đãi tự động" : "Tạm dừng ưu đãi tự động", (!isActive).ToString(), isActive.ToString());
                _store.MarkChanged("studioPromotions", "auditLogs");
                return ServiceResult<bool>.Ok(true, isActive ? $"Đã bật ưu đãi '{promo.Name}'." : $"Đã tạm dừng ưu đãi '{promo.Name}'.");
            }
        }
        catch (SecurityAccessDeniedException ex)
        {
            return ServiceResult<bool>.Fail(ex.Message);
        }
    }

    public ServiceResult<bool> DeleteStudioPromotion(string promotionId)
    {
        try
        {
            PermissionMatrix.EnforceWrite(_user.CurrentRole, AppFeature.VoucherManagement, "Xóa ưu đãi tự động");
            lock (_store.SyncLock)
            {
                var promo = _store.StudioPromotions.FirstOrDefault(p => p.Id == promotionId);
                if (promo is null) return ServiceResult<bool>.Fail("Không tìm thấy chương trình ưu đãi.");
                _store.StudioPromotions.Remove(promo);
                _store.MarkDeleted("studioPromotions", promo.Id);
                RecordAudit("DELETE_STUDIO_PROMOTION", "StudioPromotion", promo.Id, $"Xóa ưu đãi tự động '{promo.Name}'", promo.Name, "Deleted");
                _store.MarkChanged("studioPromotions", "auditLogs");
                return ServiceResult<bool>.Ok(true, $"Đã xóa ưu đãi '{promo.Name}'.");
            }
        }
        catch (SecurityAccessDeniedException ex)
        {
            return ServiceResult<bool>.Fail(ex.Message);
        }
    }

    public (long TuitionVnd, long DiscountVnd, long VatVnd, long FinalVnd, string PromoNote) CalculateRegistrationPrice(
        string packageDefinitionId, string? voucherCode, bool includeVat, string? memberId = null)
    {
        var def = _store.PackageDefinitions.FirstOrDefault(p => p.Id == packageDefinitionId);
        if (def is null) return (0, 0, 0, 0, "Chưa chọn gói tập");

        var tuition = def.PriceVnd;
        var autoPromo = GetBestActivePromotionForPackage(packageDefinitionId);
        var autoDiscount = autoPromo?.CalculateDiscount(tuition) ?? 0;

        var val = ValidateVoucher(voucherCode, packageDefinitionId, memberId);
        var voucherDiscount = val.IsValid ? val.DiscountVnd : 0;

        long discount;
        string note;

        if (autoPromo is not null && autoDiscount > 0)
        {
            if (voucherDiscount > 0)
            {
                if (autoPromo.AllowStackWithVoucher)
                {
                    discount = Math.Min(tuition, autoDiscount + voucherDiscount);
                    note = $"Ưu đãi '{autoPromo.Name}' (−{autoDiscount:N0} đ) + Voucher '{voucherCode?.Trim().ToUpperInvariant()}' (−{voucherDiscount:N0} đ)";
                }
                else if (voucherDiscount >= autoDiscount)
                {
                    discount = voucherDiscount;
                    note = val.Message;
                }
                else
                {
                    discount = autoDiscount;
                    note = $"Tự động áp ưu đãi '{autoPromo.Name}' (−{autoDiscount:N0} đ)";
                }
            }
            else
            {
                discount = autoDiscount;
                note = $"Tự động áp ưu đãi '{autoPromo.Name}' (−{autoDiscount:N0} đ)";
            }
        }
        else
        {
            discount = voucherDiscount;
            note = val.Message;
        }

        var afterDiscount = Math.Max(0, tuition - discount);
        var vat = includeVat ? afterDiscount * 8 / 100 : 0;
        var finalAmount = afterDiscount + vat;

        return (tuition, discount, vat, finalAmount, note);
    }

    public ServiceResult<string> CreatePendingBankTransferOrder(DirectPackageRegistrationRequest req, string transferSessionCode)
    {
        try
        {
            if (!_user.IsAuthenticated)
                return ServiceResult<string>.Fail("Vui lòng đăng nhập để tạo phiên chuyển khoản.");
            PermissionMatrix.EnforceWrite(_user.CurrentRole, AppFeature.SalesAndPayment, "Tạo phiên chuyển khoản QR động");

            if (_user.CurrentRole == UserRole.Member && req.MemberId != _user.CurrentMemberId)
                return ServiceResult<string>.Fail("Bảo mật: Hội viên chỉ được phép đăng ký gói tập cho chính mình.");

            var cleanCode = (transferSessionCode ?? "").Trim().ToUpperInvariant();
            if (cleanCode.Length < 4)
                return ServiceResult<string>.Fail("Mã phiên chuyển khoản không hợp lệ.");

            lock (_store.SyncLock)
            {
                var existing = _store.RegistrationOrders.FirstOrDefault(o =>
                    o.Status == RegistrationPaymentStatus.PendingTransfer &&
                    string.Equals(o.BankReferenceCode, cleanCode, StringComparison.OrdinalIgnoreCase));
                if (existing is not null)
                    return ServiceResult<string>.Ok(existing.Id, $"Phiên chuyển khoản {cleanCode} đang chờ thanh toán.");

                var member = _store.Members.FirstOrDefault(m => m.Id == req.MemberId);
                if (member is null) return ServiceResult<string>.Fail("Không tìm thấy hội viên.");

                var def = _store.PackageDefinitions.FirstOrDefault(p => p.Id == req.PackageDefinitionId);
                if (def is null) return ServiceResult<string>.Fail("Không tìm thấy gói tập.");

                Voucher? appliedVoucher = null;
                if (!string.IsNullOrWhiteSpace(req.VoucherCode))
                {
                    var vRes = ValidateVoucher(req.VoucherCode, req.PackageDefinitionId, req.MemberId);
                    if (!vRes.IsValid)
                        return ServiceResult<string>.Fail(vRes.Message);
                    appliedVoucher = vRes.Voucher;
                }

                var (tuition, discount, vat, finalAmount, _) = CalculateRegistrationPrice(req.PackageDefinitionId, req.VoucherCode, req.IncludeVat8Percent, req.MemberId);
                var nowVn = _user.SimulatedNow.ToOffset(TimeSpan.FromHours(7));
                var orderId = $"RCV-{nowVn:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..4].ToUpper()}";
                var order = new PackageRegistrationOrder
                {
                    Id = orderId,
                    BranchId = string.IsNullOrWhiteSpace(req.BranchId) ? _user.CurrentBranchId : req.BranchId,
                    MemberId = req.MemberId,
                    PackageDefinitionId = def.Id,
                    PackageName = def.Name,
                    Format = def.Format,
                    SessionsGranted = def.TotalSessions,
                    TuitionAmountVnd = tuition,
                    VoucherCode = appliedVoucher?.Code,
                    DiscountAmountVnd = discount,
                    VatAmountVnd = vat,
                    PaidAmountVnd = 0,
                    PrimaryMethod = PaymentMethod.VietQrTransfer,
                    Status = RegistrationPaymentStatus.PendingTransfer,
                    BankReferenceCode = cleanCode,
                    IsReconciledWithBank = false,
                    RequestElectronicInvoice = req.RequestElectronicInvoice,
                    TaxBuyerInfo = Sanitize(req.TaxBuyerInfo),
                    CreatedBy = _user.CurrentActorName,
                    CreatedAtUtc = _user.SimulatedNow.ToUniversalTime()
                };

                _store.RegistrationOrders.Insert(0, order);
                _store.MarkChanged("registrationOrders");
                return ServiceResult<string>.Ok(order.Id, $"Đã tạo phiên chờ chuyển khoản {cleanCode} ({finalAmount:N0} VNĐ).");
            }
        }
        catch (SecurityAccessDeniedException ex)
        {
            return ServiceResult<string>.Fail(ex.Message);
        }
    }

    public ServiceResult<bool> CancelPendingBankTransferOrder(string transferSessionCode, string reason)
    {
        if (string.IsNullOrWhiteSpace(transferSessionCode))
            return ServiceResult<bool>.Fail("Mã phiên chuyển khoản không hợp lệ.");

        var cleanCode = transferSessionCode.Trim();
        lock (_store.SyncLock)
        {
            var order = _store.RegistrationOrders.FirstOrDefault(o =>
                o.Status == RegistrationPaymentStatus.PendingTransfer &&
                string.Equals(o.BankReferenceCode, cleanCode, StringComparison.OrdinalIgnoreCase));

            if (order is null)
                return ServiceResult<bool>.Ok(false, "Phiên chuyển khoản không còn ở trạng thái chờ.");

            order.Status = RegistrationPaymentStatus.Voided;
            order.UpdatedAtUtc = DateTimeOffset.UtcNow;
            order.UpdatedBy = _user.IsAuthenticated ? _user.CurrentActorName : "System";

            _store.AppendAuditLog(new AuditLogEntry
            {
                ActorName = order.UpdatedBy ?? "System",
                ActorRole = _user.IsAuthenticated ? _user.CurrentRole : UserRole.Manager,
                Action = "CANCEL_PENDING_TRANSFER",
                EntityType = "PackageRegistrationOrder",
                EntityId = order.Id,
                Reason = string.IsNullOrWhiteSpace(reason) ? "Hủy phiên chuyển khoản QR" : reason,
                BeforeValue = "PendingTransfer",
                AfterValue = "Voided",
                TimestampUtc = DateTimeOffset.UtcNow
            });

            _store.MarkChanged("registrationOrders", "auditLogs");
            return ServiceResult<bool>.Ok(true, $"Đã hủy phiên chuyển khoản {cleanCode}.");
        }
    }

    public ServiceResult<string> ConfirmPendingBankTransferManually(string transferSessionCode, long? actualAmountVnd = null, string? note = null)
    {
        try
        {
            if (!_user.IsAuthenticated || _user.CurrentRole is not (UserRole.Manager or UserRole.Staff))
                return ServiceResult<string>.Fail("Bảo mật: Chỉ Quản lý hoặc Nhân viên mới được xác nhận thủ công chuyển khoản.");

            var cleanCode = (transferSessionCode ?? "").Trim();
            if (string.IsNullOrWhiteSpace(cleanCode))
                return ServiceResult<string>.Fail("Mã phiên chuyển khoản không hợp lệ.");

            lock (_store.SyncLock)
            {
                var order = _store.RegistrationOrders.FirstOrDefault(o =>
                    o.Status == RegistrationPaymentStatus.PendingTransfer &&
                    string.Equals(o.BankReferenceCode, cleanCode, StringComparison.OrdinalIgnoreCase));

                if (order is null)
                    return ServiceResult<string>.Fail("Không tìm thấy đơn chờ chuyển khoản tương ứng (có thể đã được xác nhận hoặc đã hủy).");

                var amountToRecord = actualAmountVnd ?? order.FinalAmountVnd;
                if (amountToRecord < 0 || amountToRecord > order.FinalAmountVnd)
                    return ServiceResult<string>.Fail($"Số tiền xác nhận ({amountToRecord:N0} đ) không hợp lệ (tối đa {order.FinalAmountVnd:N0} đ).");

                var def = _store.PackageDefinitions.FirstOrDefault(p => p.Id == order.PackageDefinitionId);
                if (def is null)
                    return ServiceResult<string>.Fail("Không tìm thấy định nghĩa gói tập của đơn hàng.");

                var member = _store.Members.FirstOrDefault(m => m.Id == order.MemberId);
                var memberName = member?.FullName ?? order.MemberId;
                var nowUtc = _user.SimulatedNow.ToUniversalTime();
                var nowVn = nowUtc.ToOffset(TimeSpan.FromHours(7));
                var startDate = DateOnly.FromDateTime(nowVn.DateTime);
                var expiryDate = startDate.AddDays(def.ValidityDays);
                var newPkgId = $"mp-{Guid.NewGuid().ToString("N")[..6]}";

                var newPkg = new MemberPackage
                {
                    Id = newPkgId,
                    MemberId = order.MemberId,
                    PackageDefinitionId = def.Id,
                    PackageName = def.Name,
                    PackageType = def.Type,
                    Format = def.Format,
                    TotalSessions = def.TotalSessions,
                    RemainingSessions = def.TotalSessions,
                    PurchasedDate = startDate,
                    ActivatedDate = startDate,
                    ExpiryDate = expiryDate,
                    MaxFreezeCount = def.MaxFreezeCount,
                    AllowedClassTypes = new List<ClassType>(def.AllowedClassTypes)
                };
                _store.MemberPackages.Insert(0, newPkg);

                _store.SessionLedger.Insert(0, new SessionLedgerEntry
                {
                    MemberId = order.MemberId,
                    MemberPackageId = newPkg.Id,
                    TransactionType = SessionTransactionType.Purchase,
                    DeltaSessions = def.TotalSessions,
                    ReferenceId = newPkg.Id,
                    Reason = $"Xác nhận chuyển khoản QR ({order.BankReferenceCode}) bởi {_user.CurrentActorName} – Hạn: {expiryDate:dd/MM/yyyy}",
                    PerformedBy = _user.CurrentActorName,
                    CreatedAtUtc = nowUtc
                });

                order.CreatedMemberPackageId = newPkg.Id;
                order.PaidAmountVnd = amountToRecord;
                order.DebtDueDate = null;
                order.Status = amountToRecord >= order.FinalAmountVnd
                    ? RegistrationPaymentStatus.PaidFull
                    : RegistrationPaymentStatus.PartiallyPaidDebt;
                order.IsReconciledWithBank = true;
                order.UpdatedAtUtc = nowUtc;
                order.UpdatedBy = _user.CurrentActorName;

                if (amountToRecord > 0)
                {
                    _store.Payments.Insert(0, new PaymentTransaction
                    {
                        Id = $"PAY-{nowVn:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..5].ToUpper()}",
                        RegistrationOrderId = order.Id,
                        BranchId = order.BranchId,
                        MemberId = order.MemberId,
                        MemberNameSnapshot = memberName,
                        PackageNameSnapshot = order.PackageName,
                        MonthKey = nowVn.ToString("yyyy-MM"),
                        AmountVnd = amountToRecord,
                        Method = PaymentMethod.VietQrTransfer,
                        ReferenceCode = order.BankReferenceCode,
                        Note = string.IsNullOrWhiteSpace(note) ? $"Xác nhận chuyển khoản phiên {order.BankReferenceCode}" : Sanitize(note),
                        IsReconciled = true,
                        CollectedBy = _user.CurrentActorName,
                        PaidAtUtc = nowUtc
                    });
                }

                if (!string.IsNullOrWhiteSpace(order.VoucherCode) && order.DiscountAmountVnd > 0)
                {
                    var voucher = _store.Vouchers.FirstOrDefault(v =>
                        v.Code.Equals(order.VoucherCode, StringComparison.OrdinalIgnoreCase));
                    if (voucher is not null)
                    {
                        voucher.UsedCount += 1;
                        _store.VoucherRedemptions.Insert(0, new VoucherRedemption
                        {
                            Id = $"vrd-{Guid.NewGuid().ToString("N")[..6]}",
                            VoucherId = voucher.Id,
                            VoucherCode = voucher.Code,
                            MemberId = order.MemberId,
                            MemberName = memberName,
                            OrderId = order.Id,
                            DiscountAmountVnd = order.DiscountAmountVnd,
                            RedeemedAtUtc = nowUtc
                        });
                    }
                }

                _store.RecalculateMemberDebt(order.MemberId);
                RecordAudit(
                    "CONFIRM_BANK_TRANSFER_MANUAL",
                    "PackageRegistrationOrder",
                    order.Id,
                    $"Xác nhận chuyển khoản QR {amountToRecord:N0} đ (Mã: {order.BankReferenceCode})",
                    "PendingTransfer",
                    $"{order.Status} · Đã thu {amountToRecord:N0} đ · Còn nợ {order.DebtAmountVnd:N0} đ");

                _store.MarkChanged("registrationOrders", "payments", "memberPackages", "sessionLedger", "members", "vouchers", "voucherRedemptions", "auditLogs");

                var debtMsg = order.DebtAmountVnd > 0 ? $" Còn nợ {order.DebtAmountVnd:N0} đ." : " Đã thanh toán đủ 100%.";
                return ServiceResult<string>.Ok(order.Id, $"Đã xác nhận chuyển khoản {amountToRecord:N0} đ cho phiếu {order.Id} và kích hoạt gói {def.Name}.{debtMsg}");
            }
        }
        catch (SecurityAccessDeniedException ex)
        {
            return ServiceResult<string>.Fail(ex.Message);
        }
    }

    public ServiceResult<string> ConfirmBankTransferByWebhook(string transferContent, long amountVnd, string? externalTransactionId = null)
    {
        if (string.IsNullOrWhiteSpace(transferContent) || amountVnd <= 0)
            return ServiceResult<string>.Fail("Nội dung chuyển khoản hoặc số tiền không hợp lệ.");

        var normalizedContent = transferContent.Trim();
        var nowUtc = DateTimeOffset.UtcNow;
        var nowVn = nowUtc.ToOffset(TimeSpan.FromHours(7));
        var extId = string.IsNullOrWhiteSpace(externalTransactionId)
            ? $"WH-{nowVn:yyyyMMddHHmmss}-{Guid.NewGuid().ToString("N")[..4].ToUpper()}"
            : externalTransactionId.Trim();
        var bankTxId = $"BNK-{extId}";

        lock (_store.SyncLock)
        {
            // Chống trùng bền vững theo BankTransactions trên Firestore (không phụ thuộc RAM sau restart)
            var existingBankTx = _store.BankTransactions.FirstOrDefault(b =>
                string.Equals(b.Id, bankTxId, StringComparison.OrdinalIgnoreCase) ||
                (!string.IsNullOrWhiteSpace(externalTransactionId) &&
                 string.Equals(b.ExternalTransactionId, externalTransactionId.Trim(), StringComparison.OrdinalIgnoreCase)));
            if (existingBankTx is not null)
                return ServiceResult<string>.Ok("DUPLICATE", "Giao dịch webhook đã được xử lý trước đó.");

            var bankTx = new BankTransactionRecord
            {
                Id = bankTxId,
                ExternalTransactionId = extId,
                MonthKey = nowVn.ToString("yyyy-MM"),
                AmountVnd = amountVnd,
                Content = normalizedContent,
                ReceivedAtUtc = nowUtc
            };

            var pendingOrder = _store.RegistrationOrders.FirstOrDefault(o =>
                o.Status == RegistrationPaymentStatus.PendingTransfer &&
                !string.IsNullOrWhiteSpace(o.BankReferenceCode) &&
                normalizedContent.Contains(o.BankReferenceCode, StringComparison.OrdinalIgnoreCase));

            if (pendingOrder is null)
            {
                // Kiểm tra có khớp phiên đã hết hạn (Voided) hoặc đã xác nhận thủ công không
                var relatedOrder = _store.RegistrationOrders.FirstOrDefault(o =>
                    !string.IsNullOrWhiteSpace(o.BankReferenceCode) &&
                    normalizedContent.Contains(o.BankReferenceCode, StringComparison.OrdinalIgnoreCase));

                if (relatedOrder is not null && relatedOrder.Status == RegistrationPaymentStatus.Voided)
                {
                    bankTx.MatchStatus = BankTransactionMatchStatus.ExpiredSession;
                    bankTx.MatchedOrderId = relatedOrder.Id;
                    bankTx.ResolvedNote = $"Khách chuyển khoản sau khi phiên {relatedOrder.BankReferenceCode} đã hủy/hết hạn — chờ khớp thủ công.";
                }
                else if (relatedOrder is not null && relatedOrder.Status is RegistrationPaymentStatus.PaidFull or RegistrationPaymentStatus.PartiallyPaidDebt)
                {
                    bankTx.MatchStatus = BankTransactionMatchStatus.AutoMatched;
                    bankTx.MatchedOrderId = relatedOrder.Id;
                    bankTx.ResolvedNote = $"Khớp đối chiếu với phiếu {relatedOrder.Id} đã được xác nhận trước đó.";
                }
                else
                {
                    bankTx.MatchStatus = BankTransactionMatchStatus.Unmatched;
                    bankTx.ResolvedNote = "Không tìm thấy mã phiên khớp — lưu vào hàng đợi đối soát chuyển khoản.";
                }

                _store.BankTransactions.Insert(0, bankTx);
                _store.MarkChanged("bankTransactions");
                return ServiceResult<string>.Fail(bankTx.ResolvedNote ?? "Không tìm thấy đơn chờ chuyển khoản khớp nội dung.");
            }

            if (amountVnd != pendingOrder.FinalAmountVnd)
            {
                bankTx.MatchStatus = BankTransactionMatchStatus.AmountMismatch;
                bankTx.MatchedOrderId = pendingOrder.Id;
                bankTx.ResolvedNote = amountVnd < pendingOrder.FinalAmountVnd
                    ? $"Chuyển thiếu ({amountVnd:N0} đ / {pendingOrder.FinalAmountVnd:N0} đ) cho phiếu {pendingOrder.Id} — chờ khớp thủ công & ghi nợ phần còn lại."
                    : $"Chuyển dư ({amountVnd:N0} đ / {pendingOrder.FinalAmountVnd:N0} đ) cho phiếu {pendingOrder.Id} — chờ đối chiếu thủ công.";
                _store.BankTransactions.Insert(0, bankTx);
                _store.MarkChanged("bankTransactions");
                return ServiceResult<string>.Fail(bankTx.ResolvedNote);
            }

            var def = _store.PackageDefinitions.FirstOrDefault(p => p.Id == pendingOrder.PackageDefinitionId);
            if (def is null)
            {
                bankTx.MatchStatus = BankTransactionMatchStatus.Unmatched;
                bankTx.ResolvedNote = "Không tìm thấy định nghĩa gói tập của đơn hàng.";
                _store.BankTransactions.Insert(0, bankTx);
                _store.MarkChanged("bankTransactions");
                return ServiceResult<string>.Fail(bankTx.ResolvedNote);
            }

            var startDate = DateOnly.FromDateTime(nowVn.DateTime);
            var expiryDate = startDate.AddDays(def.ValidityDays);
            var newPkgId = $"mp-{Guid.NewGuid().ToString("N")[..6]}";
            var memberName = _store.Members.FirstOrDefault(m => m.Id == pendingOrder.MemberId)?.FullName ?? pendingOrder.MemberId;

            var newPkg = new MemberPackage
            {
                Id = newPkgId,
                MemberId = pendingOrder.MemberId,
                PackageDefinitionId = def.Id,
                PackageName = def.Name,
                PackageType = def.Type,
                Format = def.Format,
                TotalSessions = def.TotalSessions,
                RemainingSessions = def.TotalSessions,
                PurchasedDate = startDate,
                ActivatedDate = startDate,
                ExpiryDate = expiryDate,
                MaxFreezeCount = def.MaxFreezeCount,
                AllowedClassTypes = new List<ClassType>(def.AllowedClassTypes)
            };
            _store.MemberPackages.Insert(0, newPkg);

            _store.SessionLedger.Insert(0, new SessionLedgerEntry
            {
                MemberId = pendingOrder.MemberId,
                MemberPackageId = newPkg.Id,
                TransactionType = SessionTransactionType.Purchase,
                DeltaSessions = def.TotalSessions,
                ReferenceId = newPkg.Id,
                Reason = $"Tự động kích hoạt qua Webhook chuyển khoản ({pendingOrder.BankReferenceCode}) – Hạn: {expiryDate:dd/MM/yyyy}",
                PerformedBy = "BankWebhook",
                CreatedAtUtc = nowUtc
            });

            var payTx = new PaymentTransaction
            {
                Id = $"PAY-{nowVn:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..5].ToUpper()}",
                RegistrationOrderId = pendingOrder.Id,
                BranchId = pendingOrder.BranchId,
                MemberId = pendingOrder.MemberId,
                MemberNameSnapshot = memberName,
                PackageNameSnapshot = pendingOrder.PackageName,
                MonthKey = nowVn.ToString("yyyy-MM"),
                AmountVnd = amountVnd,
                Method = PaymentMethod.VietQrTransfer,
                ReferenceCode = pendingOrder.BankReferenceCode,
                WebhookIdempotencyKey = extId,
                BankTransactionId = bankTx.Id,
                Note = $"Tự động khớp Webhook ngân hàng ({pendingOrder.BankReferenceCode})",
                IsReconciled = true,
                CollectedBy = "BankWebhook",
                PaidAtUtc = nowUtc
            };
            _store.Payments.Insert(0, payTx);

            bankTx.MatchStatus = BankTransactionMatchStatus.AutoMatched;
            bankTx.MatchedOrderId = pendingOrder.Id;
            bankTx.MatchedPaymentTransactionId = payTx.Id;
            bankTx.ResolvedBy = "BankWebhook";
            bankTx.ResolvedNote = $"Tự động khớp phiếu {pendingOrder.Id}";
            _store.BankTransactions.Insert(0, bankTx);

            pendingOrder.CreatedMemberPackageId = newPkg.Id;
            pendingOrder.PaidAmountVnd = amountVnd;
            pendingOrder.Status = RegistrationPaymentStatus.PaidFull;
            pendingOrder.IsReconciledWithBank = true;
            pendingOrder.UpdatedAtUtc = nowUtc;
            pendingOrder.UpdatedBy = "BankWebhook";

            if (!string.IsNullOrWhiteSpace(pendingOrder.VoucherCode) && pendingOrder.DiscountAmountVnd > 0)
            {
                var voucher = _store.Vouchers.FirstOrDefault(v =>
                    v.Code.Equals(pendingOrder.VoucherCode, StringComparison.OrdinalIgnoreCase));
                if (voucher is not null)
                {
                    voucher.UsedCount += 1;
                    _store.VoucherRedemptions.Insert(0, new VoucherRedemption
                    {
                        Id = $"vrd-{Guid.NewGuid().ToString("N")[..6]}",
                        VoucherId = voucher.Id,
                        VoucherCode = voucher.Code,
                        MemberId = pendingOrder.MemberId,
                        MemberName = memberName,
                        OrderId = pendingOrder.Id,
                        DiscountAmountVnd = pendingOrder.DiscountAmountVnd,
                        RedeemedAtUtc = nowUtc
                    });
                }
            }

            _store.RecalculateMemberDebt(pendingOrder.MemberId);
            _store.AppendAuditLog(new AuditLogEntry
            {
                ActorName = "BankWebhook",
                ActorRole = UserRole.Manager,
                Action = "AUTO_CONFIRM_BANK_TRANSFER",
                EntityType = "PackageRegistrationOrder",
                EntityId = pendingOrder.Id,
                Reason = $"Webhook xác nhận chuyển khoản {amountVnd:N0} đ (Mã: {pendingOrder.BankReferenceCode})",
                BeforeValue = "PendingTransfer",
                AfterValue = $"PaidFull · +{def.TotalSessions} buổi ({newPkg.Id})",
                TimestampUtc = nowUtc
            });

            _store.MarkChanged("registrationOrders", "payments", "bankTransactions", "memberPackages", "sessionLedger", "members", "vouchers", "voucherRedemptions", "auditLogs");
            return ServiceResult<string>.Ok(pendingOrder.Id, $"Đã tự động xác nhận thanh toán cho phiếu {pendingOrder.Id} và kích hoạt gói {def.Name}.");
        }
    }

    public bool IsBankTransferOrderPaid(string transferSessionCode)
    {
        if (string.IsNullOrWhiteSpace(transferSessionCode)) return false;
        var cleanCode = transferSessionCode.Trim();
        lock (_store.SyncLock)
        {
            return _store.RegistrationOrders.Any(o =>
                o.Status == RegistrationPaymentStatus.PaidFull &&
                string.Equals(o.BankReferenceCode, cleanCode, StringComparison.OrdinalIgnoreCase));
        }
    }

    public ServiceResult<string> RegisterPackageAndPay(DirectPackageRegistrationRequest req)
    {
        try
        {
            if (!_user.IsAuthenticated)
                return ServiceResult<string>.Fail("Vui lòng đăng nhập để đăng ký gói tập.");
            PermissionMatrix.EnforceWrite(_user.CurrentRole, AppFeature.SalesAndPayment, "Đăng ký gói tập & Thu học phí");

            // Bảo mật FIN-01: Hội viên chỉ được mua gói qua Chuyển khoản QR động (Webhook xác nhận), không được tự gọi thu tại quầy
            if (_user.CurrentRole == UserRole.Member)
                return ServiceResult<string>.Fail("Bảo mật: Hội viên vui lòng thanh toán qua Chuyển khoản QR để hệ thống tự động kích hoạt gói tập.");

            lock (_store.SyncLock)
            {
                var member = _store.Members.FirstOrDefault(m => m.Id == req.MemberId);
                if (member is null) return ServiceResult<string>.Fail("Không tìm thấy hội viên.");

                var def = _store.PackageDefinitions.FirstOrDefault(p => p.Id == req.PackageDefinitionId);
                if (def is null) return ServiceResult<string>.Fail("Không tìm thấy gói tập.");

                // PS-11..PS-13: Kiểm tra tính hợp lệ của Voucher nguyên tử (Atomic check inside SyncLock)
                Voucher? appliedVoucher = null;
                if (!string.IsNullOrWhiteSpace(req.VoucherCode))
                {
                    var vRes = ValidateVoucher(req.VoucherCode, req.PackageDefinitionId, req.MemberId);
                    if (!vRes.IsValid)
                        return ServiceResult<string>.Fail(vRes.Message);
                    appliedVoucher = vRes.Voucher;
                }

                var (tuition, discount, vat, finalAmount, _) = CalculateRegistrationPrice(req.PackageDefinitionId, req.VoucherCode, req.IncludeVat8Percent, req.MemberId);

                if (req.PaidNowVnd < 0 || req.PaidNowVnd > finalAmount)
                    return ServiceResult<string>.Fail($"Số tiền thu ({req.PaidNowVnd:N0} đ) không hợp lệ (Học phí cần thu: {finalAmount:N0} đ).");

                // Cấp gói tập và cộng buổi tập vào sổ buổi tập qua CrmAndPackageService (tất cả gói đều được ghi nợ, không yêu cầu tỷ lệ tối thiểu)
                var assignRes = _crmPkg.AssignPackageToMember(new AssignPackageRequest
                {
                    MemberId = req.MemberId,
                    PackageDefinitionId = req.PackageDefinitionId,
                    ActivationMode = req.ActivationMode,
                    ChainAfterCurrentPackage = req.ChainAfterCurrentPackage,
                    Reason = $"Đăng ký học trực tiếp ({req.PaymentMethod})"
                });

                if (!assignRes.Success)
                    return ServiceResult<string>.Fail(assignRes.Message);

                var nowUtc = _user.SimulatedNow.ToUniversalTime();
                var nowVn = nowUtc.ToOffset(TimeSpan.FromHours(7));
                var isFullPaid = req.PaidNowVnd >= finalAmount;
                var orderId = $"RCV-{nowVn:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..4].ToUpper()}";
                var refCode = req.PaymentMethod == PaymentMethod.VietQrTransfer
                    ? $"VIETQR-{Guid.NewGuid().ToString("N")[..6].ToUpper()}"
                    : $"{req.PaymentMethod.ToString().ToUpper()}-{Guid.NewGuid().ToString("N")[..5].ToUpper()}";
                var order = new PackageRegistrationOrder
                {
                    Id = orderId,
                    BranchId = req.BranchId,
                    MemberId = req.MemberId,
                    PackageDefinitionId = def.Id,
                    PackageName = def.Name,
                    Format = def.Format,
                    CreatedMemberPackageId = assignRes.Data,
                    SessionsGranted = def.TotalSessions,
                    TuitionAmountVnd = tuition,
                    VoucherCode = appliedVoucher?.Code,
                    DiscountAmountVnd = discount,
                    VatAmountVnd = vat,
                    PaidAmountVnd = req.PaidNowVnd,
                    DebtDueDate = null,
                    PrimaryMethod = req.PaymentMethod,
                    Status = isFullPaid ? RegistrationPaymentStatus.PaidFull : RegistrationPaymentStatus.PartiallyPaidDebt,
                    BankReferenceCode = refCode,
                    IsReconciledWithBank = req.PaymentMethod is PaymentMethod.VietQrTransfer or PaymentMethod.Cash,
                    RequestElectronicInvoice = req.RequestElectronicInvoice,
                    TaxBuyerInfo = Sanitize(req.TaxBuyerInfo),
                    CreatedBy = _user.CurrentActorName,
                    CreatedAtUtc = nowUtc
                };

                _store.RegistrationOrders.Insert(0, order);

                // Ghi nhận lần thu thực tế bất biến (phân biệt rõ Tiền mặt / Chuyển khoản)
                if (req.PaidNowVnd > 0)
                {
                    _store.Payments.Insert(0, new PaymentTransaction
                    {
                        Id = $"PAY-{nowVn:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..5].ToUpper()}",
                        RegistrationOrderId = order.Id,
                        BranchId = req.BranchId,
                        MemberId = member.Id,
                        MemberNameSnapshot = member.FullName,
                        PackageNameSnapshot = def.Name,
                        MonthKey = nowVn.ToString("yyyy-MM"),
                        AmountVnd = req.PaidNowVnd,
                        Method = req.PaymentMethod,
                        ReferenceCode = refCode,
                        Note = string.IsNullOrWhiteSpace(req.Note)
                            ? (isFullPaid ? "Thanh toán đủ khi đăng ký gói" : "Thanh toán đợt đầu khi đăng ký gói")
                            : Sanitize(req.Note),
                        IsReconciled = true,
                        CollectedBy = _user.CurrentActorName,
                        PaidAtUtc = nowUtc
                    });
                }

                _store.RecalculateMemberDebt(member.Id);

                // PS-13: Ghi nhận lượt dùng Voucher nguyên tử & idempotent
                if (appliedVoucher is not null && discount > 0)
                {
                    appliedVoucher.UsedCount += 1;
                    _store.VoucherRedemptions.Insert(0, new VoucherRedemption
                    {
                        Id = $"vrd-{Guid.NewGuid().ToString("N")[..6]}",
                        VoucherId = appliedVoucher.Id,
                        VoucherCode = appliedVoucher.Code,
                        MemberId = member.Id,
                        MemberName = member.FullName,
                        OrderId = order.Id,
                        DiscountAmountVnd = discount,
                        RedeemedAtUtc = _user.SimulatedNow.ToUniversalTime()
                    });

                    RecordAudit(
                        "REDEEM_VOUCHER",
                        "Voucher",
                        appliedVoucher.Id,
                        $"Áp dụng mã {appliedVoucher.Code} cho phiếu {order.Id}",
                        $"UsedCount={appliedVoucher.UsedCount - 1}",
                        $"UsedCount={appliedVoucher.UsedCount}/{appliedVoucher.MaxTotalUses} (Giảm {discount:N0} đ)");
                }

                // Tự động ghi log gửi biên lai điện tử cho khách
                _store.NotificationLogs.Insert(0, new NotificationLog
                {
                    BranchId = req.BranchId,
                    EventType = NotificationEventType.PaymentReceipt,
                    Channel = NotificationChannel.Email,
                    RecipientName = member.FullName,
                    RecipientContact = member.Email,
                    Content = $"Cảm ơn {member.FullName} đã đăng ký Gói '{def.Name}' (Lớp {ClassScheduleRules.FormatShort(def.Format)}, {def.TotalSessions} buổi tập). Số tiền đã thanh toán: {req.PaidNowVnd:N0} đ / Tổng học phí: {finalAmount:N0} đ.",
                    DeliveryStatus = "Delivered",
                    CostVnd = 0,
                    SentAtUtc = _user.SimulatedNow.ToUniversalTime()
                });

                _store.StaffAlerts.Insert(0, new StaffAlertItem
                {
                    Type = "Purchase",
                    Title = $"Khách vừa mua gói: {def.Name}",
                    Detail = $"Học viên: {member.FullName} ({member.Phone}) · Thanh toán: {req.PaidNowVnd:N0}đ",
                    Status = "Pending"
                });

                var debtNote = order.DebtAmountVnd > 0
                    ? $" Còn công nợ {order.DebtAmountVnd:N0} đ."
                    : " Đã thu đủ 100% học phí.";

                _store.MarkChanged("registrationOrders", "payments", "memberPackages", "sessionLedger", "members", "vouchers", "voucherRedemptions", "notificationLogs", "staffAlerts", "auditLogs");
                return ServiceResult<string>.Ok(
                    order.Id,
                    $"🎉 Đã hoàn tất phiếu đăng ký học {order.Id} cho {member.FullName}: Cấp gói '{def.Name}' (Hình thức {ClassScheduleRules.FormatShort(def.Format)}, +{def.TotalSessions} buổi tập).{debtNote}");
            }
        }
        catch (SecurityAccessDeniedException ex)
        {
            return ServiceResult<string>.Fail(ex.Message);
        }
    }

    public IReadOnlyList<(PackageRegistrationOrder Order, Member Member)> GetRegistrationOrders(string branchId, bool onlyDebt = false)
    {
        PermissionMatrix.EnforceRead(_user.CurrentRole, AppFeature.SalesAndPayment, "Danh sách phiếu đăng ký học & Thu học phí");

        var query = _store.RegistrationOrders.Where(o => o.BranchId == branchId);
        if (_user.CurrentRole == UserRole.Member)
            query = query.Where(o => o.MemberId == _user.CurrentMemberId);

        if (onlyDebt)
            query = query.Where(o => o.DebtAmountVnd > 0 && o.Status == RegistrationPaymentStatus.PartiallyPaidDebt);

        return query
            .OrderByDescending(o => o.CreatedAtUtc)
            .Select(o => (Order: o, Member: _store.Members.FirstOrDefault(m => m.Id == o.MemberId)))
            .Where(x => x.Member is not null)
            .Select(x => (x.Order, x.Member!))
            .ToList();
    }

    public IReadOnlyList<PaymentTransaction> GetPaymentTransactions(string branchId, string? monthKey = null, PaymentMethod? methodFilter = null, string? memberId = null)
    {
        PermissionMatrix.EnforceRead(_user.CurrentRole, AppFeature.SalesAndPayment, "Lịch sử giao dịch thu tiền");

        var query = _store.Payments.Where(p => p.BranchId == branchId);
        if (_user.CurrentRole == UserRole.Member)
            query = query.Where(p => p.MemberId == _user.CurrentMemberId);
        else if (!string.IsNullOrWhiteSpace(memberId))
            query = query.Where(p => p.MemberId == memberId);

        if (!string.IsNullOrWhiteSpace(monthKey))
            query = query.Where(p => string.Equals(p.MonthKey, monthKey.Trim(), StringComparison.OrdinalIgnoreCase));

        if (methodFilter.HasValue)
            query = query.Where(p => p.Method == methodFilter.Value);

        return query.OrderByDescending(p => p.PaidAtUtc).ToList();
    }

    public IReadOnlyList<BankTransactionRecord> GetBankTransactions(string? monthKey = null, BankTransactionMatchStatus? statusFilter = null)
    {
        if (!_user.IsAuthenticated || _user.CurrentRole is not (UserRole.Manager or UserRole.Staff))
            return Array.Empty<BankTransactionRecord>();

        var query = _store.BankTransactions.AsEnumerable();
        if (!string.IsNullOrWhiteSpace(monthKey))
            query = query.Where(b => string.Equals(b.MonthKey, monthKey.Trim(), StringComparison.OrdinalIgnoreCase));
        if (statusFilter.HasValue)
            query = query.Where(b => b.MatchStatus == statusFilter.Value);

        return query.OrderByDescending(b => b.ReceivedAtUtc).ToList();
    }

    public ServiceResult<bool> MatchBankTransactionManually(string bankTxId, string orderId, string note)
    {
        try
        {
            if (!_user.IsAuthenticated || _user.CurrentRole is not (UserRole.Manager or UserRole.Staff))
                return ServiceResult<bool>.Fail("Bảo mật: Chỉ Quản lý hoặc Nhân viên được khớp giao dịch chuyển khoản.");

            lock (_store.SyncLock)
            {
                var bankTx = _store.BankTransactions.FirstOrDefault(b => b.Id == bankTxId);
                if (bankTx is null) return ServiceResult<bool>.Fail("Không tìm thấy giao dịch ngân hàng.");
                if (bankTx.MatchStatus is BankTransactionMatchStatus.AutoMatched or BankTransactionMatchStatus.ManualMatched)
                    return ServiceResult<bool>.Fail("Giao dịch ngân hàng này đã được khớp trước đó.");

                var order = _store.RegistrationOrders.FirstOrDefault(o => o.Id == orderId);
                if (order is null) return ServiceResult<bool>.Fail("Không tìm thấy phiếu đăng ký cần khớp.");

                var nowUtc = _user.SimulatedNow.ToUniversalTime();
                var nowVn = nowUtc.ToOffset(TimeSpan.FromHours(7));
                var memberName = _store.Members.FirstOrDefault(m => m.Id == order.MemberId)?.FullName ?? order.MemberId;

                if (order.Status is RegistrationPaymentStatus.PendingTransfer or RegistrationPaymentStatus.Voided)
                {
                    // Kích hoạt gói cho phiếu chờ / phiên đã hết hạn với số tiền thực nhận (tối đa bằng FinalAmountVnd)
                    var def = _store.PackageDefinitions.FirstOrDefault(p => p.Id == order.PackageDefinitionId);
                    if (def is null) return ServiceResult<bool>.Fail("Không tìm thấy định nghĩa gói tập.");

                    if (string.IsNullOrWhiteSpace(order.CreatedMemberPackageId))
                    {
                        var startDate = DateOnly.FromDateTime(nowVn.DateTime);
                        var expiryDate = startDate.AddDays(def.ValidityDays);
                        var newPkg = new MemberPackage
                        {
                            Id = $"mp-{Guid.NewGuid().ToString("N")[..6]}",
                            MemberId = order.MemberId,
                            PackageDefinitionId = def.Id,
                            PackageName = def.Name,
                            PackageType = def.Type,
                            Format = def.Format,
                            TotalSessions = def.TotalSessions,
                            RemainingSessions = def.TotalSessions,
                            PurchasedDate = startDate,
                            ActivatedDate = startDate,
                            ExpiryDate = expiryDate,
                            MaxFreezeCount = def.MaxFreezeCount,
                            AllowedClassTypes = new List<ClassType>(def.AllowedClassTypes)
                        };
                        _store.MemberPackages.Insert(0, newPkg);
                        _store.SessionLedger.Insert(0, new SessionLedgerEntry
                        {
                            MemberId = order.MemberId,
                            MemberPackageId = newPkg.Id,
                            TransactionType = SessionTransactionType.Purchase,
                            DeltaSessions = def.TotalSessions,
                            ReferenceId = newPkg.Id,
                            Reason = $"Khớp thủ công chuyển khoản {bankTx.ExternalTransactionId} bởi {_user.CurrentActorName}",
                            PerformedBy = _user.CurrentActorName,
                            CreatedAtUtc = nowUtc
                        });
                        order.CreatedMemberPackageId = newPkg.Id;
                    }

                    var applied = Math.Min(bankTx.AmountVnd, order.FinalAmountVnd);
                    order.PaidAmountVnd = applied;
                    order.Status = order.DebtAmountVnd == 0
                        ? RegistrationPaymentStatus.PaidFull
                        : RegistrationPaymentStatus.PartiallyPaidDebt;
                    order.IsReconciledWithBank = true;
                    order.UpdatedAtUtc = nowUtc;
                    order.UpdatedBy = _user.CurrentActorName;

                    var payTx = new PaymentTransaction
                    {
                        Id = $"PAY-{nowVn:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..5].ToUpper()}",
                        RegistrationOrderId = order.Id,
                        BranchId = order.BranchId,
                        MemberId = order.MemberId,
                        MemberNameSnapshot = memberName,
                        PackageNameSnapshot = order.PackageName,
                        MonthKey = nowVn.ToString("yyyy-MM"),
                        AmountVnd = applied,
                        Method = PaymentMethod.VietQrTransfer,
                        ReferenceCode = bankTx.ExternalTransactionId,
                        BankTransactionId = bankTx.Id,
                        Note = string.IsNullOrWhiteSpace(note) ? $"Khớp thủ công giao dịch {bankTx.ExternalTransactionId}" : Sanitize(note),
                        IsReconciled = true,
                        CollectedBy = _user.CurrentActorName,
                        PaidAtUtc = nowUtc
                    };
                    _store.Payments.Insert(0, payTx);

                    bankTx.MatchStatus = BankTransactionMatchStatus.ManualMatched;
                    bankTx.MatchedOrderId = order.Id;
                    bankTx.MatchedPaymentTransactionId = payTx.Id;
                    bankTx.ResolvedBy = _user.CurrentActorName;
                    bankTx.ResolvedNote = string.IsNullOrWhiteSpace(note) ? $"Đã khớp thủ công vào phiếu {order.Id}" : Sanitize(note);

                    _store.RecalculateMemberDebt(order.MemberId);
                    RecordAudit("MANUAL_MATCH_BANK_TX", "BankTransactionRecord", bankTx.Id, bankTx.ResolvedNote, "Unmatched", $"Matched {order.Id} (+{applied:N0} đ)");
                    _store.MarkChanged("bankTransactions", "registrationOrders", "payments", "memberPackages", "sessionLedger", "members", "auditLogs");
                    return ServiceResult<bool>.Ok(true, $"Đã khớp chuyển khoản {applied:N0} đ vào phiếu {order.Id} (Còn nợ: {order.DebtAmountVnd:N0} đ).");
                }
                else if (order.DebtAmountVnd > 0)
                {
                    var applied = Math.Min(bankTx.AmountVnd, order.DebtAmountVnd);
                    order.PaidAmountVnd += applied;
                    if (order.DebtAmountVnd == 0)
                    {
                        order.Status = RegistrationPaymentStatus.PaidFull;
                        order.DebtDueDate = null;
                    }
                    order.UpdatedAtUtc = nowUtc;
                    order.UpdatedBy = _user.CurrentActorName;

                    var payTx = new PaymentTransaction
                    {
                        Id = $"PAY-{nowVn:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..5].ToUpper()}",
                        RegistrationOrderId = order.Id,
                        BranchId = order.BranchId,
                        MemberId = order.MemberId,
                        MemberNameSnapshot = memberName,
                        PackageNameSnapshot = order.PackageName,
                        MonthKey = nowVn.ToString("yyyy-MM"),
                        AmountVnd = applied,
                        Method = PaymentMethod.VietQrTransfer,
                        ReferenceCode = bankTx.ExternalTransactionId,
                        BankTransactionId = bankTx.Id,
                        Note = string.IsNullOrWhiteSpace(note) ? $"Thu nợ qua chuyển khoản ({bankTx.ExternalTransactionId})" : Sanitize(note),
                        IsReconciled = true,
                        CollectedBy = _user.CurrentActorName,
                        PaidAtUtc = nowUtc
                    };
                    _store.Payments.Insert(0, payTx);

                    bankTx.MatchStatus = BankTransactionMatchStatus.ManualMatched;
                    bankTx.MatchedOrderId = order.Id;
                    bankTx.MatchedPaymentTransactionId = payTx.Id;
                    bankTx.ResolvedBy = _user.CurrentActorName;
                    bankTx.ResolvedNote = string.IsNullOrWhiteSpace(note) ? $"Khớp thu nợ phiếu {order.Id}" : Sanitize(note);

                    _store.RecalculateMemberDebt(order.MemberId);
                    RecordAudit("MANUAL_MATCH_BANK_TX_DEBT", "BankTransactionRecord", bankTx.Id, bankTx.ResolvedNote, "Unmatched", $"Matched debt {order.Id} (+{applied:N0} đ)");
                    _store.MarkChanged("bankTransactions", "registrationOrders", "payments", "members", "auditLogs");
                    return ServiceResult<bool>.Ok(true, $"Đã khớp chuyển khoản {applied:N0} đ thu nợ cho phiếu {order.Id}. Còn nợ: {order.DebtAmountVnd:N0} đ.");
                }

                return ServiceResult<bool>.Fail("Phiếu đăng ký này đã thanh toán đủ 100%, không thể khớp thêm.");
            }
        }
        catch (SecurityAccessDeniedException ex)
        {
            return ServiceResult<bool>.Fail(ex.Message);
        }
    }

    public ServiceResult<bool> CollectDebtPayment(string orderId, long amountVnd, PaymentMethod method, string? note = null, string? referenceCode = null)
    {
        try
        {
            if (!_user.IsAuthenticated || _user.CurrentRole is not (UserRole.Manager or UserRole.Staff))
                return ServiceResult<bool>.Fail("Bảo mật: Chỉ Quản lý hoặc Nhân viên được phép thu công nợ.");

            PermissionMatrix.EnforceWrite(_user.CurrentRole, AppFeature.SalesAndPayment, "Thu công nợ học phí");
            lock (_store.SyncLock)
            {
                var order = _store.RegistrationOrders.FirstOrDefault(o => o.Id == orderId);
                if (order is null) return ServiceResult<bool>.Fail("Không tìm thấy phiếu đăng ký.");
                if (_user.CurrentRole != UserRole.Manager && !string.Equals(order.BranchId, _user.CurrentBranchId, StringComparison.OrdinalIgnoreCase))
                    return ServiceResult<bool>.Fail("Bảo mật: Không được thao tác phiếu đăng ký của chi nhánh khác.");

                if (order.DebtAmountVnd <= 0)
                    return ServiceResult<bool>.Fail("Phiếu đăng ký này không còn công nợ.");

                if (amountVnd <= 0 || amountVnd > order.DebtAmountVnd)
                    return ServiceResult<bool>.Fail($"Số tiền thu nợ phải từ 1 đến {order.DebtAmountVnd:N0} đ.");

                var nowUtc = _user.SimulatedNow.ToUniversalTime();
                var nowVn = nowUtc.ToOffset(TimeSpan.FromHours(7));
                var memberName = _store.Members.FirstOrDefault(m => m.Id == order.MemberId)?.FullName ?? order.MemberId;
                var refCode = string.IsNullOrWhiteSpace(referenceCode)
                    ? (method == PaymentMethod.VietQrTransfer
                        ? $"DEBT-CK-{Guid.NewGuid().ToString("N")[..5].ToUpper()}"
                        : $"DEBT-CASH-{Guid.NewGuid().ToString("N")[..5].ToUpper()}")
                    : Sanitize(referenceCode);

                var beforePaid = order.PaidAmountVnd;
                order.PaidAmountVnd += amountVnd;
                if (order.DebtAmountVnd == 0)
                {
                    order.Status = RegistrationPaymentStatus.PaidFull;
                    order.DebtDueDate = null;
                }
                order.UpdatedAtUtc = nowUtc;
                order.UpdatedBy = _user.CurrentActorName;

                var methodLabel = method == PaymentMethod.VietQrTransfer ? "Chuyển khoản" : "Tiền mặt";
                _store.Payments.Insert(0, new PaymentTransaction
                {
                    Id = $"PAY-{nowVn:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..5].ToUpper()}",
                    RegistrationOrderId = order.Id,
                    BranchId = order.BranchId,
                    MemberId = order.MemberId,
                    MemberNameSnapshot = memberName,
                    PackageNameSnapshot = order.PackageName,
                    MonthKey = nowVn.ToString("yyyy-MM"),
                    AmountVnd = amountVnd,
                    Method = method,
                    ReferenceCode = refCode,
                    Note = string.IsNullOrWhiteSpace(note) ? $"Thu công nợ đợt tiếp theo ({methodLabel})" : Sanitize(note),
                    IsReconciled = true,
                    CollectedBy = _user.CurrentActorName,
                    PaidAtUtc = nowUtc
                });

                _store.RecalculateMemberDebt(order.MemberId);
                RecordAudit(
                    "COLLECT_TUITION_DEBT",
                    "PackageRegistrationOrder",
                    order.Id,
                    $"Thu nợ học phí qua {methodLabel}",
                    $"Đã trả: {beforePaid:N0} đ",
                    $"Đã trả: {order.PaidAmountVnd:N0} đ (Còn nợ: {order.DebtAmountVnd:N0} đ)");

                _store.MarkChanged("registrationOrders", "payments", "members", "auditLogs");
                return ServiceResult<bool>.Ok(true, $"Đã thu {amountVnd:N0} đ ({methodLabel}) công nợ phiếu {order.Id}. Số nợ còn lại: {order.DebtAmountVnd:N0} đ.");
            }
        }
        catch (SecurityAccessDeniedException ex)
        {
            return ServiceResult<bool>.Fail(ex.Message);
        }
    }

    public IReadOnlyList<(RefundRequest Refund, Member Member, PackageRegistrationOrder Order)> GetRefundRequests(string branchId)
    {
        PermissionMatrix.EnforceRead(_user.CurrentRole, AppFeature.RefundAndSpecialDiscount, "Danh sách hoàn tiền gói tập");
        return _store.RefundRequests
            .Where(r => r.BranchId == branchId)
            .OrderByDescending(r => r.RequestedAtUtc)
            .Select(r => (
                Refund: r,
                Member: _store.Members.FirstOrDefault(m => m.Id == r.MemberId),
                Order: _store.RegistrationOrders.FirstOrDefault(o => o.Id == r.RegistrationOrderId)))
            .Where(x => x.Member is not null && x.Order is not null)
            .Select(x => (x.Refund, x.Member!, x.Order!))
            .ToList();
    }

    public ServiceResult<string> ProposeRefund(CreateRefundRequestDto req)
    {
        try
        {
            // Nhân viên có quyền Đề xuất, Quản lý có quyền Tạo & Duyệt (Spec 2.2)
            if (_user.CurrentRole is not (UserRole.Manager or UserRole.Staff))
                return ServiceResult<string>.Fail("Bảo mật: Chỉ Nhân viên hoặc Quản lý được phép lập đề xuất hoàn tiền.");

            if (string.IsNullOrWhiteSpace(req.Reason) || req.RefundAmountVnd <= 0)
                return ServiceResult<string>.Fail("Bắt buộc nhập số tiền hoàn (>0) và lý do hoàn tiền.");

            lock (_store.SyncLock)
            {
                var order = _store.RegistrationOrders.FirstOrDefault(o => o.Id == req.RegistrationOrderId);
                if (order is null) return ServiceResult<string>.Fail("Không tìm thấy phiếu đăng ký.");

                var rfd = new RefundRequest
                {
                    Id = $"RFD-0{_store.RefundRequests.Count + 1}",
                    BranchId = order.BranchId,
                    RegistrationOrderId = order.Id,
                    MemberId = order.MemberId,
                    MemberPackageId = order.CreatedMemberPackageId ?? $"mp-{order.MemberId}-a",
                    RefundAmountVnd = req.RefundAmountVnd,
                    SessionsToRevoke = Math.Max(0, req.SessionsToRevoke),
                    Reason = Sanitize(req.Reason),
                    Status = RefundApprovalStatus.PendingManagerApproval,
                    RequestedBy = _user.CurrentActorName,
                    RequestedAtUtc = _user.SimulatedNow.ToUniversalTime()
                };
                _store.RefundRequests.Insert(0, rfd);

                RecordAudit("PROPOSE_REFUND", "RefundRequest", rfd.Id, rfd.Reason, "None", $"Đề xuất hoàn {rfd.RefundAmountVnd:N0} đ, thu hồi {rfd.SessionsToRevoke} buổi tập");
                _store.MarkChanged("refunds", "auditLogs");
                return ServiceResult<string>.Ok(rfd.Id, $"Đã gửi đề xuất hoàn tiền {rfd.Id} ({rfd.RefundAmountVnd:N0} đ). Chờ Quản lý phê duyệt.");
            }
        }
        catch (SecurityAccessDeniedException ex)
        {
            return ServiceResult<string>.Fail(ex.Message);
        }
    }

    public ServiceResult<bool> ReviewRefund(string refundId, bool approve, string managerNote)
    {
        try
        {
            if (!PermissionMatrix.CanApprove(_user.CurrentRole, AppFeature.RefundAndSpecialDiscount))
                return ServiceResult<bool>.Fail("Bảo mật: Chỉ Quản lý mới có quyền Phê duyệt hoàn tiền (Nhân viên chỉ được đề xuất).");

            lock (_store.SyncLock)
            {
                var rfd = _store.RefundRequests.FirstOrDefault(r => r.Id == refundId);
                if (rfd is null) return ServiceResult<bool>.Fail("Không tìm thấy yêu cầu hoàn tiền.");

                if (rfd.Status != RefundApprovalStatus.PendingManagerApproval)
                    return ServiceResult<bool>.Fail("Yêu cầu hoàn tiền này đã được xử lý.");

                rfd.ApprovedBy = _user.CurrentActorName;
                rfd.ProcessedAtUtc = _user.SimulatedNow.ToUniversalTime();

                if (!approve)
                {
                    rfd.Status = RefundApprovalStatus.Rejected;
                    RecordAudit("REJECT_REFUND", "RefundRequest", rfd.Id, managerNote, "Pending", "Rejected");
                    _store.MarkChanged("refunds", "auditLogs");
                    return ServiceResult<bool>.Ok(true, $"Đã từ chối yêu cầu hoàn tiền {rfd.Id}.");
                }

                var order = _store.RegistrationOrders.FirstOrDefault(o => o.Id == rfd.RegistrationOrderId);
                if (order is null) return ServiceResult<bool>.Fail("Không tìm thấy phiếu đăng ký gốc để hoàn tiền.");
                rfd.Status = RefundApprovalStatus.ApprovedAndRefunded;
                order.Status = RegistrationPaymentStatus.Refunded;

                // PS-04: Tự động thu hồi số buổi tập tương ứng từ gói tập qua sổ buổi tập bất biến
                var pkg = _store.MemberPackages.FirstOrDefault(p => p.Id == rfd.MemberPackageId);
                if (pkg is not null && rfd.SessionsToRevoke > 0)
                {
                    var revoke = Math.Min(pkg.RemainingSessions, rfd.SessionsToRevoke);
                    pkg.RemainingSessions -= revoke;
                    _store.SessionLedger.Add(new SessionLedgerEntry
                    {
                        MemberId = rfd.MemberId,
                        MemberPackageId = pkg.Id,
                        TransactionType = SessionTransactionType.ManualAdjustment,
                        DeltaSessions = -revoke,
                        ReferenceId = rfd.Id,
                        Reason = $"Thu hồi {revoke} buổi tập do hoàn tiền phiếu {order.Id} ({rfd.Reason})",
                        PerformedBy = _user.CurrentActorName
                    });
                }

                RecordAudit(
                    "APPROVE_REFUND",
                    "RefundRequest",
                    rfd.Id,
                    string.IsNullOrWhiteSpace(managerNote) ? rfd.Reason : managerNote,
                    "Pending",
                    $"Approved: Hoàn {rfd.RefundAmountVnd:N0} đ & Thu hồi {rfd.SessionsToRevoke} buổi tập");

                _store.MarkChanged("refunds", "registrationOrders", "memberPackages", "sessionLedger", "auditLogs");
                return ServiceResult<bool>.Ok(true, $"Đã duyệt hoàn tiền {rfd.RefundAmountVnd:N0} đ và tự động thu hồi {rfd.SessionsToRevoke} buổi tập.");
            }
        }
        catch (SecurityAccessDeniedException ex)
        {
            return ServiceResult<bool>.Fail(ex.Message);
        }
    }

    public ServiceResult<bool> ReconcileOrderWithBank(string orderId)
    {
        if (!_user.IsAuthenticated || _user.CurrentRole is not (UserRole.Manager or UserRole.Staff))
            return ServiceResult<bool>.Fail("Chỉ Quản lý hoặc Nhân viên đã đăng nhập mới được đối soát thanh toán ngân hàng.");

        lock (_store.SyncLock)
        {
            var order = _store.RegistrationOrders.FirstOrDefault(o => o.Id == orderId);
            if (order is null) return ServiceResult<bool>.Fail("Không tìm thấy phiếu đăng ký.");

            order.IsReconciledWithBank = true;
            RecordAudit("RECONCILE_PAYMENT", "PackageRegistrationOrder", order.Id, "Đối soát khớp sao kê ngân hàng", "Unreconciled", "Reconciled");
            _store.MarkChanged("registrationOrders", "auditLogs");
            return ServiceResult<bool>.Ok(true, $"Đã đối soát khớp giao dịch {order.BankReferenceCode} của phiếu {order.Id}.");
        }
    }

    public IReadOnlyList<CashierShiftClose> GetShiftClosures(string branchId)
        => _store.ShiftClosures.Where(s => s.BranchId == branchId).OrderByDescending(s => s.ShiftDate).ToList();

    public ServiceResult<string> CloseCashierShift(string branchId, string note)
    {
        if (!_user.IsAuthenticated || _user.CurrentRole is not (UserRole.Manager or UserRole.Staff))
            return ServiceResult<string>.Fail("Chỉ Quản lý hoặc Nhân viên đã đăng nhập mới được chốt ca thu ngân.");

        lock (_store.SyncLock)
        {
            var orders = _store.RegistrationOrders.Where(o => o.BranchId == branchId).ToList();
            var cash = orders.Where(o => o.PrimaryMethod == PaymentMethod.Cash).Sum(o => o.PaidAmountVnd);
            var qr = orders.Where(o => o.PrimaryMethod == PaymentMethod.VietQrTransfer).Sum(o => o.PaidAmountVnd);
            var card = orders.Where(o => o.PrimaryMethod is not (PaymentMethod.Cash or PaymentMethod.VietQrTransfer)).Sum(o => o.PaidAmountVnd);
            var refunded = _store.RefundRequests.Where(r => r.BranchId == branchId && r.Status == RefundApprovalStatus.ApprovedAndRefunded).Sum(r => r.RefundAmountVnd);
            var unreconciled = orders.Count(o => !o.IsReconciledWithBank);

            var shift = new CashierShiftClose
            {
                Id = $"SHF-{Guid.NewGuid().ToString("N")[..6].ToUpper()}",
                BranchId = branchId,
                ShiftDate = DateOnly.FromDateTime(_user.SimulatedNow.DateTime),
                TotalCashVnd = cash,
                TotalVietQrVnd = qr,
                TotalCardAndWalletVnd = card,
                TotalRefundVnd = refunded,
                TotalTransactions = orders.Count,
                DiscrepancyCount = unreconciled,
                Note = Sanitize(note),
                ClosedBy = _user.CurrentActorName
            };
            _store.ShiftClosures.Insert(0, shift);
            RecordAudit("CLOSE_CASHIER_SHIFT", "CashierShiftClose", shift.Id, shift.Note, "Open", $"Closed (Lệch/Chưa đối soát: {unreconciled})");
            _store.MarkChanged("cashierShiftClosures", "auditLogs");
            return ServiceResult<string>.Ok(shift.Id, $"Đã chốt ca thu ngân {shift.Id} thành công.");
        }
    }

    // =========================================================================
    // MODULE 5: INSTRUCTOR MANAGEMENT (IM-01..IM-06)
    // =========================================================================

    public IReadOnlyList<TimesheetEntry> GetTimesheets(string branchId, string? instructorId = null)
    {
        var query = _store.Timesheets.Where(t => t.BranchId == branchId);
        if (_user.CurrentRole == UserRole.Instructor)
            query = query.Where(t => t.InstructorId == _user.CurrentInstructorId);
        else if (!string.IsNullOrWhiteSpace(instructorId))
            query = query.Where(t => t.InstructorId == instructorId);

        return query.OrderByDescending(t => t.WorkDate).ToList();
    }

    public ServiceResult<string> AddManualTimesheet(string instructorId, DateOnly workDate, string title, long payVnd)
    {
        try
        {
            if (_user.CurrentRole != UserRole.Manager)
                return ServiceResult<string>.Fail("Chỉ Quản lý được bổ sung chấm công ca trực hoặc họp.");

            lock (_store.SyncLock)
            {
                var period = _store.PayrollPeriods.FirstOrDefault();
                if (period is not null && period.IsLocked)
                    return ServiceResult<string>.Fail("Kỳ lương tháng đã chốt khóa, chỉ có thể thêm dòng điều chỉnh có lý do.");

                var ts = new TimesheetEntry
                {
                    Id = $"ts-{Guid.NewGuid().ToString("N")[..5]}",
                    BranchId = _user.CurrentBranchId,
                    InstructorId = instructorId,
                    WorkDate = workDate,
                    Title = Sanitize(title),
                    BasePayVnd = payVnd,
                    ManagerVerified = true
                };
                _store.Timesheets.Insert(0, ts);
                _store.MarkChanged("timesheets");
                return ServiceResult<string>.Ok(ts.Id, $"Đã bổ sung chấm công '{ts.Title}' ({payVnd:N0} đ).");
            }
        }
        catch (SecurityAccessDeniedException ex)
        {
            return ServiceResult<string>.Fail(ex.Message);
        }
    }

    public IReadOnlyList<(SubstituteTeachingRequest Request, ClassSession Session, Instructor FromIns, Instructor ToIns)> GetSubstituteRequests(string branchId)
    {
        return _store.SubstituteRequests
            .Where(r => r.BranchId == branchId)
            .OrderByDescending(r => r.CreatedAtUtc)
            .Select(r => (
                Request: r,
                Session: _store.Sessions.FirstOrDefault(s => s.Id == r.SessionId),
                FromIns: _store.Instructors.FirstOrDefault(i => i.Id == r.FromInstructorId),
                ToIns: _store.Instructors.FirstOrDefault(i => i.Id == r.ToInstructorId)))
            .Where(x => x.Session is not null && x.FromIns is not null && x.ToIns is not null)
            .Select(x => (x.Request, x.Session!, x.FromIns!, x.ToIns!))
            .ToList();
    }

    public ServiceResult<string> CreateSubstituteRequest(string sessionId, string fromInstructorId, string toInstructorId, string reason)
    {
        if (!_user.IsAuthenticated || _user.CurrentRole is not (UserRole.Manager or UserRole.Staff or UserRole.Instructor))
            return ServiceResult<string>.Fail("Vui lòng đăng nhập với tài khoản hợp lệ để gửi yêu cầu dạy thay.");
        if (fromInstructorId == toInstructorId)
            return ServiceResult<string>.Fail("HLV nhận dạy thay phải khác HLV hiện tại.");
        if (string.IsNullOrWhiteSpace(reason))
            return ServiceResult<string>.Fail("Vui lòng nhập lý do nhờ dạy thay.");

        lock (_store.SyncLock)
        {
            var session = _store.Sessions.FirstOrDefault(s => s.Id == sessionId);
            if (session is null)
                return ServiceResult<string>.Fail("Không tìm thấy buổi học.");
            if (session.IsCancelled)
                return ServiceResult<string>.Fail("Lớp học đã bị hủy, không thể nhờ dạy thay.");
            if (_user.SimulatedNow >= session.StartTime)
                return ServiceResult<string>.Fail("Buổi tập đã diễn ra hoặc đã hoàn thành, không thể nhờ dạy thay.");

            var req = new SubstituteTeachingRequest
            {
                Id = $"sub-{Guid.NewGuid().ToString("N")[..5]}",
                BranchId = _user.CurrentBranchId,
                SessionId = sessionId,
                FromInstructorId = fromInstructorId,
                ToInstructorId = toInstructorId,
                Reason = Sanitize(reason),
                Status = SubstituteRequestStatus.PendingPeerAccept
            };
            _store.SubstituteRequests.Insert(0, req);
            _store.MarkChanged("substituteRequests");
            return ServiceResult<string>.Ok(req.Id, "Đã gửi yêu cầu nhờ đồng nghiệp dạy thay. Chờ đồng nghiệp xác nhận.");
        }
    }

    public ServiceResult<bool> PeerAcceptSubstituteRequest(string requestId)
    {
        if (!_user.IsAuthenticated || _user.CurrentRole is not (UserRole.Manager or UserRole.Staff or UserRole.Instructor))
            return ServiceResult<bool>.Fail("Vui lòng đăng nhập với tài khoản hợp lệ để xác nhận dạy thay.");

        lock (_store.SyncLock)
        {
            var req = _store.SubstituteRequests.FirstOrDefault(r => r.Id == requestId);
            if (req is null) return ServiceResult<bool>.Fail("Không tìm thấy yêu cầu dạy thay.");

            req.Status = SubstituteRequestStatus.PendingManagerApproval;
            _store.MarkChanged("substituteRequests");
            return ServiceResult<bool>.Ok(true, "HLV dạy thay đã đồng ý nhận lớp. Chờ Quản lý phê duyệt.");
        }
    }

    public ServiceResult<bool> ManagerApproveSubstituteRequest(string requestId, bool approve)
    {
        if (!_user.IsAuthenticated || _user.CurrentRole != UserRole.Manager)
            return ServiceResult<bool>.Fail("Chỉ Quản lý mới có quyền duyệt yêu cầu dạy thay.");

        lock (_store.SyncLock)
        {
            var req = _store.SubstituteRequests.FirstOrDefault(r => r.Id == requestId);
            if (req is null) return ServiceResult<bool>.Fail("Không tìm thấy yêu cầu dạy thay.");

            if (!approve)
            {
                req.Status = SubstituteRequestStatus.Rejected;
                _store.MarkChanged("substituteRequests");
                return ServiceResult<bool>.Ok(true, "Quản lý đã từ chối yêu cầu dạy thay.");
            }

            var session = _store.Sessions.FirstOrDefault(s => s.Id == req.SessionId);
            if (session is null || session.IsCancelled || _user.SimulatedNow >= session.StartTime)
                return ServiceResult<bool>.Fail("Buổi tập đã hoàn thành hoặc đã hủy, không thể duyệt đổi giảng viên.");

            req.Status = SubstituteRequestStatus.Approved;
            session.InstructorId = req.ToInstructorId;
            session.InstructorConfirmed = true;

            RecordAudit("APPROVE_SUBSTITUTE", "SubstituteTeachingRequest", req.Id, req.Reason, req.FromInstructorId, req.ToInstructorId);
            _store.MarkChanged("substituteRequests", "classSessions", "auditLogs");
            return ServiceResult<bool>.Ok(true, "Quản lý đã duyệt đổi giảng viên và cập nhật phân công giảng dạy.");
        }
    }

    public IReadOnlyList<InstructorPayrollSummaryDto> GetPayrollSummaries(string branchId, string periodMonth = "11/2026")
    {
        PermissionMatrix.EnforceRead(_user.CurrentRole, AppFeature.InstructorPayroll, "Bảng lương & Hoa hồng HLV");

        var instructors = _store.Instructors.Where(i => i.BranchId == branchId).ToList();
        if (_user.CurrentRole == UserRole.Instructor)
            instructors = instructors.Where(i => i.Id == _user.CurrentInstructorId).ToList();

        var isLocked = _store.PayrollPeriods.FirstOrDefault(p => p.PeriodMonth == periodMonth)?.IsLocked ?? false;
        var results = new List<InstructorPayrollSummaryDto>();

        foreach (var ins in instructors)
        {
            var sessions = _store.Sessions.Where(s => s.BranchId == branchId && !s.IsCancelled && s.InstructorId == ins.Id).ToList();
            var assistantSessions = _store.Sessions.Where(s => s.BranchId == branchId && !s.IsCancelled && s.AssistantInstructorId == ins.Id).ToList();

            var totalStudents = 0;
            var totalCap = 0;
            long tierBonus = 0;
            long privateComm = 0;

            foreach (var s in sessions)
            {
                var count = _store.Bookings.Count(b => b.SessionId == s.Id && b.Status is BookingStatus.Confirmed or BookingStatus.Attended);
                totalStudents += count;
                totalCap += s.MaxCapacity;

                // Thưởng bậc thang khi lớp đông >= 6 học viên
                if (count >= 6) tierBonus += 100_000;

                if (s.ClassType == ClassType.Private && count > 0)
                {
                    privateComm += (long)(1_400_000m * (ins.PrivateCommissionPercent / 100m));
                }
            }

            var extraTimesheetPay = _store.Timesheets
                .Where(t => t.InstructorId == ins.Id && t.SessionId is null)
                .Sum(t => t.BasePayVnd);

            var basePay = (sessions.Count * ins.BaseRatePerSessionVnd) + (assistantSessions.Count * ins.AssistantRateVnd) + extraTimesheetPay;
            var adj = _store.PayrollAdjustments
                .Where(a => a.PeriodMonth == periodMonth && a.InstructorId == ins.Id)
                .Sum(a => a.DeltaAmountVnd);

            var occ = totalCap > 0 ? Math.Round(100.0 * totalStudents / totalCap, 1) : 0;

            results.Add(new InstructorPayrollSummaryDto(
                ins,
                sessions.Count,
                assistantSessions.Count,
                totalStudents,
                occ,
                basePay,
                tierBonus,
                privateComm,
                adj,
                basePay + tierBonus + privateComm + adj,
                isLocked));
        }

        return results;
    }

    public IReadOnlyList<PayrollAdjustmentLine> GetPayrollAdjustments(string periodMonth = "11/2026", string? instructorId = null)
    {
        PermissionMatrix.EnforceRead(_user.CurrentRole, AppFeature.InstructorPayroll, "Dòng điều chỉnh lương");
        var q = _store.PayrollAdjustments.Where(a => a.PeriodMonth == periodMonth);
        if (_user.CurrentRole == UserRole.Instructor)
            q = q.Where(a => a.InstructorId == _user.CurrentInstructorId);
        else if (!string.IsNullOrWhiteSpace(instructorId))
            q = q.Where(a => a.InstructorId == instructorId);
        return q.OrderByDescending(a => a.CreatedAtUtc).ToList();
    }

    public ServiceResult<bool> AddPayrollAdjustment(string instructorId, long deltaVnd, string reason, string periodMonth = "11/2026")
    {
        try
        {
            PermissionMatrix.EnforceWrite(_user.CurrentRole, AppFeature.InstructorPayroll, "Thêm dòng điều chỉnh lương/thưởng HLV");
            if (deltaVnd == 0 || string.IsNullOrWhiteSpace(reason))
                return ServiceResult<bool>.Fail("Điều chỉnh lương/thưởng bắt buộc phải có số tiền khác 0 và lý do rõ ràng.");

            lock (_store.SyncLock)
            {
                var ins = _store.Instructors.FirstOrDefault(i => i.Id == instructorId);
                if (ins is null) return ServiceResult<bool>.Fail("Không tìm thấy HLV.");

                _store.PayrollAdjustments.Insert(0, new PayrollAdjustmentLine
                {
                    PeriodMonth = periodMonth,
                    InstructorId = instructorId,
                    DeltaAmountVnd = deltaVnd,
                    Reason = Sanitize(reason),
                    CreatedBy = _user.CurrentActorName
                });

                RecordAudit("PAYROLL_ADJUSTMENT", "PayrollAdjustmentLine", instructorId, reason, "0", $"{ins.FullName}: {(deltaVnd > 0 ? "+" : "")}{deltaVnd:N0} đ");
                _store.MarkChanged("payrollLines", "auditLogs");
                return ServiceResult<bool>.Ok(true, $"Đã ghi dòng điều chỉnh {(deltaVnd > 0 ? "+" : "")}{deltaVnd:N0} đ cho {ins.FullName}.");
            }
        }
        catch (SecurityAccessDeniedException ex)
        {
            return ServiceResult<bool>.Fail(ex.Message);
        }
    }

    public ServiceResult<bool> LockPayrollPeriod(string branchId, string periodMonth = "11/2026")
    {
        try
        {
            PermissionMatrix.EnforceWrite(_user.CurrentRole, AppFeature.InstructorPayroll, "Chốt & Khóa kỳ lương");
            lock (_store.SyncLock)
            {
                var period = _store.PayrollPeriods.FirstOrDefault(p => p.PeriodMonth == periodMonth);
                if (period is null)
                {
                    period = new PayrollPeriod { Id = $"pay-{periodMonth}", BranchId = branchId, PeriodMonth = periodMonth };
                    _store.PayrollPeriods.Add(period);
                }

                period.IsLocked = true;
                period.LockedAtUtc = _user.SimulatedNow.ToUniversalTime();
                period.LockedBy = _user.CurrentActorName;

                RecordAudit("LOCK_PAYROLL", "PayrollPeriod", period.Id, "Chốt bảng lương cuối tháng", "Open", "Locked (Chỉ cho phép dòng điều chỉnh)");
                _store.MarkChanged("payrollPeriods", "auditLogs");
                return ServiceResult<bool>.Ok(true, $"Đã chốt và khóa dữ liệu kỳ lương {periodMonth}. Từ thời điểm này chỉ được phép thêm dòng điều chỉnh có lý do.");
            }
        }
        catch (SecurityAccessDeniedException ex)
        {
            return ServiceResult<bool>.Fail(ex.Message);
        }
    }

    // =========================================================================
    // MODULE 6: NOTIFICATIONS (NT)
    // =========================================================================

    public IReadOnlyList<NotificationTemplate> GetNotificationTemplates() => _store.NotificationTemplates.ToList();

    public ServiceResult<bool> UpdateNotificationTemplate(NotificationTemplate updated)
    {
        try
        {
            PermissionMatrix.EnforceWrite(_user.CurrentRole, AppFeature.NotificationsAndTemplates, "Cấu hình mẫu thông báo");
            lock (_store.SyncLock)
            {
                var existing = _store.NotificationTemplates.FirstOrDefault(t => t.Id == updated.Id);
                if (existing is null) return ServiceResult<bool>.Fail("Không tìm thấy mẫu thông báo.");

                existing.TemplateVi = Sanitize(updated.TemplateVi);
                existing.TemplateEn = Sanitize(updated.TemplateEn);
                existing.DefaultChannel = updated.DefaultChannel;
                existing.IsEnabled = updated.IsEnabled;
                _store.MarkChanged("notificationTemplates");
                return ServiceResult<bool>.Ok(true, $"Đã cập nhật mẫu thông báo '{existing.Name}'.");
            }
        }
        catch (SecurityAccessDeniedException ex)
        {
            return ServiceResult<bool>.Fail(ex.Message);
        }
    }

    public IReadOnlyList<NotificationLog> GetNotificationLogs(string branchId)
        => _store.NotificationLogs.Where(l => l.BranchId == branchId).OrderByDescending(l => l.SentAtUtc).ToList();

    public ServiceResult<string> SendManualOrCampaignNotification(
        NotificationEventType eventType, NotificationChannel channel, string recipientName, string contact, string message, bool isUrgentBypassQuietHours = false)
    {
        if (!_user.IsAuthenticated || _user.CurrentRole is not (UserRole.Manager or UserRole.Staff))
            return ServiceResult<string>.Fail("Chỉ Quản lý hoặc Nhân viên được gửi thông báo thủ công.");

        lock (_store.SyncLock)
        {
            var localHour = _user.SimulatedNow.ToOffset(TimeSpan.FromHours(7)).Hour;
            var isQuietHours = localHour >= 22 || localHour < 7;
            var status = (isQuietHours && !isUrgentBypassQuietHours && eventType != NotificationEventType.ClassCancelledOrChanged)
                ? "QueuedQuietHours (Chờ 07:00 sáng)"
                : "Delivered";

            var cost = 0;

            var log = new NotificationLog
            {
                BranchId = _user.CurrentBranchId,
                EventType = eventType,
                Channel = channel,
                RecipientName = Sanitize(recipientName),
                RecipientContact = Sanitize(contact),
                Content = Sanitize(message),
                DeliveryStatus = status,
                CostVnd = cost,
                SentAtUtc = _user.SimulatedNow.ToUniversalTime()
            };
            _store.NotificationLogs.Insert(0, log);
            _store.MarkChanged("notificationLogs");

            var channelLabel = StudioDisplayText.GetNotificationChannelVi(channel);
            var statusLabel = StudioDisplayText.GetDeliveryStatusVi(status);
            return ServiceResult<string>.Ok(log.Id, $"Đã gửi thông báo qua {channelLabel} tới {recipientName} ({statusLabel}).");
        }
    }

    private static bool IsOccurredNotification(NotificationLog log, DateTimeOffset nowUtc)
        => log.SentAtUtc <= nowUtc || string.Equals(log.DeliveryStatus, "Delivered", StringComparison.OrdinalIgnoreCase);

    public ServiceResult<bool> DeleteNotificationLog(string notificationId)
    {
        if (!_user.IsAuthenticated)
            return ServiceResult<bool>.Fail("Vui lòng đăng nhập để xóa thông báo.");

        lock (_store.SyncLock)
        {
            var log = _store.NotificationLogs.FirstOrDefault(l => l.Id == notificationId);
            if (log is null)
                return ServiceResult<bool>.Fail("Không tìm thấy thông báo cần xóa.");

            var isAllowed = _user.CurrentRole is UserRole.Manager or UserRole.Staff
                || (_user.CurrentRole == UserRole.Member && log.RecipientName.Equals(_user.CurrentActorName, StringComparison.OrdinalIgnoreCase));
            if (!isAllowed)
                return ServiceResult<bool>.Fail("Bạn không có quyền xóa thông báo này.");

            if (!IsOccurredNotification(log, _user.SimulatedNow.ToUniversalTime()))
                return ServiceResult<bool>.Fail("Chỉ có thể xóa các thông báo đã diễn ra.");

            _store.NotificationLogs.Remove(log);
            _store.MarkDeleted("notificationLogs", log.Id);
            RecordAudit("DELETE_NOTIFICATION", "NotificationLog", log.Id, "Xóa thông báo đã diễn ra", log.RecipientName, "Deleted");
            _store.MarkChanged("auditLogs");
            return ServiceResult<bool>.Ok(true, "Đã xóa thông báo đã diễn ra.");
        }
    }

    public ServiceResult<int> DeletePastNotificationLogs(string branchId)
    {
        if (!_user.IsAuthenticated)
            return ServiceResult<int>.Fail("Vui lòng đăng nhập để xóa thông báo.");

        if (_user.CurrentRole == UserRole.Instructor)
            return ServiceResult<int>.Fail("Vai trò Giảng viên không được xóa danh sách thông báo chung.");

        lock (_store.SyncLock)
        {
            var nowUtc = _user.SimulatedNow.ToUniversalTime();
            var targets = _store.NotificationLogs
                .Where(l => l.BranchId == branchId && IsOccurredNotification(l, nowUtc))
                .Where(l => _user.CurrentRole != UserRole.Member || l.RecipientName.Equals(_user.CurrentActorName, StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (targets.Count == 0)
                return ServiceResult<int>.Ok(0, "Không có thông báo đã diễn ra nào để xóa.");

            foreach (var item in targets)
            {
                _store.NotificationLogs.Remove(item);
                _store.MarkDeleted("notificationLogs", item.Id);
            }

            RecordAudit("DELETE_PAST_NOTIFICATIONS", "NotificationLog", branchId, $"Xóa {targets.Count} thông báo đã diễn ra", $"{targets.Count} thông báo", "0 thông báo");
            _store.MarkChanged("auditLogs");
            return ServiceResult<int>.Ok(targets.Count, $"Đã xóa {targets.Count} thông báo đã diễn ra.");
        }
    }

    // =========================================================================
    // MODULE 7: DASHBOARD & REPORTS (DR)
    // =========================================================================

    public StudioDashboardMetricsDto GetDashboardMetrics(string branchId)
    {
        _store.ExpireOverduePackages(DateOnly.FromDateTime(_user.SimulatedNow.DateTime));
        var orders = _store.RegistrationOrders.Where(o => o.BranchId == branchId).ToList();
        var refunds = _store.RefundRequests.Where(r => r.BranchId == branchId && r.Status == RefundApprovalStatus.ApprovedAndRefunded).ToList();

        var collectedRevenue = orders.Sum(o => o.PaidAmountVnd) - refunds.Sum(r => r.RefundAmountVnd);
        var debt = orders.Sum(o => o.DebtAmountVnd);

        var branchMemberIds = _store.Members
            .Where(m => m.BranchId == branchId)
            .Select(m => m.Id)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var branchPackages = _store.MemberPackages
            .Where(p => branchMemberIds.Contains(p.MemberId))
            .ToList();

        var totalSold = branchPackages.Sum(p => p.TotalSessions);
        var totalRemaining = branchPackages.Sum(p => p.RemainingSessions);
        var totalUsed = Math.Max(0, totalSold - totalRemaining);

        // Tính doanh thu ghi nhận thực tế từ đơn giá từng buổi theo gói tập / phiếu đăng ký trong database
        var pkgPricePerSessionByDef = _store.PackageDefinitions
            .Where(d => d.TotalSessions > 0)
            .ToDictionary(d => d.Id, d => (double)d.PriceVnd / d.TotalSessions);
        var orderPricePerSessionByPkg = orders
            .Where(o => !string.IsNullOrWhiteSpace(o.CreatedMemberPackageId) && o.SessionsGranted > 0)
            .GroupBy(o => o.CreatedMemberPackageId!)
            .ToDictionary(g => g.Key, g => (double)g.First().FinalAmountVnd / g.First().SessionsGranted);

        long recognizedRevenue = 0;
        foreach (var pkg in branchPackages)
        {
            var used = Math.Max(0, pkg.TotalSessions - pkg.RemainingSessions);
            if (used <= 0) continue;

            double unitPrice = 0;
            if (orderPricePerSessionByPkg.TryGetValue(pkg.Id, out var fromOrder))
                unitPrice = fromOrder;
            else if (pkgPricePerSessionByDef.TryGetValue(pkg.PackageDefinitionId, out var fromDef))
                unitPrice = fromDef;

            recognizedRevenue += (long)Math.Round(used * unitPrice);
        }

        var activeSessions = _store.Sessions.Where(s => s.BranchId == branchId && !s.IsCancelled && !s.IsDraft).ToList();
        var activeSessionIds = activeSessions.Select(s => s.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var totalCap = activeSessions.Sum(s => s.MaxCapacity);
        var branchBookings = _store.Bookings.Where(b => activeSessionIds.Contains(b.SessionId)).ToList();
        var totalBooked = branchBookings.Count(b => b.Status is BookingStatus.Confirmed or BookingStatus.Attended);
        var occupancy = totalCap > 0 ? Math.Min(100, (int)Math.Round(100.0 * totalBooked / totalCap)) : 0;

        var allBookings = branchBookings.Count;
        var noShowOrLate = branchBookings.Count(b => b.Status is BookingStatus.NoShow or BookingStatus.LateCancelled);
        var noShowRate = allBookings > 0 ? (int)Math.Round(100.0 * noShowOrLate / allBookings) : 0;

        var totalLeads = _store.Leads.Count(l => l.BranchId == branchId);
        var convertedLeads = _store.Leads.Count(l => l.BranchId == branchId && l.Stage == LeadStage.ConvertedToMember);
        var trialConv = totalLeads > 0 ? (int)Math.Round(100.0 * convertedLeads / totalLeads) : 0;

        // Tỷ lệ khách quay lại tính 100% từ dữ liệu CustomerCohorts hoặc số học viên gia hạn >= 2 gói trong database
        var latestCohort = _store.CustomerCohorts
            .Where(c => c.BranchId == branchId)
            .OrderByDescending(c => c.Year)
            .ThenByDescending(c => c.Month)
            .FirstOrDefault();
        int retentionRate;
        if (latestCohort is not null)
        {
            retentionRate = latestCohort.RetentionRatePercent;
        }
        else
        {
            var membersWithPackages = branchPackages.GroupBy(p => p.MemberId).ToList();
            var renewedMembers = membersWithPackages.Count(g => g.Count() >= 2);
            retentionRate = membersWithPackages.Count > 0
                ? (int)Math.Round(100.0 * renewedMembers / membersWithPackages.Count)
                : 0;
        }

        var notifyCost = _store.NotificationLogs.Where(n => n.BranchId == branchId).Sum(n => n.CostVnd);

        return new StudioDashboardMetricsDto(
            CollectedRevenueVnd: Math.Max(0, collectedRevenue),
            RecognizedRevenueVnd: recognizedRevenue,
            OutstandingDebtVnd: debt,
            NewMembersCount: branchMemberIds.Count,
            OverallOccupancyPercent: occupancy,
            TotalSessionsSold: totalSold,
            TotalSessionsUsed: totalUsed,
            TotalSessionsRemainingLiability: totalRemaining,
            RetentionRatePercent: retentionRate,
            NoShowAndLateCancelPercent: noShowRate,
            TrialConversionPercent: trialConv,
            TotalNotificationCostVnd: notifyCost);
    }

    public IReadOnlyList<PeriodCustomerComparisonDto> GetCustomerPeriodComparisons(string branchId, bool byQuarter = false)
    {
        var cohorts = _store.CustomerCohorts
            .Where(c => c.BranchId == branchId)
            .OrderBy(c => c.Year)
            .ThenBy(c => c.Month)
            .ToList();

        var results = new List<PeriodCustomerComparisonDto>();

        if (!byQuarter)
        {
            PeriodCustomerComparisonDto? prev = null;
            foreach (var c in cohorts)
            {
                double? activeGrowth = prev is not null && prev.ActiveMembersCount > 0
                    ? Math.Round((c.ActiveMembersCount - prev.ActiveMembersCount) * 100.0 / prev.ActiveMembersCount, 1)
                    : null;
                int? newDelta = prev is not null ? c.NewMembersCount - prev.NewMembersCount : null;
                int? retDelta = prev is not null ? c.RetentionRatePercent - prev.RetentionRatePercent : null;

                var dto = new PeriodCustomerComparisonDto(
                    c.PeriodLabel,
                    c.NewLeadsCount,
                    c.NewMembersCount,
                    c.ActiveMembersCount,
                    c.TrialConversionPercent,
                    c.RetentionRatePercent,
                    c.DormantOrChurnPercent,
                    activeGrowth,
                    newDelta,
                    retDelta);
                results.Add(dto);
                prev = dto;
            }
        }
        else
        {
            var quarterGroups = cohorts
                .GroupBy(c => (c.Year, c.Quarter))
                .OrderBy(g => g.Key.Year)
                .ThenBy(g => g.Key.Quarter)
                .ToList();

            PeriodCustomerComparisonDto? prev = null;
            foreach (var g in quarterGroups)
            {
                var list = g.ToList();
                var leads = list.Sum(x => x.NewLeadsCount);
                var newMem = list.Sum(x => x.NewMembersCount);
                var active = list.Last().ActiveMembersCount;
                var trialConv = (int)Math.Round(list.Average(x => x.TrialConversionPercent));
                var retention = (int)Math.Round(list.Average(x => x.RetentionRatePercent));
                var churn = (int)Math.Round(list.Average(x => x.DormantOrChurnPercent));

                double? activeGrowth = prev is not null && prev.ActiveMembersCount > 0
                    ? Math.Round((active - prev.ActiveMembersCount) * 100.0 / prev.ActiveMembersCount, 1)
                    : null;
                int? newDelta = prev is not null ? newMem - prev.NewMembersCount : null;
                int? retDelta = prev is not null ? retention - prev.RetentionRatePercent : null;

                var dto = new PeriodCustomerComparisonDto(
                    $"Q{g.Key.Quarter}/{g.Key.Year}",
                    leads,
                    newMem,
                    active,
                    trialConv,
                    retention,
                    churn,
                    activeGrowth,
                    newDelta,
                    retDelta);
                results.Add(dto);
                prev = dto;
            }
        }

        return results;
    }

    public string ExportReportCsv(string branchId, string reportType)
    {
        var sb = new StringBuilder();
        var m = GetDashboardMetrics(branchId);
        sb.AppendLine("ChiSo,GiaTri,DonVi");
        sb.AppendLine($"Doanh thu thu ve (Cash-in),{m.CollectedRevenueVnd},VND");
        sb.AppendLine($"Doanh thu ghi nhan (Theo so buoi da tap),{m.RecognizedRevenueVnd},VND");
        sb.AppendLine($"Tong so buoi da ban,{m.TotalSessionsSold},Buoi");
        sb.AppendLine($"Tong so buoi da su dung,{m.TotalSessionsUsed},Buoi");
        sb.AppendLine($"So buoi con ton (Nghia vu phuc vu),{m.TotalSessionsRemainingLiability},Buoi");
        sb.AppendLine($"Ty le lap day lop,{m.OverallOccupancyPercent},%");
        sb.AppendLine($"Ty le khach quay lai (Retention 30d),{m.RetentionRatePercent},%");
        return sb.ToString();
    }

    private void RecordAudit(string action, string entityType, string entityId, string reason, string beforeVal, string afterVal)
    {
        _store.AppendAuditLog(new AuditLogEntry
        {
            BranchId = _user.CurrentBranchId,
            ActorName = _user.CurrentActorName,
            ActorRole = _user.CurrentRole,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            Reason = Sanitize(reason),
            BeforeValue = beforeVal,
            AfterValue = afterVal
        });
    }

    private static string Sanitize(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return "";
        return WebUtility.HtmlDecode(input.Trim()).Replace("<", "‹").Replace(">", "›");
    }
}

