using System.Net;
using PilatesStudio.Application.DTOs;
using PilatesStudio.Application.Interfaces;
using PilatesStudio.Application.Security;
using PilatesStudio.Domain.Entities;
using PilatesStudio.Domain.Enums;
using PilatesStudio.Domain.Rules;

namespace PilatesStudio.Infrastructure.Services;

/// <summary>
/// Triển khai nghiệp vụ Bước 4: Module 2 (CRM – Quản lý khách hàng & Lead Pipeline)
/// và Module 3 (Membership & Package – Gói tập, Bảo lưu, Gia hạn nối tiếp, Sổ cái Credit bất biến).
/// </summary>
public sealed class CrmAndPackageService : ICrmAndPackageService
{
    private readonly InMemoryStudioStore _store;
    private readonly ICurrentUserContext _user;

    public CrmAndPackageService(InMemoryStudioStore store, ICurrentUserContext user)
    {
        _store = store;
        _user = user;
    }

    public IReadOnlyList<MemberSummaryDto> GetMemberSummaries(
        string branchId,
        string? searchKeyword = null,
        MemberStatus? statusFilter = null,
        string? sourceFilter = null,
        string? tagFilter = null,
        string? segmentFilter = null)
    {
        PermissionMatrix.EnforceRead(_user.CurrentRole, AppFeature.MemberProfile, "Danh sách hội viên");
        _store.ExpireOverduePackages(DateOnly.FromDateTime(_user.SimulatedNow.DateTime));

        var query = _store.Members.Where(m => m.BranchId == branchId && !m.IsDeleted);

        // Bảo mật phạm vi 'own': Hội viên chỉ xem được hồ sơ của chính mình; HLV chỉ xem học viên có trong lớp mình dạy
        if (_user.CurrentRole == UserRole.Member)
        {
            query = query.Where(m => m.Id == _user.CurrentMemberId);
        }
        else if (_user.CurrentRole == UserRole.Instructor)
        {
            var mySessionIds = _store.Sessions
                .Where(s => s.InstructorId == _user.CurrentInstructorId || s.AssistantInstructorId == _user.CurrentInstructorId)
                .Select(s => s.Id)
                .ToHashSet();
            var myStudentIds = _store.Bookings
                .Where(b => mySessionIds.Contains(b.SessionId))
                .Select(b => b.MemberId)
                .ToHashSet();
            query = query.Where(m => myStudentIds.Contains(m.Id) || m.PreferredInstructorId == _user.CurrentInstructorId);
        }

        if (!string.IsNullOrWhiteSpace(searchKeyword))
        {
            var kw = searchKeyword.Trim();
            query = query.Where(m => m.FullName.Contains(kw, StringComparison.OrdinalIgnoreCase)
                                  || m.Phone.Contains(kw, StringComparison.OrdinalIgnoreCase)
                                  || m.Email.Contains(kw, StringComparison.OrdinalIgnoreCase));
        }

        if (statusFilter.HasValue)
            query = query.Where(m => m.Status == statusFilter.Value);

        if (!string.IsNullOrWhiteSpace(sourceFilter))
            query = query.Where(m => m.Source.Equals(sourceFilter, StringComparison.OrdinalIgnoreCase));

        if (!string.IsNullOrWhiteSpace(tagFilter))
            query = query.Where(m => m.Tags.Any(t => t.Contains(tagFilter, StringComparison.OrdinalIgnoreCase)));

        var list = query.Select(BuildMemberSummary).ToList();

        return segmentFilter switch
        {
            "ExpiringSoon" => list.Where(x => x.IsExpiringWithin7Days).ToList(),
            "Dormant30Days" => list.Where(x => x.IsDormantOver30Days).ToList(),
            "HealthWarning" => list.Where(x => x.Member.HasHealthWarning).ToList(),
            "LongTerm" => list.Where(x => x.IsLongTermMember).ToList(),
            "Vip" => list.Where(x => x.Member.Tags.Any(t => t.Equals("VIP", StringComparison.OrdinalIgnoreCase))).ToList(),
            _ => list
        };
    }

    public MemberSummaryDto? GetMemberSummary(string memberId)
    {
        PermissionMatrix.EnforceRead(_user.CurrentRole, AppFeature.MemberProfile, "Chi tiết hồ sơ hội viên");
        _store.ExpireOverduePackages(DateOnly.FromDateTime(_user.SimulatedNow.DateTime));

        if (_user.CurrentRole == UserRole.Member && memberId != _user.CurrentMemberId)
            throw new SecurityAccessDeniedException("Bạn chỉ được xem hồ sơ của chính mình.");

        var member = _store.Members.FirstOrDefault(m => m.Id == memberId);
        return member is null ? null : BuildMemberSummary(member);
    }

    public ServiceResult<string> CreateOrUpdateMember(CreateOrUpdateMemberRequest req)
    {
        try
        {
            PermissionMatrix.EnforceWrite(_user.CurrentRole, AppFeature.MemberProfile, "Tạo/Cập nhật hồ sơ hội viên");

            if (_user.CurrentRole == UserRole.Member && req.ExistingMemberId != _user.CurrentMemberId)
                return ServiceResult<string>.Fail("Bảo mật: Hội viên chỉ được cập nhật hồ sơ của chính mình.");

            if (!string.IsNullOrWhiteSpace(req.ExistingMemberId) && _user.CurrentRole is not (UserRole.Manager or UserRole.Member))
                return ServiceResult<string>.Fail("Bảo mật: Chỉ Admin (Quản lý) mới có quyền chỉnh sửa thông tin hồ sơ học viên.");

            if (string.IsNullOrWhiteSpace(req.FullName) || string.IsNullOrWhiteSpace(req.Phone))
                return ServiceResult<string>.Fail("Họ tên và Số điện thoại (định danh chính) là bắt buộc.");

            var cleanPhone = Sanitize(req.Phone);
            lock (_store.SyncLock)
            {
                // Kiểm tra trùng số điện thoại (bỏ qua bản đã xóa mềm để bản mới ghi đè thông tin cũ)
                var duplicate = _store.Members.FirstOrDefault(m =>
                    !m.IsDeleted &&
                    m.Phone.Replace(" ", "") == cleanPhone.Replace(" ", "") &&
                    m.Id != req.ExistingMemberId);

                if (duplicate is not null)
                    return ServiceResult<string>.Fail($"Số điện thoại '{cleanPhone}' đã tồn tại trên hồ sơ hội viên '{duplicate.FullName}' ({duplicate.Id}), không thể đăng ký hoặc điền trùng.");

                var tags = req.TagsCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Select(Sanitize)
                    .ToList();

                if (string.IsNullOrWhiteSpace(req.ExistingMemberId))
                {
                    var newMember = new Member
                    {
                        Id = $"mem-{Guid.NewGuid().ToString("N")[..6]}",
                        BranchId = req.BranchId,
                        FullName = Sanitize(req.FullName),
                        Phone = cleanPhone,
                        Email = Sanitize(req.Email),
                        BirthDate = req.BirthDate,
                        Gender = Sanitize(req.Gender),
                        EmergencyContact = Sanitize(req.EmergencyContact),
                        Status = req.Status,
                        Source = Sanitize(req.Source),
                        Tags = tags,
                        MarketingConsent = req.MarketingConsent
                    };
                    _store.Members.Add(newMember);
                    var tempPwd = AccountService.GenerateOneTimeTempPassword();
                    _store.UserAccounts.Insert(0, new UserAccount
                    {
                        Id = $"acc-{newMember.Id}",
                        BranchId = newMember.BranchId,
                        LoginPhone = newMember.Phone,
                        FullName = newMember.FullName,
                        Email = newMember.Email,
                        Role = UserRole.Member,
                        LinkedMemberId = newMember.Id,
                        PasswordHash = AccountService.HashPassword(tempPwd),
                        MustChangePasswordOnFirstLogin = true,
                        CreatedBy = _user.CurrentActorName,
                        CreatedAtUtc = _user.SimulatedNow.ToUniversalTime()
                    });
                    RecordAudit("CREATE_MEMBER", "Member", newMember.Id, "Nhân viên tạo tài khoản & hồ sơ học viên", "Trống", $"{newMember.FullName} ({newMember.Phone})");
                    _store.MarkChanged("members", "users", "auditLogs");
                    return ServiceResult<string>.Ok(newMember.Id, $"Đã tạo tài khoản & hồ sơ học viên '{newMember.FullName}' (Mật khẩu tạm gửi qua Zalo/SMS: {tempPwd}).");
                }
                else
                {
                    var existing = _store.Members.FirstOrDefault(m => m.Id == req.ExistingMemberId);
                    if (existing is null) return ServiceResult<string>.Fail("Không tìm thấy hội viên.");

                    var duplicateAccount = _store.UserAccounts.FirstOrDefault(a =>
                        a.LinkedMemberId != existing.Id &&
                        a.LoginPhone.Replace(" ", "").Equals(cleanPhone.Replace(" ", ""), StringComparison.OrdinalIgnoreCase));
                    if (duplicateAccount is not null)
                        return ServiceResult<string>.Fail($"Số điện thoại '{cleanPhone}' đã được sử dụng cho tài khoản đăng nhập của '{duplicateAccount.FullName}'.");

                    var before = $"{existing.FullName} | {existing.Phone} | {existing.Status}";
                    existing.FullName = Sanitize(req.FullName);
                    existing.Phone = cleanPhone;
                    existing.Email = Sanitize(req.Email);
                    existing.BirthDate = req.BirthDate;
                    existing.Gender = Sanitize(req.Gender);
                    existing.EmergencyContact = Sanitize(req.EmergencyContact);
                    existing.Status = req.Status;
                    existing.Source = Sanitize(req.Source);
                    existing.Tags = tags;
                    existing.MarketingConsent = req.MarketingConsent;

                    var linkedAccount = _store.UserAccounts.FirstOrDefault(a => a.LinkedMemberId == existing.Id);
                    if (linkedAccount is not null)
                    {
                        linkedAccount.FullName = existing.FullName;
                        linkedAccount.LoginPhone = existing.Phone;
                        if (!string.IsNullOrWhiteSpace(existing.Email))
                        {
                            linkedAccount.Email = existing.Email;
                        }
                    }

                    RecordAudit("UPDATE_MEMBER", "Member", existing.Id, "Admin cập nhật thông tin hội viên", before, $"{existing.FullName} | {existing.Phone} | {existing.Status}");
                    _store.MarkChanged("members", "users", "auditLogs");
                    return ServiceResult<string>.Ok(existing.Id, $"Đã cập nhật thông tin học viên '{existing.FullName}'.");
                }
            }
        }
        catch (SecurityAccessDeniedException ex)
        {
            return ServiceResult<string>.Fail(ex.Message);
        }
    }

