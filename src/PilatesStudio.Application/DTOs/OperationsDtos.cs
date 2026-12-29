using PilatesStudio.Domain.Entities;
using PilatesStudio.Domain.Enums;

namespace PilatesStudio.Application.DTOs;

public sealed class DirectPackageRegistrationRequest
{
    public string BranchId { get; set; } = "br-hcm-01";
    public string MemberId { get; set; } = "mem-01";
    public string PackageDefinitionId { get; set; } = "pkg-14-10";
    public string? VoucherCode { get; set; }
    public bool IncludeVat8Percent { get; set; } = false;
    public PaymentMethod PaymentMethod { get; set; } = PaymentMethod.VietQrTransfer;
    public long PaidNowVnd { get; set; }
    public DateOnly? DebtDueDate { get; set; }
    public PackageActivationMode ActivationMode { get; set; } = PackageActivationMode.ImmediateOnPurchase;
    public bool ChainAfterCurrentPackage { get; set; } = true;
    public bool RequestElectronicInvoice { get; set; } = false;
    public string? TaxBuyerInfo { get; set; }
    public string Note { get; set; } = "Đăng ký gói tập trực tiếp";
}

public sealed class CreateOrUpdateVoucherRequest
{
    public string? ExistingVoucherId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public VoucherUsageType UsageType { get; set; } = VoucherUsageType.MultiUse;
    public VoucherDiscountType DiscountType { get; set; } = VoucherDiscountType.Percent;
    public long DiscountValue { get; set; } = 10;
    public long MaxDiscountVnd { get; set; } = 500_000;
    public long MinTuitionVnd { get; set; } = 0;
    public DateOnly ValidFrom { get; set; } = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).DateTime);
    public DateOnly ValidUntil { get; set; } = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).AddDays(30).DateTime);
    public int MaxTotalUses { get; set; } = 50;
    public int MaxUsesPerMember { get; set; } = 1;
    public ClassFormat? ApplicableFormat { get; set; }
    public bool OnlyForNewMembers { get; set; } = false;
    public string Reason { get; set; } = "Tạo/cập nhật mã voucher ưu đãi";
}

public sealed class BatchCreateVoucherRequest
{
    public string Prefix { get; set; } = "";
    public int Count { get; set; } = 10;
    public string Name { get; set; } = "";
    public VoucherDiscountType DiscountType { get; set; } = VoucherDiscountType.FixedAmountVnd;
    public long DiscountValue { get; set; } = 500_000;
    public long MaxDiscountVnd { get; set; } = 500_000;
    public long MinTuitionVnd { get; set; } = 2_000_000;
    public DateOnly ValidFrom { get; set; } = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).DateTime);
    public DateOnly ValidUntil { get; set; } = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).AddDays(30).DateTime);
    public ClassFormat? ApplicableFormat { get; set; }
    public bool OnlyForNewMembers { get; set; } = false;
    public string Reason { get; set; } = "Phát hành lô voucher 1 mã dùng 1 lần";
}

public sealed record VoucherValidationResultDto(
    bool IsValid,
    long DiscountVnd,
    string Message,
    Voucher? Voucher = null);

public sealed record VoucherGroupSummaryDto(
    string CampaignKey,
    string CampaignName,
    string RepresentativeVoucherId,
    VoucherUsageType UsageType,
    VoucherDiscountType DiscountType,
    long DiscountValue,
    long MaxDiscountVnd,
    long MinTuitionVnd,
    DateOnly ValidFrom,
    DateOnly ValidUntil,
    ClassFormat? ApplicableFormat,
    bool OnlyForNewMembers,
    int MaxUsesPerMember,
    int TotalCodeCount,
    int UsedCount,
    int UnusedCount,
    int AvailableToDispenseCount,
    int DispensedPendingCount,
    VoucherStatus Status,
    bool IsLocked,
    DateTimeOffset CreatedAtUtc);

public sealed record DispenseVoucherResultDto(
    string CampaignKey,
    string CampaignName,
    List<string> Codes,
    int RemainingAvailableCount,
    VoucherUsageType UsageType,
    DateOnly ValidUntil);

public sealed record VoucherDispenseSessionDto(
    string SessionId,
    string CampaignKey,
    string CampaignName,
    VoucherUsageType UsageType,
    DateTimeOffset DispensedAtUtc,
    string DispensedBy,
    DateOnly ValidUntil,
    List<string> Codes,
    int UsedCount,
    int UnusedCount);

public sealed class SaveStudioPromotionRequest
{
    public string? ExistingPromotionId { get; set; }
    public string Name { get; set; } = "";
    public string AnnouncementText { get; set; } = "";
    public bool ApplyToAllPackages { get; set; } = true;
    public string? TargetPackageDefinitionId { get; set; }
    public VoucherDiscountType DiscountType { get; set; } = VoucherDiscountType.Percent;
    public long DiscountValue { get; set; } = 10;
    public long MaxDiscountVnd { get; set; } = 500_000;
    public DateOnly ValidFrom { get; set; } = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).DateTime);
    public DateOnly ValidUntil { get; set; } = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).AddDays(30).DateTime);
    public bool IsActive { get; set; } = true;
    public bool AllowStackWithVoucher { get; set; } = true;
    public bool BroadcastToMembers { get; set; } = true;
}

public sealed class CreateRefundRequestDto
{
    public string RegistrationOrderId { get; set; } = "";
    public long RefundAmountVnd { get; set; }
    public int SessionsToRevoke { get; set; }
    public string Reason { get; set; } = "";
}

public sealed record InstructorPayrollSummaryDto(
    Instructor Instructor,
    int ClassesTaughtCount,
    int AssistantClassesCount,
    int TotalStudentsTaught,
    double AverageOccupancyPercent,
    long BaseTeachingPayVnd,
    long StudentTierBonusVnd,
    long PrivateCommissionVnd,
    long AdjustmentDeltaVnd,
    long TotalNetPayVnd,
    bool IsPeriodLocked);

public sealed record StudioDashboardMetricsDto(
    long CollectedRevenueVnd,          // Doanh thu thu về (tiền thực nhận trừ hoàn tiền)
    long RecognizedRevenueVnd,         // Doanh thu ghi nhận (giá trị buổi tập đã dùng + hết hạn)
    long OutstandingDebtVnd,           // Tổng công nợ học phí chưa thu
    int NewMembersCount,               // Số học viên đăng ký gói lần đầu
    int OverallOccupancyPercent,       // Tỷ lệ lấp đầy lớp = Học viên tham dự / Tổng sức chứa
    int TotalSessionsSold,             // Tổng số buổi đã bán
    int TotalSessionsUsed,             // Tổng số buổi đã sử dụng
    int TotalSessionsRemainingLiability,// Tổng số buổi còn tồn (nghĩa vụ phục vụ)
    int RetentionRatePercent,          // Tỷ lệ khách quay lại mua tiếp trong 30 ngày
    int NoShowAndLateCancelPercent,    // Tỷ lệ no-show & hủy muộn
    int TrialConversionPercent,        // Tỷ lệ chuyển đổi tập thử -> mua gói trong 14 ngày
    long TotalNotificationCostVnd);

