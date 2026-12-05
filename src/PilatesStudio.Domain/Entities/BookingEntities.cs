using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using PilatesStudio.Domain.Enums;

namespace PilatesStudio.Domain.Entities;

public enum stringTargetAudience
{
    AllMembers,
    SpecificPackageOnly,
    AllowTrial
}

[Table("classSessions")]
public class ClassSession : AuditableEntity
{
    [MaxLength(40)]
    public string? SeriesId { get; set; }

    [Required, MaxLength(40)]
    public string BranchId { get; set; } = "";

    [Required, MaxLength(40)]
    public string RoomId { get; set; } = "";

    [Required, MaxLength(100)]
    public string TitleVi { get; set; } = "";

    [MaxLength(100)]
    public string TitleEn { get; set; } = "";

    public ClassFormat Format { get; set; } = ClassFormat.OneToFour;

    public ClassType ClassType { get; set; }

    public ClassLevel Level { get; set; } = ClassLevel.AllLevels;

    [MaxLength(1000)]
    public string Description { get; set; } = "";

    public List<string> Tags { get; set; } = new();

    public DateTimeOffset StartTime { get; set; }

    [Range(15, 180)]
    public int DurationMinutes { get; set; } = 55;

    [NotMapped]
    public DateTimeOffset EndTime => StartTime.AddMinutes(DurationMinutes);

    [Required, MaxLength(40)]
    public string InstructorId { get; set; } = "";

    [MaxLength(40)]
    public string? AssistantInstructorId { get; set; }

    public bool InstructorConfirmed { get; set; } = true;

    [Range(1, 30)]
    public int MaxCapacity { get; set; } = 4;

    [Range(0, 30)]
    public int MinCapacity { get; set; } = 2;

    /// <summary>
    /// Bộ đếm nguyên tử phục vụ điều kiện chống overbooking (`BookedCount < MaxCapacity`) khi lưu CSDL.
    /// </summary>
    public int BookedCount { get; set; }

    public int ReservedWalkInSlots { get; set; } = 0;

    public bool AllowWaitlist { get; set; } = true;

    public int MaxWaitlist { get; set; } = 5;

    public DateTimeOffset OpenBookingAt { get; set; }

    public DateTimeOffset CloseBookingAt { get; set; }

    public int FreeCancelHoursBefore { get; set; } = 6;

    public stringTargetAudience TargetAudience { get; set; } = stringTargetAudience.AllMembers;

    public bool IsDraft { get; set; }

    public bool IsHidden { get; set; }

    public bool ShowRemainingSlots { get; set; } = true;

    [MaxLength(300)]
    public string MemberNote { get; set; } = "Vui lòng mang tất chống trượt và đến trước 10 phút.";

    [MaxLength(500)]
    public string InternalNote { get; set; } = "";

    public bool IsCancelled { get; set; }

    [MaxLength(300)]
    public string? CancelReason { get; set; }

    public bool FreeCancelOverrideDueToTimeChange { get; set; }

    // Navigation properties (Code-First)
    [ForeignKey(nameof(BranchId))]
    public Branch? Branch { get; set; }

    [ForeignKey(nameof(RoomId))]
    public Room? Room { get; set; }

    [ForeignKey(nameof(InstructorId))]
    public Instructor? Instructor { get; set; }

    [ForeignKey(nameof(AssistantInstructorId))]
    public Instructor? AssistantInstructor { get; set; }

    public ICollection<Booking> Bookings { get; set; } = new List<Booking>();
    public ICollection<WaitlistEntry> WaitlistEntries { get; set; } = new List<WaitlistEntry>();
}

[Table("bookings")]
public class Booking : AuditableEntity
{
    [Required, MaxLength(40)]
    public string SessionId { get; set; } = "";

    [Required, MaxLength(40)]
    public string MemberId { get; set; } = "";

    [Required, MaxLength(40)]
    public string MemberPackageId { get; set; } = "";

    /// <summary>
    /// Khóa chống gửi đúp (Idempotency Key).
    /// </summary>
    [MaxLength(80)]
    public string? IdempotencyKey { get; set; }

    /// <summary>
    /// Mỗi lượt đặt luôn giữ đúng 1 buổi tập (Spec v1.2 mục 3.1 & 3.3).
    /// </summary>
    public int SessionsHeld { get; set; } = 1;

    public BookingStatus Status { get; set; } = BookingStatus.Confirmed;

    public DateTimeOffset BookedAtUtc { get; set; } = DateTimeOffset.UtcNow;

    [MaxLength(30)]
    public string BookedByRole { get; set; } = "";

    [MaxLength(100)]
    public string BookedByUser { get; set; } = "";

    public DateTimeOffset? CheckedInAtUtc { get; set; }

    public DateTimeOffset? CancelledAtUtc { get; set; }

    [MaxLength(300)]
    public string? CancelReason { get; set; }

    public bool IsLateOverride { get; set; }

    [ForeignKey(nameof(SessionId))]
    public ClassSession? Session { get; set; }

    [ForeignKey(nameof(MemberId))]
    public Member? Member { get; set; }

    [ForeignKey(nameof(MemberPackageId))]
    public MemberPackage? MemberPackage { get; set; }

    public ClassRating? Rating { get; set; }
}

[Table("waitlistEntries")]
public class WaitlistEntry : BaseEntity
{
    [Required, MaxLength(40)]
    public string SessionId { get; set; } = "";

    [Required, MaxLength(40)]
    public string MemberId { get; set; } = "";

    public DateTimeOffset JoinedAtUtc { get; set; } = DateTimeOffset.UtcNow;

    public WaitlistStatus Status { get; set; } = WaitlistStatus.Waiting;

    public DateTimeOffset? OfferExpiresAtUtc { get; set; }

    [ForeignKey(nameof(SessionId))]
    public ClassSession? Session { get; set; }

    [ForeignKey(nameof(MemberId))]
    public Member? Member { get; set; }
}