    public ServiceResult<bool> UpdateHealthAndWaiver(UpdateHealthAndWaiverRequest req)
    {
        try
        {
            PermissionMatrix.EnforceWrite(_user.CurrentRole, AppFeature.HealthNotes, "Cập nhật hồ sơ sức khỏe & cam kết");

            if (_user.CurrentRole == UserRole.Member && req.MemberId != _user.CurrentMemberId)
                return ServiceResult<bool>.Fail("Bảo mật: Hội viên chỉ được cập nhật hồ sơ sức khỏe của chính mình.");

            lock (_store.SyncLock)
            {
                var member = _store.Members.FirstOrDefault(m => m.Id == req.MemberId);
                if (member is null) return ServiceResult<bool>.Fail("Không tìm thấy hội viên.");

                var before = $"Warn={member.HasHealthWarning}, Waiver={member.WaiverSigned}";
                member.HasHealthWarning = req.HasHealthWarning;
                member.SensitiveHealthInfoEncrypted = Sanitize(req.SensitiveHealthDetail);
                member.TrainingGoals = Sanitize(req.TrainingGoals);
                member.InstructorNotes = Sanitize(req.InstructorNotes);

                if (req.SignWaiverNow && !member.WaiverSigned)
                {
                    member.WaiverSigned = true;
                    member.WaiverSignedAt = _user.SimulatedNow;
                    member.WaiverVersion = "v2.1-2026";
                }

                RecordAudit(
                    "UPDATE_HEALTH_PROFILE",
                    "MemberHealth",
                    member.Id,
                    string.IsNullOrWhiteSpace(req.Reason) ? "Cập nhật thông tin sức khỏe & cam kết điện tử" : req.Reason,
                    before,
                    $"Warn={member.HasHealthWarning}, Waiver={member.WaiverSigned}");

                _store.MarkChanged("members", "auditLogs");
                return ServiceResult<bool>.Ok(true, $"Đã lưu hồ sơ sức khỏe và trạng thái ký cam kết của {member.FullName}.");
            }
        }
        catch (SecurityAccessDeniedException ex)
        {
            return ServiceResult<bool>.Fail(ex.Message);
        }
    }

    public ServiceResult<bool> AddMemberNote(string memberId, string content, bool isForInstructor)
    {
        try
        {
            var feature = isForInstructor ? AppFeature.HealthNotes : AppFeature.MemberProfile;
            PermissionMatrix.EnforceWrite(_user.CurrentRole, feature, "Thêm ghi chú hội viên");

            if (string.IsNullOrWhiteSpace(content))
                return ServiceResult<bool>.Fail("Nội dung ghi chú không được để trống.");

            lock (_store.SyncLock)
            {
                var member = _store.Members.FirstOrDefault(m => m.Id == memberId);
                if (member is null) return ServiceResult<bool>.Fail("Không tìm thấy hội viên.");

                var clean = Sanitize(content);
                member.NoteTimeline.Insert(0, new MemberNoteItem
                {
                    Content = clean,
                    IsForInstructor = isForInstructor,
                    CreatedBy = _user.CurrentActorName,
                    CreatedAtUtc = _user.SimulatedNow.ToUniversalTime()
                });

                if (isForInstructor)
                    member.InstructorNotes = clean;
                else
                    member.InternalNotes = clean;

                _store.MarkChanged("members");
                return ServiceResult<bool>.Ok(true, $"Đã thêm ghi chú {(isForInstructor ? "dành cho HLV" : "nội bộ CSKH")} vào hồ sơ {member.FullName}.");
            }
        }
        catch (SecurityAccessDeniedException ex)
        {
            return ServiceResult<bool>.Fail(ex.Message);
        }
    }

    public ServiceResult<bool> MergeDuplicateMembers(string primaryMemberId, string duplicateMemberId, string reason)
    {
        try
        {
            PermissionMatrix.EnforceWrite(_user.CurrentRole, AppFeature.MemberProfile, "Gộp hồ sơ học viên trùng");
            if (_user.CurrentRole != UserRole.Manager)
                return ServiceResult<bool>.Fail("Chỉ Quản lý mới có quyền gộp hồ sơ học viên trùng.");

            if (primaryMemberId == duplicateMemberId)
                return ServiceResult<bool>.Fail("Hai hồ sơ cần gộp phải khác nhau.");

            if (string.IsNullOrWhiteSpace(reason))
                return ServiceResult<bool>.Fail("Bắt buộc nhập lý do khi gộp hồ sơ.");

            lock (_store.SyncLock)
            {
                var primary = _store.Members.FirstOrDefault(m => m.Id == primaryMemberId);
                var dup = _store.Members.FirstOrDefault(m => m.Id == duplicateMemberId);
                if (primary is null || dup is null)
                    return ServiceResult<bool>.Fail("Không tìm thấy hồ sơ cần gộp.");

                // Chuyển toàn bộ gói tập, sổ buổi tập và lịch sử đặt chỗ từ dup sang primary
                foreach (var pkg in _store.MemberPackages.Where(p => p.MemberId == dup.Id).ToList())
                {
                    var movedPkg = new MemberPackage
                    {
                        Id = pkg.Id,
                        MemberId = primary.Id,
                        PackageDefinitionId = pkg.PackageDefinitionId,
                        PackageName = pkg.PackageName + $" (Gộp từ {dup.FullName})",
                        PackageType = pkg.PackageType,
                        Format = pkg.Format,
                        TotalSessions = pkg.TotalSessions,
                        RemainingSessions = pkg.RemainingSessions,
                        PurchasedDate = pkg.PurchasedDate,
                        ActivatedDate = pkg.ActivatedDate,
                        ExpiryDate = pkg.ExpiryDate,
                        AllowedClassTypes = pkg.AllowedClassTypes
                    };
                    _store.MemberPackages.Remove(pkg);
                    _store.MarkDeleted("memberPackages", pkg.Id);
                    _store.MemberPackages.Add(movedPkg);
                }

                dup.Status = MemberStatus.Inactive;
                dup.Tags.Add("Đã gộp sang " + primary.Id);

                RecordAudit(
                    "MERGE_DUPLICATE_MEMBER",
                    "Member",
                    primary.Id,
                    reason,
                    $"Hồ sơ chính: {primary.FullName} + Hồ sơ trùng: {dup.FullName} ({dup.Id})",
                    $"Đã gộp gói tập về {primary.FullName}, vô hiệu hóa {dup.Id}");

                _store.MarkChanged("members", "memberPackages", "auditLogs");
                return ServiceResult<bool>.Ok(true, $"Đã gộp toàn bộ gói tập của '{dup.FullName}' sang hồ sơ chính '{primary.FullName}' và lưu nhật ký kiểm soát.");
            }
        }
        catch (SecurityAccessDeniedException ex)
        {
            return ServiceResult<bool>.Fail(ex.Message);
        }
    }

