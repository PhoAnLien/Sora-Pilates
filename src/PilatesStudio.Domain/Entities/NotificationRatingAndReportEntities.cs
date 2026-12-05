using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using PilatesStudio.Domain.Enums;

namespace PilatesStudio.Domain.Entities;

[Table("notificationTemplates")]
public class NotificationTemplate : BaseEntity
{
    public NotificationEventType EventType { get; set; }

    [Required, MaxLength(140)]
    public string Name { get; set; } = "";

    public NotificationChannel DefaultChannel { get; set; }

    [MaxLength(200)]
    public string TimingRule { get; set; } = "";

    [Required, MaxLength(1000)]
    public string TemplateVi { get; set; } = "";

    [MaxLength(1000)]
    public string TemplateEn { get; set; } = "";

    public bool IsEnabled { get; set; } = true;

    public long CostPerMessageVnd { get; set; }
}

[Table("notificationLogs")]
public class NotificationLog : BaseEntity
{
    [Required, MaxLength(40)]
    public string BranchId { get; set; } = "";

    public NotificationEventType EventType { get; set; }

    public NotificationChannel Channel { get; set; }

    [Required, MaxLength(100)]
    public string RecipientName { get; set; } = "";

    [Required, MaxLength(120)]
    public string RecipientContact { get; set; } = "";

    [Required, MaxLength(1500)]
    public string Content { get; set; } = "";

    [MaxLength(50)]
    public string DeliveryStatus { get; set; } = "Delivered";

    public long CostVnd { get; set; }

    public DateTimeOffset SentAtUtc { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// Hạn tự động dọn dẹp log thông báo cũ (TTL Index - Spec 5.2).
    /// </summary>
    public DateTimeOffset? ExpireAtUtc { get; set; }
}

[Table("classRatings")]
public class ClassRating : BaseEntity
{
    [Required, MaxLength(40)]
    public string BranchId { get; set; } = "br-hcm-01";

    /// <summary>
    /// Ràng buộc duy nhất `(BookingId)` đảm bảo mỗi lượt tham dự chỉ có 1 đánh giá (RT-01).
    /// </summary>
    [Required, MaxLength(40)]
    public string BookingId { get; set; } = "";

    [Required, MaxLength(40)]
    public string SessionId { get; set; } = "";

    [Required, MaxLength(40)]
    public string MemberId { get; set; } = "";

    [Required, MaxLength(40)]
    public string InstructorId { get; set; } = "";

    public ClassFormat Format { get; set; } = ClassFormat.OneToFour;

    [Range(1, 5)]
    public int ClassStars { get; set; } = 5;

    [Range(1, 5)]
    public int InstructorStars { get; set; } = 5;

    public List<string> Tags { get; set; } = new();

    [MaxLength(500)]
    public string Comment { get; set; } = "";

    public bool IsAnonymousToInstructor { get; set; } = true;

    public bool IsCommentHiddenByManager { get; set; }

    [MaxLength(300)]
    public string? HiddenReason { get; set; }

    [MaxLength(100)]
    public string? HiddenBy { get; set; }

    public DateTimeOffset SubmittedAtUtc { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset? LastEditedAtUtc { get; set; }

    [NotMapped]
    public bool IsLowRating => ClassStars <= 2 || InstructorStars <= 2;

    [NotMapped]
    public double AverageStars => Math.Round((ClassStars + InstructorStars) / 2.0, 1);

    [ForeignKey(nameof(BookingId))]
    public Booking? Booking { get; set; }

    [ForeignKey(nameof(SessionId))]
    public ClassSession? Session { get; set; }

    [ForeignKey(nameof(MemberId))]
    public Member? Member { get; set; }

    [ForeignKey(nameof(InstructorId))]
    public Instructor? Instructor { get; set; }

    public RatingFollowUp? FollowUp { get; set; }
}

[Table("ratingFollowUps")]
public class RatingFollowUp : BaseEntity
{
    [Required, MaxLength(40)]
    public string RatingId { get; set; } = "";

    [Required, MaxLength(40)]
    public string BranchId { get; set; } = "br-hcm-01";

    public RatingFollowUpStatus Status { get; set; } = RatingFollowUpStatus.New;

    [MaxLength(500)]
    public string Note { get; set; } = "";

    [MaxLength(100)]
    public string? HandledBy { get; set; }

    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;

    [ForeignKey(nameof(RatingId))]
    public ClassRating? Rating { get; set; }
}

/// <summary>
/// Bản chụp tổng hợp báo cáo định kỳ (`reportSnapshots` - Spec 5.2) để chạy báo cáo nặng nhanh mà không quét toàn bộ bảng giao dịch.
/// </summary>
[Table("reportSnapshots")]
public class ReportSnapshot : BaseEntity
{
    [Required, MaxLength(40)]
    public string BranchId { get; set; } = "";

    public DateOnly SnapshotDate { get; set; }

    [Required, MaxLength(30)]
    public string PeriodKey { get; set; } = ""; // VD: 2026-11

    public long CollectedRevenueVnd { get; set; }

    public long RecognizedRevenueVnd { get; set; }

    public long OutstandingDebtVnd { get; set; }

    public int TotalSessionsSold { get; set; }

    public int TotalSessionsUsed { get; set; }

    public int TotalSessionsRemainingLiability { get; set; }

    public int OverallOccupancyPercent { get; set; }

    public double AverageClassStars { get; set; }

    public DateTimeOffset GeneratedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

