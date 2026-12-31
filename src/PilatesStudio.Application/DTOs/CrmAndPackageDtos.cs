using PilatesStudio.Domain.Entities;
using PilatesStudio.Domain.Enums;

namespace PilatesStudio.Application.DTOs;

public sealed class CreateOrUpdateMemberRequest
{
    public string? ExistingMemberId { get; set; }
    public string BranchId { get; set; } = "br-hcm-01";
    public string FullName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Email { get; set; } = "";
    public DateOnly? BirthDate { get; set; } = new(1995, 6, 15);
    public string Gender { get; set; } = "Nữ";
    public string EmergencyContact { get; set; } = "";
    public MemberStatus Status { get; set; } = MemberStatus.Active;
    public string Source { get; set; } = "Facebook";
    public string TagsCsv { get; set; } = "";
    public bool MarketingConsent { get; set; } = true;
}

public sealed class UpdateHealthAndWaiverRequest
{
    public string MemberId { get; set; } = "";
    public bool HasHealthWarning { get; set; }
    public string SensitiveHealthDetail { get; set; } = "";
    public string TrainingGoals { get; set; } = "";
    public string InstructorNotes { get; set; } = "";
    public bool SignWaiverNow { get; set; }
    public string Reason { get; set; } = "Cập nhật hồ sơ sức khỏe & cam kết";
}

public sealed class CreateLeadRequest
{
    public string BranchId { get; set; } = "br-hcm-01";
    public string FullName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Email { get; set; } = "";
    public string Source { get; set; } = "Facebook";
    public string UtmCampaign { get; set; } = "fb_reformer_trial_nov2026";
    public string GoalOrInterest { get; set; } = "Tập thử Reformer giảm đau lưng";
    public DateOnly? TrialScheduledDate { get; set; }
    public string Notes { get; set; } = "";
}

public sealed class AssignPackageRequest
{
    public string MemberId { get; set; } = "mem-01";
    public string PackageDefinitionId { get; set; } = "pkg-10";
    public PackageActivationMode ActivationMode { get; set; } = PackageActivationMode.ImmediateOnPurchase;
    public DateOnly? SpecificStartDate { get; set; }
    public bool ChainAfterCurrentPackage { get; set; } = true; // MP-06: Mua gói mới khi gói cũ còn hạn thì nối tiếp
    public string Reason { get; set; } = "Đăng ký gói tập cho hội viên";
}

public sealed class FreezePackageRequest
{
    public string MemberPackageId { get; set; } = "";
    public int FreezeDays { get; set; } = 14;
    public string Reason { get; set; } = "Hội viên đi công tác / có giấy xác nhận y tế";
}

public sealed class ManualSessionAdjustRequest
{
    public string MemberPackageId { get; set; } = "";
    public int DeltaSessions { get; set; } = 1; // + hoặc - số buổi tập
    public string Reason { get; set; } = ""; // Bắt buộc (Mục 2.2 & 3.3)
}

public sealed class RefundPackageSessionsRequest
{
    public string MemberPackageId { get; set; } = "";
    /// <summary>
    /// true = Hoàn toàn bộ gói (phục hồi về đủ TotalSessions & gia hạn nếu cần); false = Hoàn theo số buổi tùy chỉnh.
    /// </summary>
    public bool RestoreFullPackage { get; set; }
    public int SessionsToRefund { get; set; } = 1;
    public int ExtraValidityDays { get; set; } = 0;
    public string Reason { get; set; } = "";
}

public sealed record MemberSummaryDto(
    Member Member,
    int TotalRemainingSessions,
    int ActivePackageCount,
    DateOnly? NearestExpiryDate,
    int TotalAttendedCount,
    int TotalNoShowCount,
    bool IsDormantOver30Days,
    bool IsExpiringWithin7Days,
    string MaskedHealthInfo,
    DateOnly RegisteredDate,
    int TenureDays,
    int PackageCount,
    bool IsLongTermMember);