    public IReadOnlyList<Lead> GetLeads(string branchId, LeadStage? stageFilter = null, string? sourceFilter = null)
    {
        PermissionMatrix.EnforceRead(_user.CurrentRole, AppFeature.MemberProfile, "Pipeline khách tiềm năng (Lead)");
        var q = _store.Leads.Where(l => l.BranchId == branchId);
        if (stageFilter.HasValue) q = q.Where(l => l.Stage == stageFilter.Value);
        if (!string.IsNullOrWhiteSpace(sourceFilter)) q = q.Where(l => l.Source.Equals(sourceFilter, StringComparison.OrdinalIgnoreCase));
        return q.OrderByDescending(l => l.CreatedAtUtc).ToList();
    }

    public ServiceResult<string> CreateLead(CreateLeadRequest req)
    {
        try
        {
            PermissionMatrix.EnforceWrite(_user.CurrentRole, AppFeature.MemberProfile, "Tạo Lead mới (CR-03)");
            if (string.IsNullOrWhiteSpace(req.FullName) || string.IsNullOrWhiteSpace(req.Phone))
                return ServiceResult<string>.Fail("Họ tên và SĐT khách tiềm năng là bắt buộc.");

            lock (_store.SyncLock)
            {
                var lead = new Lead
                {
                    Id = $"lead-{Guid.NewGuid().ToString("N")[..5]}",
                    BranchId = req.BranchId,
                    FullName = Sanitize(req.FullName),
                    Phone = Sanitize(req.Phone),
                    Email = Sanitize(req.Email),
                    Source = Sanitize(req.Source),
                    UtmCampaign = Sanitize(req.UtmCampaign),
                    Stage = req.TrialScheduledDate.HasValue ? LeadStage.TrialScheduled : LeadStage.NewLead,
                    GoalOrInterest = Sanitize(req.GoalOrInterest),
                    TrialScheduledDate = req.TrialScheduledDate,
                    Notes = Sanitize(req.Notes),
                    AssignedStaff = _user.CurrentActorName,
                    CreatedAtUtc = _user.SimulatedNow.ToUniversalTime()
                };
                _store.Leads.Insert(0, lead);
                _store.MarkChanged("leads");
                return ServiceResult<string>.Ok(lead.Id, $"Đã thêm Lead '{lead.FullName}' (Nguồn: {lead.Source}) vào Pipeline.");
            }
        }
        catch (SecurityAccessDeniedException ex)
        {
            return ServiceResult<string>.Fail(ex.Message);
        }
    }

    public ServiceResult<bool> MoveLeadStage(string leadId, LeadStage newStage, string? notes = null)
    {
        try
        {
            PermissionMatrix.EnforceWrite(_user.CurrentRole, AppFeature.MemberProfile, "Chuyển bước Pipeline Lead");
            lock (_store.SyncLock)
            {
                var lead = _store.Leads.FirstOrDefault(l => l.Id == leadId);
                if (lead is null) return ServiceResult<bool>.Fail("Không tìm thấy Lead.");

                lead.Stage = newStage;
                if (!string.IsNullOrWhiteSpace(notes))
                    lead.Notes = Sanitize(notes);

                _store.MarkChanged("leads");
                return ServiceResult<bool>.Ok(true, $"Đã chuyển '{lead.FullName}' sang giai đoạn: {newStage}.");
            }
        }
        catch (SecurityAccessDeniedException ex)
        {
            return ServiceResult<bool>.Fail(ex.Message);
        }
    }

    public ServiceResult<string> ConvertLeadToMember(string leadId, string? initialPackageDefId = null)
    {
        try
        {
            PermissionMatrix.EnforceWrite(_user.CurrentRole, AppFeature.MemberProfile, "Chuyển đổi Lead thành Hội viên");
            lock (_store.SyncLock)
            {
                var lead = _store.Leads.FirstOrDefault(l => l.Id == leadId);
                if (lead is null) return ServiceResult<string>.Fail("Không tìm thấy Lead.");

                var existingMember = _store.Members.FirstOrDefault(m => m.Phone.Replace(" ", "") == lead.Phone.Replace(" ", ""));
                if (existingMember is not null)
                {
                    lead.Stage = LeadStage.ConvertedToMember;
                    lead.ConvertedMemberId = existingMember.Id;
                    _store.MarkChanged("leads");
                    return ServiceResult<string>.Ok(existingMember.Id, $"SĐT đã tồn tại: Đã liên kết Lead với hội viên '{existingMember.FullName}'.");
                }

                var newMember = new Member
                {
                    Id = $"mem-{Guid.NewGuid().ToString("N")[..6]}",
                    BranchId = lead.BranchId,
                    FullName = lead.FullName,
                    Phone = lead.Phone,
                    Email = lead.Email,
                    Source = lead.Source,
                    Status = MemberStatus.Active,
                    TrainingGoals = lead.GoalOrInterest,
                    Tags = new() { "Mới chuyển đổi", lead.Source }
                };
                _store.Members.Insert(0, newMember);
                var tempPwd = AccountService.GenerateOneTimeTempPassword();
                _store.UserAccounts.Insert(0, new UserAccount
                {
                    Id = $"acc-{newMember.Id}",
                    BranchId = newMember.BranchId,
                    LoginPhone = newMember.Phone,
                    FullName = newMember.FullName,
                    Email = newMember.Email,
                    Role = UserRole.Member,
                    LinkedMemberId = newMember.Id,
                    PasswordHash = AccountService.HashPassword(tempPwd),
                    MustChangePasswordOnFirstLogin = true,
                    CreatedBy = _user.CurrentActorName,
                    CreatedAtUtc = _user.SimulatedNow.ToUniversalTime()
                });

                lead.Stage = LeadStage.ConvertedToMember;
                lead.ConvertedMemberId = newMember.Id;

                if (!string.IsNullOrWhiteSpace(initialPackageDefId))
                {
                    AssignPackageToMember(new AssignPackageRequest
                    {
                        MemberId = newMember.Id,
                        PackageDefinitionId = initialPackageDefId,
                        Reason = $"Chuyển đổi từ Lead ({lead.Source})"
                    });
                }

                RecordAudit("CONVERT_LEAD", "Lead", lead.Id, $"Chuyển đổi Lead & tạo tài khoản học viên ({lead.Source})", "Lead", $"MemberId={newMember.Id}");
                _store.MarkChanged("members", "memberPackages", "sessionLedger", "users", "leads", "auditLogs");
                return ServiceResult<string>.Ok(newMember.Id, $"🎉 Đã chuyển đổi '{lead.FullName}' thành Học viên chính thức ({newMember.Id}) và cấp tài khoản đăng nhập (Mật khẩu tạm một lần: {tempPwd})!");
            }
        }
        catch (SecurityAccessDeniedException ex)
        {
            return ServiceResult<string>.Fail(ex.Message);
        }
    }

    public IReadOnlyList<PackageDefinition> GetPackageCatalog()
    {
        PermissionMatrix.EnforceRead(_user.CurrentRole, AppFeature.PackageConfiguration, "Danh mục gói tập");
        return _store.PackageDefinitions.OrderBy(p => p.PriceVnd).ToList();
    }

