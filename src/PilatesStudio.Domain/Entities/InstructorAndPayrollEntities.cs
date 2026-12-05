using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using PilatesStudio.Domain.Enums;

namespace PilatesStudio.Domain.Entities;

[Table("instructors")]
public class Instructor : AuditableEntity
{
    [Required, MaxLength(40)]
    public string BranchId { get; set; } = "";

    [Required, MaxLength(100)]
    public string FullName { get; set; } = "";

    [Required, MaxLength(25)]
    public string Phone { get; set; } = "";

    [MaxLength(120)]
    public string Email { get; set; } = "";

    [MaxLength(1000)]
    public string Bio { get; set; } = "";

    [MaxLength(300)]
    public string Certifications { get; set; } = "";

    public List<ClassType> Specialties { get; set; } = new();

    public List<ClassFormat> AllowedFormats { get; set; } = new() { ClassFormat.OneToOne, ClassFormat.OneToTwo, ClassFormat.OneToFour };

    [MaxLength(40)]
    public string ContractType { get; set; } = "Full-time";

    public long BaseRatePerSessionVnd { get; set; }

    public long AssistantRateVnd { get; set; }

    public decimal PrivateCommissionPercent { get; set; }

    public List<DayOfWeek> OffDays { get; set; } = new();

    public bool IsActive { get; set; } = true;

    [ForeignKey(nameof(BranchId))]
    public Branch? Branch { get; set; }

    public ICollection<TimesheetEntry> Timesheets { get; set; } = new List<TimesheetEntry>();
}

[Table("substituteRequests")]
public class SubstituteTeachingRequest : AuditableEntity
{
    [Required, MaxLength(40)]
    public string BranchId { get; set; } = "";

    [Required, MaxLength(40)]
    public string SessionId { get; set; } = "";

    [Required, MaxLength(40)]
    public string FromInstructorId { get; set; } = "";

    [Required, MaxLength(40)]
    public string ToInstructorId { get; set; } = "";

    [Required, MaxLength(500)]
    public string Reason { get; set; } = "";

    public SubstituteRequestStatus Status { get; set; } = SubstituteRequestStatus.PendingPeerAccept;

    [ForeignKey(nameof(SessionId))]
    public ClassSession? Session { get; set; }

    [ForeignKey(nameof(FromInstructorId))]
    public Instructor? FromInstructor { get; set; }

    [ForeignKey(nameof(ToInstructorId))]
    public Instructor? ToInstructor { get; set; }
}

[Table("timesheets")]
public class TimesheetEntry : BaseEntity
{
    [Required, MaxLength(40)]
    public string BranchId { get; set; } = "";

    [Required, MaxLength(40)]
    public string InstructorId { get; set; } = "";

    [MaxLength(40)]
    public string? SessionId { get; set; }

    public DateOnly WorkDate { get; set; }

    [Required, MaxLength(150)]
    public string Title { get; set; } = "";

    public ClassType? ClassType { get; set; }

    public ClassFormat? Format { get; set; }

    public int StudentCount { get; set; }

    public bool IsAssistantRole { get; set; }

    public long BasePayVnd { get; set; }

    public long StudentTierBonusVnd { get; set; }

    public bool ManagerVerified { get; set; } = true;

    [ForeignKey(nameof(InstructorId))]
    public Instructor? Instructor { get; set; }
}

[Table("payrollPeriods")]
public class PayrollPeriod : BaseEntity
{
    [Required, MaxLength(40)]
    public string BranchId { get; set; } = "";

    [Required, MaxLength(15)]
    public string PeriodMonth { get; set; } = "11/2026";

    public bool IsLocked { get; set; }

    public DateTimeOffset? LockedAtUtc { get; set; }

    [MaxLength(100)]
    public string? LockedBy { get; set; }

    public ICollection<PayrollAdjustmentLine> Adjustments { get; set; } = new List<PayrollAdjustmentLine>();
}

[Table("payrollLines")]
public class PayrollAdjustmentLine : BaseEntity
{
    [Required, MaxLength(15)]
    public string PeriodMonth { get; set; } = "11/2026";

    [Required, MaxLength(40)]
    public string InstructorId { get; set; } = "";

    public long DeltaAmountVnd { get; set; }

    [Required, MaxLength(400)]
    public string Reason { get; set; } = "";

    [Required, MaxLength(100)]
    public string CreatedBy { get; set; } = "";

    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;

    [ForeignKey(nameof(InstructorId))]
    public Instructor? Instructor { get; set; }
}

