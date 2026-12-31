using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using PilatesStudio.Domain.Enums;

namespace PilatesStudio.Domain.Entities;

[Table("memberNotes")]
public class MemberNoteItem : BaseEntity
{
    [MaxLength(40)]
    public string MemberId { get; set; } = "";

    [Required, MaxLength(1000)]
    public string Content { get; set; } = "";

    /// <summary>
    /// true = Ghi chú chuyên môn HLV, false = Ghi chú nội bộ CSKH/Nhân viên (CR-06).
    /// </summary>
    public bool IsForInstructor { get; set; }

    [MaxLength(100)]
    public string CreatedBy { get; set; } = "";

    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// Hồ sơ sức khỏe nhạy cảm tách riêng theo thiết kế chuẩn (`healthProfiles` - Spec 5.2), liên kết 1-1 với Member.
/// </summary>
[Table("healthProfiles")]
public class HealthProfile : AuditableEntity
{
    [Required, MaxLength(40)]
    public string MemberId { get; set; } = "";

    public bool HasHealthWarning { get; set; }

    [EncryptedPiiField]
    [MaxLength(2000)]
    public string SensitiveConditionEncrypted { get; set; } = "";

    [MaxLength(500)]
    public string TrainingGoals { get; set; } = "";

    [MaxLength(1000)]
    public string InstructorMedicalNotes { get; set; } = "";

    [ForeignKey(nameof(MemberId))]
    public Member? Member { get; set; }
}

/// <summary>
/// Bản ký cam kết & miễn trừ trách nhiệm điện tử (`waivers` - Spec 3.2 CR-02 & 5.2).
/// </summary>
[Table("waivers")]
public class ElectronicWaiver : BaseEntity
{
    [Required, MaxLength(40)]
    public string MemberId { get; set; } = "";

    [Required, MaxLength(30)]
    public string Version { get; set; } = "v2.1-2026";

    public DateTimeOffset SignedAtUtc { get; set; } = DateTimeOffset.UtcNow;

    [MaxLength(60)]
    public string? SignedIpAddress { get; set; }

    [MaxLength(250)]
    public string? SignatureSnapshotHash { get; set; }

    [ForeignKey(nameof(MemberId))]
    public Member? Member { get; set; }
}

[Table("members")]
public class Member : AuditableEntity
{
    [Required, MaxLength(40)]
    public string BranchId { get; set; } = "";

    [Required, MaxLength(100)]
    public string FullName { get; set; } = "";

    /// <summary>
    /// Định danh SĐT duy nhất cho Học viên (Unique Index: Phone).
    /// </summary>
    [Required, MaxLength(25)]
    public string Phone { get; set; } = "";

    /// <summary>
    /// Token bí mật ngẫu nhiên để xuất lịch cá nhân (.ics) chống đoán ID (AUTH-001).
    /// </summary>
    [MaxLength(64)]
    public string CalendarFeedToken { get; set; } = "";

    [MaxLength(120)]
    public string Email { get; set; } = "";

    public DateOnly? BirthDate { get; set; }

    [MaxLength(20)]
    public string Gender { get; set; } = "Nữ";

    [MaxLength(150)]
    public string EmergencyContact { get; set; } = "";

    public MemberStatus Status { get; set; } = MemberStatus.Active;

    [MaxLength(50)]
    public string Source { get; set; } = "Facebook";

    [MaxLength(40)]
    public string? PreferredInstructorId { get; set; }

    public DateOnly? LastAttendedDate { get; set; }

    public List<string> Tags { get; set; } = new();

    [MaxLength(1000)]
    public string InternalNotes { get; set; } = "";

    [MaxLength(1000)]
    public string InstructorNotes { get; set; } = "";

    public List<MemberNoteItem> NoteTimeline { get; set; } = new();

    public bool HasHealthWarning { get; set; }

    [EncryptedPiiField]
    [MaxLength(2000)]
    public string SensitiveHealthInfoEncrypted { get; set; } = "";

    [MaxLength(500)]
    public string TrainingGoals { get; set; } = "Cải thiện tư thế, tăng sức mạnh cơ lõi (Core).";

    public bool WaiverSigned { get; set; }

    [MaxLength(30)]
    public string WaiverVersion { get; set; } = "v2.1-2026";

    public DateTimeOffset? WaiverSignedAt { get; set; }

    public bool MarketingConsent { get; set; } = true;

    public bool HadTrialSession { get; set; }

    /// <summary>
    /// Tổng công nợ học phí hiện tại của học viên (tự động đồng bộ theo các khoản phải thu và lần thu).
    /// </summary>
    public long TotalDebtVnd { get; set; }

    // Navigation properties (Code-First)
    [ForeignKey(nameof(BranchId))]
    public Branch? Branch { get; set; }

    public HealthProfile? HealthProfile { get; set; }
    public ICollection<ElectronicWaiver> Waivers { get; set; } = new List<ElectronicWaiver>();
    public ICollection<MemberPackage> Packages { get; set; } = new List<MemberPackage>();
    public ICollection<Booking> Bookings { get; set; } = new List<Booking>();
}

/// <summary>
/// Khách hàng tiềm năng (CR-03): Pipeline Lead → Hẹn tập thử → Đã tập thử → Mua gói → Mất.
/// </summary>
[Table("leads")]
public class Lead : AuditableEntity
{
    [Required, MaxLength(40)]
    public string BranchId { get; set; } = "";

    [Required, MaxLength(100)]
    public string FullName { get; set; } = "";

    [Required, MaxLength(25)]
    public string Phone { get; set; } = "";

    [MaxLength(120)]
    public string Email { get; set; } = "";

    [MaxLength(50)]
    public string Source { get; set; } = "Facebook";

    [MaxLength(120)]
    public string UtmCampaign { get; set; } = "";

    public LeadStage Stage { get; set; } = LeadStage.NewLead;

    [MaxLength(300)]
    public string GoalOrInterest { get; set; } = "";

    [MaxLength(100)]
    public string AssignedStaff { get; set; } = "Trần Ngọc Ánh (Nhân viên)";

    public DateOnly? TrialScheduledDate { get; set; }

    [MaxLength(1000)]
    public string Notes { get; set; } = "";

    [MaxLength(40)]
    public string? ConvertedMemberId { get; set; }

    [ForeignKey(nameof(BranchId))]
    public Branch? Branch { get; set; }

    [ForeignKey(nameof(ConvertedMemberId))]
    public Member? ConvertedMember { get; set; }
}