    public ServiceResult<string> SavePackageDefinition(PackageDefinition def, string reason)
    {
        try
        {
            if (!_user.IsAuthenticated || _user.CurrentRole != UserRole.Manager)
                return ServiceResult<string>.Fail("Bảo mật: Chỉ Quản lý đã đăng nhập mới có quyền thêm hoặc sửa danh mục gói tập.");
            PermissionMatrix.EnforceWrite(_user.CurrentRole, AppFeature.PackageConfiguration, "Cấu hình danh mục gói tập");
            if (string.IsNullOrWhiteSpace(def.Name) || def.TotalSessions <= 0 || def.ValidityDays <= 0)
                return ServiceResult<string>.Fail("Tên gói, số buổi tập (>0) và thời hạn ngày (>0) là bắt buộc.");

            if (string.IsNullOrWhiteSpace(reason))
                return ServiceResult<string>.Fail("Bắt buộc nhập lý do khi tạo hoặc đổi giá gói tập.");

            var effectiveValidityDays = def.ValidityDays;

            lock (_store.SyncLock)
            {
                var existing = _store.PackageDefinitions.FirstOrDefault(p => p.Id == def.Id);
                if (existing is null)
                {
                    var newPkg = new PackageDefinition
                    {
                        Id = $"pkg-{Guid.NewGuid().ToString("N")[..5]}",
                        Name = Sanitize(def.Name),
                        Type = def.Type,
                        Format = def.Format,
                        TotalSessions = def.TotalSessions,
                        ValidityDays = effectiveValidityDays,
                        PriceVnd = def.PriceVnd,
                        AllowedClassTypes = def.AllowedClassTypes.Count > 0
                            ? def.AllowedClassTypes
                            : new() { ClassType.ReformerGroup, ClassType.Mat },
                        MaxBookingsPerDay = def.MaxBookingsPerDay,
                        MaxFreezeCount = def.MaxFreezeCount,
                        MaxFreezeDays = def.MaxFreezeDays,
                        SellOnline = def.SellOnline
                    };
                    _store.PackageDefinitions.Add(newPkg);
                    RecordAudit("CREATE_PACKAGE_DEF", "PackageDefinition", newPkg.Id, reason, "Trống", $"{newPkg.Name} (Hình thức {ClassScheduleRules.FormatShort(newPkg.Format)} | {newPkg.PriceVnd:N0} đ / {newPkg.TotalSessions} buổi)");
                    _store.MarkChanged("packageDefinitions", "auditLogs");
                    return ServiceResult<string>.Ok(newPkg.Id, $"Đã thêm gói '{newPkg.Name}' ({ClassScheduleRules.FormatShort(newPkg.Format)}, hạn {newPkg.ValidityDays} ngày) vào danh mục.");
                }
                else
                {
                    var before = $"{existing.Name} ({ClassScheduleRules.FormatShort(existing.Format)}) | {existing.PriceVnd:N0}đ | {existing.TotalSessions} buổi";
                    existing.Name = Sanitize(def.Name);
                    existing.Type = def.Type;
                    existing.Format = def.Format;
                    existing.TotalSessions = def.TotalSessions;
                    existing.ValidityDays = effectiveValidityDays;
                    existing.PriceVnd = def.PriceVnd;
                    existing.MaxBookingsPerDay = def.MaxBookingsPerDay;
                    existing.MaxFreezeCount = def.MaxFreezeCount;
                    existing.MaxFreezeDays = def.MaxFreezeDays;
                    existing.SellOnline = def.SellOnline;

                    RecordAudit("UPDATE_PACKAGE_DEF", "PackageDefinition", existing.Id, reason, before, $"{existing.Name} ({ClassScheduleRules.FormatShort(existing.Format)}) | {existing.PriceVnd:N0}đ | {existing.TotalSessions} buổi");
                    _store.MarkChanged("packageDefinitions", "auditLogs");
                    return ServiceResult<string>.Ok(existing.Id, $"Đã cập nhật cấu hình gói '{existing.Name}'.");
                }
            }
        }
        catch (SecurityAccessDeniedException ex)
        {
            return ServiceResult<string>.Fail(ex.Message);
        }
    }

    public ServiceResult<bool> DeletePackageDefinition(string packageId, string reason)
    {
        try
        {
            if (!_user.IsAuthenticated || _user.CurrentRole != UserRole.Manager)
                return ServiceResult<bool>.Fail("Bảo mật: Chỉ Quản lý đã đăng nhập mới có quyền xóa gói tập khỏi danh mục.");
            PermissionMatrix.EnforceWrite(_user.CurrentRole, AppFeature.PackageConfiguration, "Xóa gói tập trong danh mục");

            lock (_store.SyncLock)
            {
                var pkg = _store.PackageDefinitions.FirstOrDefault(p => p.Id == packageId);
                if (pkg is null)
                    return ServiceResult<bool>.Fail("Không tìm thấy gói tập cần xóa.");

                _store.PackageDefinitions.Remove(pkg);
                _store.MarkDeleted("packageDefinitions", pkg.Id);
                RecordAudit("DELETE_PACKAGE_DEF", "PackageDefinition", pkg.Id,
                    string.IsNullOrWhiteSpace(reason) ? "Xóa gói khỏi danh mục" : reason,
                    $"{pkg.Name} ({pkg.PriceVnd:N0} đ / {pkg.TotalSessions} buổi)", "Đã xóa");
                _store.MarkChanged("auditLogs");
                return ServiceResult<bool>.Ok(true, $"Đã xóa gói '{pkg.Name}' khỏi danh mục.");
            }
        }
        catch (SecurityAccessDeniedException ex)
        {
            return ServiceResult<bool>.Fail(ex.Message);
        }
    }

    public IReadOnlyList<(MemberPackage Package, Member Member)> GetAllMemberPackages(string branchId, string? filterState = null)
    {
        PermissionMatrix.EnforceRead(_user.CurrentRole, AppFeature.PackageConfiguration, "Danh sách gói tập của hội viên");
        var today = DateOnly.FromDateTime(_user.SimulatedNow.DateTime);
        _store.ExpireOverduePackages(today);

        var query = _store.MemberPackages
            .Select(p => (Package: p, Member: _store.Members.FirstOrDefault(m => m.Id == p.MemberId)))
            .Where(x => x.Member is not null && x.Member.BranchId == branchId)
            .Select(x => (Package: x.Package, Member: x.Member!));

        if (_user.CurrentRole == UserRole.Member)
            query = query.Where(x => x.Member.Id == _user.CurrentMemberId);

        query = filterState switch
        {
            "Frozen" => query.Where(x => x.Package.IsFrozen),
            "Expiring7Days" => query.Where(x => !x.Package.IsFrozen && x.Package.ExpiryDate >= today && x.Package.ExpiryDate <= today.AddDays(7)),
            "LowCredits" or "LowSessions" => query.Where(x => !x.Package.IsFrozen && x.Package.RemainingSessions <= 2),
            "Expired" => query.Where(x => !x.Package.IsFrozen && (x.Package.ExpiryDate < today || x.Package.RemainingSessions == 0)),
            _ => query
        };

        return query.OrderBy(x => x.Package.ExpiryDate).ToList();
    }

    public ServiceResult<string> AssignPackageToMember(AssignPackageRequest req)
    {
        try
        {
            PermissionMatrix.EnforceWrite(_user.CurrentRole, AppFeature.SalesAndPayment, "Đăng ký / Gán gói tập cho hội viên");

            var todayNow = DateOnly.FromDateTime(_user.SimulatedNow.DateTime);
            _store.ExpireOverduePackages(todayNow);

            lock (_store.SyncLock)
            {
                var member = _store.Members.FirstOrDefault(m => m.Id == req.MemberId);
                if (member is null) return ServiceResult<string>.Fail("Không tìm thấy hội viên.");

                var def = _store.PackageDefinitions.FirstOrDefault(d => d.Id == req.PackageDefinitionId);
                if (def is null) return ServiceResult<string>.Fail("Không tìm thấy danh mục gói tập.");

                if (def.Type == PackageType.Trial)
                {
                    if (member.HadTrialSession)
                        return ServiceResult<string>.Fail($"Hội viên '{member.FullName}' (SĐT {member.Phone}) đã sử dụng quyền Tập thử 1 lần duy nhất trước đó.");
                    member.HadTrialSession = true;
                }

                var today = todayNow;
                DateOnly startDate = req.ActivationMode switch
                {
                    PackageActivationMode.OnSpecificDate when req.SpecificStartDate.HasValue => req.SpecificStartDate.Value,
                    _ => today
                };

                if (req.ChainAfterCurrentPackage)
                {
                    var latestActivePkg = _store.MemberPackages
                        .Where(p => p.MemberId == member.Id && !p.IsFrozen && p.RemainingSessions > 0 && p.ExpiryDate >= today)
                        .OrderByDescending(p => p.ExpiryDate)
                        .FirstOrDefault();

                    if (latestActivePkg is not null && latestActivePkg.ExpiryDate > startDate)
                    {
                        startDate = latestActivePkg.ExpiryDate.AddDays(1);
                    }
                }

                var validityDays = def.ValidityDays;
                var expiry = startDate.AddDays(validityDays);
                var mp = new MemberPackage
                {
                    Id = $"mp-{Guid.NewGuid().ToString("N")[..6]}",
                    MemberId = member.Id,
                    PackageDefinitionId = def.Id,
                    PackageName = def.Name,
                    PackageType = def.Type,
                    Format = def.Format,
                    TotalSessions = def.TotalSessions,
                    RemainingSessions = def.TotalSessions,
                    PurchasedDate = today,
                    ActivatedDate = req.ActivationMode == PackageActivationMode.OnFirstBooking ? null : startDate,
                    ExpiryDate = expiry,
                    ActivationMode = req.ActivationMode,
                    MaxFreezeCount = def.MaxFreezeCount,
                    AllowedClassTypes = new List<ClassType>(def.AllowedClassTypes)
                };
                _store.MemberPackages.Add(mp);

                // Ghi vào sổ buổi tập bất biến (Session Ledger)
                _store.SessionLedger.Add(new SessionLedgerEntry
                {
                    MemberId = member.Id,
                    MemberPackageId = mp.Id,
                    TransactionType = SessionTransactionType.Purchase,
                    DeltaSessions = def.TotalSessions,
                    ReferenceId = mp.Id,
                    Reason = $"Đăng ký '{def.Name}' ({Sanitize(req.Reason)}) – Hạn: {expiry:dd/MM/yyyy}",
                    PerformedBy = _user.CurrentActorName,
                    CreatedAtUtc = _user.SimulatedNow.ToUniversalTime()
                });

                if (member.Status is MemberStatus.Inactive or MemberStatus.Expired or MemberStatus.Lead)
                    member.Status = MemberStatus.Active;

                RecordAudit(
                    "ASSIGN_PACKAGE",
                    "MemberPackage",
                    mp.Id,
                    req.Reason,
                    "0 buổi",
                    $"+{def.TotalSessions} buổi ({def.Name}, Hạn {expiry:dd/MM/yyyy}) cho {member.FullName}");

                _store.MarkChanged("memberPackages", "sessionLedger", "members", "auditLogs");
                return ServiceResult<string>.Ok(
                    mp.Id,
                    $"Đã đăng ký gói '{def.Name}' (+{def.TotalSessions} buổi tập, hạn đến {expiry:dd/MM/yyyy}) cho {member.FullName}.");
            }
        }
        catch (SecurityAccessDeniedException ex)
        {
            return ServiceResult<string>.Fail(ex.Message);
        }
    }

    public ServiceResult<bool> FreezeMemberPackage(FreezePackageRequest req)
    {
        try
        {
            PermissionMatrix.EnforceWrite(_user.CurrentRole, AppFeature.PackageConfiguration, "Bảo lưu gói tập");

            if (req.FreezeDays < 1 || req.FreezeDays > 60)
                return ServiceResult<bool>.Fail("Số ngày bảo lưu phải từ 1 đến 60 ngày.");
            if (string.IsNullOrWhiteSpace(req.Reason))
                return ServiceResult<bool>.Fail("Vui lòng nhập lý do bảo lưu gói tập.");

            var todayNow = DateOnly.FromDateTime(_user.SimulatedNow.DateTime);
            _store.ExpireOverduePackages(todayNow);

            lock (_store.SyncLock)
            {
                var pkg = _store.MemberPackages.FirstOrDefault(p => p.Id == req.MemberPackageId);
                if (pkg is null) return ServiceResult<bool>.Fail("Không tìm thấy gói tập.");

                if (pkg.IsFrozen)
                    return ServiceResult<bool>.Fail("Gói tập này đang ở trạng thái bảo lưu.");

                if (pkg.RemainingSessions <= 0 || pkg.ExpiryDate < todayNow)
                    return ServiceResult<bool>.Fail("Gói tập đã hết hạn hoặc đã sử dụng hết buổi nên không thể bảo lưu.");

                if (pkg.FreezeUsedCount >= pkg.MaxFreezeCount)
                    return ServiceResult<bool>.Fail($"Gói tập đã hết số lần bảo lưu tối đa ({pkg.MaxFreezeCount} lần).");

                var member = _store.Members.FirstOrDefault(m => m.Id == pkg.MemberId);
                if (member is null) return ServiceResult<bool>.Fail("Không tìm thấy hồ sơ hội viên của gói tập này.");
                if (_user.CurrentRole != UserRole.Manager && !string.Equals(member.BranchId, _user.CurrentBranchId, StringComparison.OrdinalIgnoreCase))
                    return ServiceResult<bool>.Fail("Bảo mật: Không được bảo lưu gói tập của học viên thuộc chi nhánh khác.");
                var today = todayNow;
                var oldExpiry = pkg.ExpiryDate;

                pkg.IsFrozen = true;
                pkg.FreezeUsedCount++;
                pkg.TotalFrozenDays += req.FreezeDays;
                pkg.FrozenUntilDate = today.AddDays(req.FreezeDays);
                pkg.ExpiryDate = pkg.ExpiryDate.AddDays(req.FreezeDays); // Tự động kéo dài hạn gói tương ứng
                pkg.FreezeReason = Sanitize(req.Reason);

                // MP-05: Booking tương lai sử dụng gói này trong thời gian bảo lưu tự động bị hủy và hoàn credit
                var futureBookings = _store.Bookings
                    .Where(b => b.MemberPackageId == pkg.Id && b.Status == BookingStatus.Confirmed)
                    .ToList();

                var cancelledCount = 0;
                foreach (var bk in futureBookings)
                {
                    var ses = _store.Sessions.FirstOrDefault(s => s.Id == bk.SessionId);
                    if (ses is null) continue;
                    var sesDate = DateOnly.FromDateTime(ses.StartTime.ToOffset(TimeSpan.FromHours(7)).DateTime);
                    if (sesDate >= today && sesDate <= pkg.FrozenUntilDate.Value)
                    {
                        bk.Status = BookingStatus.CancelledFree;
                        bk.CancelledAtUtc = _user.SimulatedNow.ToUniversalTime();
                        bk.CancelReason = $"Tự động hủy do bảo lưu gói tập ({pkg.FreezeReason})";
                        pkg.RemainingSessions += bk.SessionsHeld;
                        cancelledCount++;

                        _store.SessionLedger.Add(new SessionLedgerEntry
                        {
                            MemberId = member.Id,
                            MemberPackageId = pkg.Id,
                            TransactionType = SessionTransactionType.RefundOnCancel,
                            DeltaSessions = bk.SessionsHeld,
                            ReferenceId = bk.Id,
                            Reason = $"Hoàn {bk.SessionsHeld} buổi do tự động hủy lớp khi bảo lưu gói",
                            PerformedBy = _user.CurrentActorName
                        });
                    }
                }

                RecordAudit(
                    "FREEZE_PACKAGE",
                    "MemberPackage",
                    pkg.Id,
                    pkg.FreezeReason,
                    $"Active (Hạn cũ: {oldExpiry:dd/MM/yyyy})",
                    $"Frozen {req.FreezeDays} ngày (Hạn mới: {pkg.ExpiryDate:dd/MM/yyyy}, Hủy {cancelledCount} booking)");

                _store.MarkChanged("memberPackages", "bookings", "sessionLedger", "notificationLogs", "auditLogs");
                return ServiceResult<bool>.Ok(
                    true,
                    $"Đã bảo lưu gói '{pkg.PackageName}' của {member.FullName} trong {req.FreezeDays} ngày. Hạn mới tự kéo dài tới {pkg.ExpiryDate:dd/MM/yyyy} (tự động hoàn {cancelledCount} buổi đặt trong thời gian bảo lưu).");
            }
        }
        catch (SecurityAccessDeniedException ex)
        {
            return ServiceResult<bool>.Fail(ex.Message);
        }
    }

    public ServiceResult<bool> UnfreezeMemberPackage(string memberPackageId, string reason)
    {
        try
        {
            PermissionMatrix.EnforceWrite(_user.CurrentRole, AppFeature.PackageConfiguration, "Mở lại gói bảo lưu");
            lock (_store.SyncLock)
            {
                var pkg = _store.MemberPackages.FirstOrDefault(p => p.Id == memberPackageId);
                if (pkg is null) return ServiceResult<bool>.Fail("Không tìm thấy gói tập.");

                pkg.IsFrozen = false;
                pkg.FrozenUntilDate = null;
                RecordAudit("UNFREEZE_PACKAGE", "MemberPackage", pkg.Id, reason, "Frozen", "Active");
                _store.MarkChanged("memberPackages", "auditLogs");
                return ServiceResult<bool>.Ok(true, $"Đã kích hoạt lại gói '{pkg.PackageName}' để hội viên tiếp tục đặt lịch.");
            }
        }
        catch (SecurityAccessDeniedException ex)
        {
            return ServiceResult<bool>.Fail(ex.Message);
        }
    }

    public ServiceResult<bool> RefundOrRestoreMemberPackage(RefundPackageSessionsRequest req)
    {
        try
        {
            // Cả Quản lý và Nhân viên đều có quyền hoàn buổi / hoàn gói cho học viên kèm lý do
            if (!_user.IsAuthenticated || _user.CurrentRole is not (UserRole.Manager or UserRole.Staff))
                return ServiceResult<bool>.Fail("Bảo mật: Chỉ Quản lý hoặc Nhân viên mới có quyền hoàn buổi / hoàn gói cho học viên.");

            if (string.IsNullOrWhiteSpace(req.Reason))
                return ServiceResult<bool>.Fail("Bắt buộc nhập lý do khi hoàn buổi / hoàn gói tập.");

            if (!req.RestoreFullPackage && req.SessionsToRefund <= 0)
                return ServiceResult<bool>.Fail("Số buổi hoàn phải lớn hơn 0.");

            if (req.ExtraValidityDays < 0 || req.ExtraValidityDays > 365)
                return ServiceResult<bool>.Fail("Số ngày gia hạn thêm phải từ 0 đến 365 ngày.");

            lock (_store.SyncLock)
            {
                var pkg = _store.MemberPackages.FirstOrDefault(p => p.Id == req.MemberPackageId);
                if (pkg is null) return ServiceResult<bool>.Fail("Không tìm thấy gói tập của học viên.");

                var member = _store.Members.FirstOrDefault(m => m.Id == pkg.MemberId);
                if (_user.CurrentRole != UserRole.Manager && member is not null && !string.Equals(member.BranchId, _user.CurrentBranchId, StringComparison.OrdinalIgnoreCase))
                    return ServiceResult<bool>.Fail("Bảo mật: Không được thao tác gói tập của chi nhánh khác.");

                var beforeRemaining = pkg.RemainingSessions;
                var beforeExpiry = pkg.ExpiryDate;
                int addedSessions;
                string actionLabel;

                if (req.RestoreFullPackage)
                {
                    addedSessions = Math.Max(0, pkg.TotalSessions - pkg.RemainingSessions);
                    if (addedSessions == 0)
                        addedSessions = pkg.TotalSessions; // Nếu còn nguyên thì cộng thêm 1 chu kỳ trọn gói
                    pkg.RemainingSessions += addedSessions;
                    var def = _store.PackageDefinitions.FirstOrDefault(d => d.Id == pkg.PackageDefinitionId);
                    var restoreDays = req.ExtraValidityDays > 0 ? req.ExtraValidityDays : (def?.ValidityDays ?? 30);
                    var today = DateOnly.FromDateTime(_user.SimulatedNow.DateTime);
                    var baseDate = pkg.ExpiryDate >= today ? pkg.ExpiryDate : today;
                    pkg.ExpiryDate = baseDate.AddDays(restoreDays);
                    actionLabel = $"Hoàn cả gói (+{addedSessions} buổi, hạn mới {pkg.ExpiryDate:dd/MM/yyyy})";
                }
                else
                {
                    addedSessions = req.SessionsToRefund;
                    pkg.RemainingSessions += addedSessions;
                    if (req.ExtraValidityDays > 0)
                    {
                        var today = DateOnly.FromDateTime(_user.SimulatedNow.DateTime);
                        var baseDate = pkg.ExpiryDate >= today ? pkg.ExpiryDate : today;
                        pkg.ExpiryDate = baseDate.AddDays(req.ExtraValidityDays);
                    }
                    actionLabel = $"Hoàn {addedSessions} buổi" + (req.ExtraValidityDays > 0 ? $" (gia hạn tới {pkg.ExpiryDate:dd/MM/yyyy})" : "");
                }

                var cleanReason = Sanitize(req.Reason);
                _store.SessionLedger.Insert(0, new SessionLedgerEntry
                {
                    MemberId = pkg.MemberId,
                    MemberPackageId = pkg.Id,
                    TransactionType = SessionTransactionType.ManualAdjustment,
                    DeltaSessions = addedSessions,
                    ReferenceId = $"RFDPKG-{Guid.NewGuid().ToString("N")[..5].ToUpper()}",
                    Reason = $"{actionLabel} — Lý do: {cleanReason}",
                    PerformedBy = _user.CurrentActorName,
                    CreatedAtUtc = _user.SimulatedNow.ToUniversalTime()
                });

                RecordAudit(
                    req.RestoreFullPackage ? "RESTORE_FULL_PACKAGE" : "REFUND_PACKAGE_SESSIONS",
                    "MemberPackage",
                    pkg.Id,
                    cleanReason,
                    $"Còn {beforeRemaining} buổi (Hạn {beforeExpiry:dd/MM/yyyy})",
                    $"Còn {pkg.RemainingSessions} buổi (Hạn {pkg.ExpiryDate:dd/MM/yyyy})");

                _store.MarkChanged("memberPackages", "sessionLedger", "auditLogs");
                return ServiceResult<bool>.Ok(
                    true,
                    $"Đã {actionLabel} cho gói '{pkg.PackageName}' của {member?.FullName ?? pkg.MemberId}. Số buổi hiện tại: {pkg.RemainingSessions} buổi.");
            }
        }
        catch (SecurityAccessDeniedException ex)
        {
            return ServiceResult<bool>.Fail(ex.Message);
        }
    }

    public ServiceResult<bool> AdjustSessionsManually(ManualSessionAdjustRequest req)
    {
        try
        {
            // Bảo mật mục 2.2: Chỉ Quản lý được điều chỉnh số buổi tập thủ công (có lý do), Nhân viên không có quyền
            PermissionMatrix.EnforceWrite(_user.CurrentRole, AppFeature.ManualSessionAdjustment, "Điều chỉnh số buổi tập thủ công");

            if (req.DeltaSessions == 0)
                return ServiceResult<bool>.Fail("Số buổi tập điều chỉnh phải khác 0.");
            if (string.IsNullOrWhiteSpace(req.Reason))
                return ServiceResult<bool>.Fail("Mục 3.3: Bắt buộc nhập lý do khi điều chỉnh số buổi tập thủ công.");

            lock (_store.SyncLock)
            {
                var pkg = _store.MemberPackages.FirstOrDefault(p => p.Id == req.MemberPackageId);
                if (pkg is null) return ServiceResult<bool>.Fail("Không tìm thấy gói tập.");

                if (pkg.RemainingSessions + req.DeltaSessions < 0)
                    return ServiceResult<bool>.Fail($"Không thể trừ {Math.Abs(req.DeltaSessions)} buổi vì số buổi còn lại hiện tại chỉ còn {pkg.RemainingSessions} buổi.");

                var before = pkg.RemainingSessions;
                var member = _store.Members.FirstOrDefault(m => m.Id == pkg.MemberId);
                if (member is null) return ServiceResult<bool>.Fail("Không tìm thấy hồ sơ hội viên của gói tập này.");
                if (_user.CurrentRole != UserRole.Manager && !string.Equals(member.BranchId, _user.CurrentBranchId, StringComparison.OrdinalIgnoreCase))
                    return ServiceResult<bool>.Fail("Bảo mật: Không được bảo lưu gói tập của học viên thuộc chi nhánh khác.");
                pkg.RemainingSessions += req.DeltaSessions;

                // Ghi dòng bất biến vào Sổ buổi tập (Số dư = Tổng các dòng trong Ledger)
                _store.SessionLedger.Add(new SessionLedgerEntry
                {
                    MemberId = pkg.MemberId,
                    MemberPackageId = pkg.Id,
                    TransactionType = SessionTransactionType.ManualAdjustment,
                    DeltaSessions = req.DeltaSessions,
                    ReferenceId = $"ADJ-{Guid.NewGuid().ToString("N")[..5].ToUpper()}",
                    Reason = $"Điều chỉnh thủ công: {Sanitize(req.Reason)}",
                    PerformedBy = _user.CurrentActorName,
                    CreatedAtUtc = _user.SimulatedNow.ToUniversalTime()
                });

                RecordAudit(
                    "MANUAL_SESSION_ADJUST",
                    "MemberPackage",
                    pkg.Id,
                    req.Reason,
                    $"{member.FullName}: {before} buổi",
                    $"{member.FullName}: {pkg.RemainingSessions} buổi ({(req.DeltaSessions > 0 ? "+" : "")}{req.DeltaSessions})");

                _store.MarkChanged("memberPackages", "sessionLedger", "auditLogs");
                return ServiceResult<bool>.Ok(
                    true,
                    $"Đã ghi sổ buổi tập điều chỉnh {(req.DeltaSessions > 0 ? $"+{req.DeltaSessions}" : req.DeltaSessions.ToString())} buổi cho gói '{pkg.PackageName}' của {member.FullName} (Số buổi còn lại: {pkg.RemainingSessions} buổi) và lưu Audit Log.");
            }
        }
        catch (SecurityAccessDeniedException ex)
        {
            return ServiceResult<bool>.Fail(ex.Message);
        }
    }

    public ServiceResult<bool> TransferPackage(string memberPackageId, string targetMemberId, string reason)
    {
        try
        {
            PermissionMatrix.EnforceWrite(_user.CurrentRole, AppFeature.PackageConfiguration, "Chuyển nhượng gói tập");
            if (string.IsNullOrWhiteSpace(reason))
                return ServiceResult<bool>.Fail("Vui lòng nhập lý do khi chuyển nhượng gói tập.");

            var todayNow = DateOnly.FromDateTime(_user.SimulatedNow.DateTime);
            _store.ExpireOverduePackages(todayNow);

            lock (_store.SyncLock)
            {
                var pkg = _store.MemberPackages.FirstOrDefault(p => p.Id == memberPackageId);
                if (pkg is null) return ServiceResult<bool>.Fail("Không tìm thấy gói tập.");

                if (pkg.MemberId == targetMemberId)
                    return ServiceResult<bool>.Fail("Học viên nhận chuyển nhượng phải khác học viên hiện tại.");

                var fromMember = _store.Members.FirstOrDefault(m => m.Id == pkg.MemberId);
                if (fromMember is null) return ServiceResult<bool>.Fail("Không tìm thấy hồ sơ học viên chuyển nhượng.");
                var toMember = _store.Members.FirstOrDefault(m => m.Id == targetMemberId);
                if (toMember is null) return ServiceResult<bool>.Fail("Không tìm thấy học viên nhận.");

                var sessionsToMove = pkg.RemainingSessions;
                if (sessionsToMove <= 0)
                    return ServiceResult<bool>.Fail("Gói tập không còn buổi tập để chuyển nhượng.");

                // Trừ hết số buổi gói cũ qua sổ buổi tập
                pkg.RemainingSessions = 0;
                _store.SessionLedger.Add(new SessionLedgerEntry
                {
                    MemberId = fromMember.Id,
                    MemberPackageId = pkg.Id,
                    TransactionType = SessionTransactionType.ManualAdjustment,
                    DeltaSessions = -sessionsToMove,
                    ReferenceId = $"TRF-TO-{toMember.Id}",
                    Reason = $"Chuyển nhượng {sessionsToMove} buổi sang {toMember.FullName}: {Sanitize(reason)}",
                    PerformedBy = _user.CurrentActorName
                });

                // Tạo gói mới cho người nhận với đúng số buổi còn lại và hạn dùng giữ nguyên
                var newPkg = new MemberPackage
                {
                    Id = $"mp-trf-{Guid.NewGuid().ToString("N")[..5]}",
                    MemberId = toMember.Id,
                    PackageDefinitionId = pkg.PackageDefinitionId,
                    PackageName = $"{pkg.PackageName} (Nhận chuyển nhượng từ {fromMember.FullName})",
                    PackageType = pkg.PackageType,
                    Format = pkg.Format,
                    TotalSessions = sessionsToMove,
                    RemainingSessions = sessionsToMove,
                    PurchasedDate = DateOnly.FromDateTime(_user.SimulatedNow.DateTime),
                    ActivatedDate = DateOnly.FromDateTime(_user.SimulatedNow.DateTime),
                    ExpiryDate = pkg.ExpiryDate,
                    AllowedClassTypes = new List<ClassType>(pkg.AllowedClassTypes)
                };
                _store.MemberPackages.Add(newPkg);

                _store.SessionLedger.Add(new SessionLedgerEntry
                {
                    MemberId = toMember.Id,
                    MemberPackageId = newPkg.Id,
                    TransactionType = SessionTransactionType.ManualAdjustment,
                    DeltaSessions = sessionsToMove,
                    ReferenceId = $"TRF-FROM-{fromMember.Id}",
                    Reason = $"Nhận chuyển nhượng {sessionsToMove} buổi từ {fromMember.FullName}: {Sanitize(reason)}",
                    PerformedBy = _user.CurrentActorName
                });

                RecordAudit(
                    "TRANSFER_PACKAGE",
                    "MemberPackage",
                    pkg.Id,
                    reason,
                    $"{fromMember.FullName} ({sessionsToMove} buổi)",
                    $"Chuyển sang {toMember.FullName} ({newPkg.Id})");

                _store.MarkChanged("memberPackages", "sessionLedger", "auditLogs");
                return ServiceResult<bool>.Ok(true, $"Đã chuyển nhượng {sessionsToMove} buổi tập từ {fromMember.FullName} sang {toMember.FullName} thành công.");
            }
        }
        catch (SecurityAccessDeniedException ex)
        {
            return ServiceResult<bool>.Fail(ex.Message);
        }
    }

    private MemberSummaryDto BuildMemberSummary(Member m)
    {
        var today = DateOnly.FromDateTime(_user.SimulatedNow.DateTime);
        var pkgs = _store.MemberPackages.Where(p => p.MemberId == m.Id).OrderBy(p => p.ExpiryDate).ToList();
        var activePkgs = pkgs.Where(p => !p.IsFrozen && p.RemainingSessions > 0 && p.ExpiryDate >= today).ToList();
        var totalRemaining = activePkgs.Sum(p => p.RemainingSessions);
        var nearestExp = activePkgs.FirstOrDefault()?.ExpiryDate;

        var memberBookings = _store.Bookings.Where(b => b.MemberId == m.Id).ToList();
        var attendedCount = memberBookings.Count(b => b.Status == BookingStatus.Attended);
        var noShowCount = memberBookings.Count(b => b.Status == BookingStatus.NoShow);

        var createdLocalDate = DateOnly.FromDateTime(m.CreatedAtUtc.ToOffset(TimeSpan.FromHours(7)).DateTime);
        var earliestPkgDate = pkgs.Count > 0 ? pkgs.Min(p => p.PurchasedDate) : createdLocalDate;
        var registeredDate = earliestPkgDate < createdLocalDate ? earliestPkgDate : createdLocalDate;
        var tenureDays = Math.Max(0, today.DayNumber - registeredDate.DayNumber);
        var isLongTerm = tenureDays >= 30 || attendedCount >= 10 || pkgs.Count >= 2;

        var isDormant = m.LastAttendedDate.HasValue && (today.DayNumber - m.LastAttendedDate.Value.DayNumber) > 30;
        var isExpiring = (nearestExp.HasValue && (nearestExp.Value.DayNumber - today.DayNumber) <= 7) || (totalRemaining is > 0 and <= 2);

        var canSeeHealth = PermissionMatrix.CanViewFullHealthDetail(_user.CurrentRole, _user.CurrentMemberId, m.Id);
        var maskedHealth = canSeeHealth
            ? (string.IsNullOrWhiteSpace(m.SensitiveHealthInfoEncrypted) ? "Không có ghi chú bệnh lý" : m.SensitiveHealthInfoEncrypted)
            : (m.HasHealthWarning ? "Có lưu ý sức khỏe đặc biệt" : "Bình thường");

        return new MemberSummaryDto(
            m,
            totalRemaining,
            activePkgs.Count,
            nearestExp,
            attendedCount,
            noShowCount,
            isDormant,
            isExpiring,
            maskedHealth,
            registeredDate,
            tenureDays,
            pkgs.Count,
            isLongTerm);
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

    public ServiceResult<bool> SoftDeleteMember(string memberId, string reason)
    {
        try
        {
            PermissionMatrix.EnforceWrite(_user.CurrentRole, AppFeature.MemberProfile, "Xóa mềm hồ sơ hội viên");
            if (string.IsNullOrWhiteSpace(reason))
                return ServiceResult<bool>.Fail("Vui lòng nhập lý do xóa mềm hồ sơ.");

            lock (_store.SyncLock)
            {
                var member = _store.Members.FirstOrDefault(m => m.Id == memberId && !m.IsDeleted);
                if (member is null) return ServiceResult<bool>.Fail("Không tìm thấy hồ sơ hội viên đang hoạt động.");

                member.IsDeleted = true;
                member.UpdatedAtUtc = _user.SimulatedNow.ToUniversalTime();
                member.UpdatedBy = _user.CurrentActorName;

                RecordAudit("SOFT_DELETE_MEMBER", "Member", member.Id, reason, $"{member.FullName} ({member.Phone})", "IsDeleted=true (Chờ Quản lý duyệt xóa cứng)");
                _store.MarkChanged("members", "auditLogs");
                return ServiceResult<bool>.Ok(true, $"Đã xóa mềm hồ sơ '{member.FullName}' (đã ghi Audit Log, chờ Quản lý duyệt xóa cứng). Bạn có thể tạo bản mới để ghi đè thông tin cũ.");
            }
        }
        catch (SecurityAccessDeniedException ex)
        {
            return ServiceResult<bool>.Fail(ex.Message);
        }
    }

    public IReadOnlyList<Member> GetPendingHardDeleteMembers()
    {
        if (_user.CurrentRole != UserRole.Manager)
            return Array.Empty<Member>();

        return _store.Members.Where(m => m.IsDeleted).OrderByDescending(m => m.UpdatedAtUtc).ToList();
    }

    public ServiceResult<bool> ApproveHardDeleteMember(string memberId, bool approveDelete)
    {
        if (_user.CurrentRole != UserRole.Manager)
            return ServiceResult<bool>.Fail("Chỉ Quản lý mới có quyền duyệt xóa cứng hoặc khôi phục bản xóa mềm.");

        lock (_store.SyncLock)
        {
            var member = _store.Members.FirstOrDefault(m => m.Id == memberId && m.IsDeleted);
            if (member is null) return ServiceResult<bool>.Fail("Không tìm thấy bản ghi xóa mềm chờ duyệt.");

            if (approveDelete)
            {
                _store.Members.Remove(member);
                RecordAudit("HARD_DELETE_MEMBER_APPROVED", "Member", member.Id, "Quản lý duyệt xóa cứng bản xóa mềm", $"{member.FullName} (IsDeleted=true)", "Đã xóa vĩnh viễn");
                _store.MarkDeleted("members", member.Id);
                _store.MarkChanged("auditLogs");
                return ServiceResult<bool>.Ok(true, $"Đã duyệt xóa cứng vĩnh viễn hồ sơ '{member.FullName}'.");
            }

            member.IsDeleted = false;
            member.UpdatedAtUtc = _user.SimulatedNow.ToUniversalTime();
            member.UpdatedBy = _user.CurrentActorName;
            RecordAudit("RESTORE_SOFT_DELETED_MEMBER", "Member", member.Id, "Quản lý từ chối xóa cứng và khôi phục hồ sơ", "IsDeleted=true", $"{member.FullName} (Active)");
            _store.MarkChanged("members", "auditLogs");
            return ServiceResult<bool>.Ok(true, $"Đã khôi phục lại hồ sơ '{member.FullName}'.");
        }
    }

    public ServiceResult<string> SubmitConsultationRequest(string branchId, string packageName, string customerName, string contact)
    {
        if (string.IsNullOrWhiteSpace(customerName) || customerName.Trim().Length < 2)
            return ServiceResult<string>.Fail("Vui lòng nhập Họ tên của bạn (tối thiểu 2 ký tự).");

        var rawContact = (contact ?? "").Trim();
        var digits = new string(rawContact.Where(char.IsDigit).ToArray());
        var isPhone = digits.Length == 10;
        var isEmail = rawContact.Contains('@') && rawContact.Contains('.');
        if (!isPhone && !isEmail)
            return ServiceResult<string>.Fail("Vui lòng nhập Số điện thoại đúng 10 chữ số hoặc Email hợp lệ để nhân viên liên hệ.");

        var cleanName = Sanitize(customerName);
        var cleanPkg = Sanitize(packageName);

        lock (_store.SyncLock)
        {
            // Kiểm tra trùng SĐT hoặc Email trong Members, UserAccounts và StaffAlerts đang chờ
            var existsInMembers = _store.Members.Any(m =>
                !m.IsDeleted &&
                ((isPhone && new string(m.Phone.Where(char.IsDigit).ToArray()) == digits) ||
                 (isEmail && m.Email.Equals(rawContact, StringComparison.OrdinalIgnoreCase))));
            var existsInUsers = _store.UserAccounts.Any(u =>
                (isPhone && new string(u.LoginPhone.Where(char.IsDigit).ToArray()) == digits) ||
                 (isEmail && u.Email.Equals(rawContact, StringComparison.OrdinalIgnoreCase)));
            var existsInAlerts = _store.StaffAlerts.Any(a =>
                a.Type == "Consult" && a.Detail.Contains(rawContact, StringComparison.OrdinalIgnoreCase));

            if (existsInMembers || existsInUsers || existsInAlerts)
                return ServiceResult<string>.Fail("Số điện thoại hoặc Email này đã tồn tại trong hệ thống / đang có yêu cầu tư vấn chờ xử lý.");

            // Lưu riêng vào bảng thông báo tư vấn (StaffAlerts), không tạo Lead/User để không ảnh hưởng tạo tài khoản
            var alert = new StaffAlertItem
            {
                Type = "Consult",
                Title = $"Yêu cầu tư vấn gói: {cleanPkg}",
                Detail = $"Khách: {cleanName} · Liên hệ: {rawContact}",
                Status = "Pending"
            };
            _store.StaffAlerts.Insert(0, alert);
            _store.MarkChanged("staffAlerts");

            return ServiceResult<string>.Ok(alert.Id, "Đã gửi yêu cầu tư vấn! Nhân viên Sora sẽ liên hệ với bạn trong ít phút.");
        }
    }

    public ServiceResult<bool> ResolveStaffAlert(string alertId, string newStatus)
    {
        if (_user.CurrentRole is not (UserRole.Manager or UserRole.Staff))
            return ServiceResult<bool>.Fail("Chỉ Nhân viên hoặc Quản lý mới có quyền xử lý thông báo này.");

        lock (_store.SyncLock)
        {
            var alert = _store.StaffAlerts.FirstOrDefault(a => a.Id == alertId);
            if (alert is null) return ServiceResult<bool>.Fail("Không tìm thấy thông báo.");

            // Xóa bản ghi tư vấn/thông báo khỏi bộ lưu tạm sau khi đã xử lý
            _store.StaffAlerts.Remove(alert);
            RecordAudit("RESOLVE_STAFF_ALERT", "StaffAlert", alert.Id, $"Xử lý & xóa thông báo: {newStatus}", alert.Title, "Removed");
            _store.MarkDeleted("staffAlerts", alert.Id);
            _store.MarkChanged("auditLogs");
            return ServiceResult<bool>.Ok(true, newStatus switch
            {
                "Consulted" => "Đã xác nhận tư vấn xong và xóa khỏi danh sách chờ.",
                "NoAnswer" => "Đã ghi nhận khách không nghe máy và xóa khỏi danh sách chờ.",
                _ => "Đã xác nhận thông báo."
            });
        }
    }
}
