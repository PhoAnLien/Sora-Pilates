using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using PilatesStudio.Domain.Enums;

namespace PilatesStudio.Domain.Entities;

[Table("branches")]
public class Branch : AuditableEntity
{
    [Required, MaxLength(120)]
    public string Name { get; set; } = "";

    [MaxLength(250)]
    public string Address { get; set; } = "";

    [MaxLength(30)]
    public string Phone { get; set; } = "";

    public bool IsActive { get; set; } = true;

    // Navigation properties (Code-First)
    public ICollection<Room> Rooms { get; set; } = new List<Room>();
    public ICollection<Instructor> Instructors { get; set; } = new List<Instructor>();
}

[Table("rooms")]
public class Room : AuditableEntity
{
    [Required, MaxLength(40)]
    public string BranchId { get; set; } = "";

    [Required, MaxLength(100)]
    public string Name { get; set; } = "";

    [Range(1, 50)]
    public int ReformerCapacity { get; set; }

    public bool HasMatArea { get; set; }

    public bool IsActive { get; set; } = true;

    [ForeignKey(nameof(BranchId))]
    public Branch? Branch { get; set; }
}

[Table("users")]
public class UserAccount : AuditableEntity
{
    [Required, MaxLength(40)]
    public string BranchId { get; set; } = "";

    /// <summary>
    /// SĐT định danh đăng nhập duy nhất (Unique Index: LoginPhone).
    /// </summary>
    [Required, MaxLength(25)]
    public string LoginPhone { get; set; } = "";

    [Required, MaxLength(100)]
    public string FullName { get; set; } = "";

    [MaxLength(120)]
    public string Email { get; set; } = "";

    public UserRole Role { get; set; }

    [MaxLength(40)]
    public string? LinkedMemberId { get; set; }

    [MaxLength(40)]
    public string? LinkedInstructorId { get; set; }

    /// <summary>
    /// Bắt buộc lưu mật khẩu đã băm (SHA-256 / BCrypt / Argon2), tuyệt đối không lưu dạng rõ (Spec 5.1.B).
    /// </summary>
    [Required, MaxLength(256)]
    public string PasswordHash { get; set; } = "";

    public bool MustChangePasswordOnFirstLogin { get; set; } = true;

    public bool IsLocked { get; set; }

    [MaxLength(250)]
    public string? LockReason { get; set; }

    public int FailedLoginAttempts { get; set; }

    public DateTimeOffset? LockoutEndUtc { get; set; }

    public DateTimeOffset? LastPasswordChangedAtUtc { get; set; }

    public DateTimeOffset? LastLoginAtUtc { get; set; }

    [ForeignKey(nameof(BranchId))]
    public Branch? Branch { get; set; }

    [ForeignKey(nameof(LinkedMemberId))]
    public Member? LinkedMember { get; set; }

    [ForeignKey(nameof(LinkedInstructorId))]
    public Instructor? LinkedInstructor { get; set; }
}

/// <summary>
/// Nhật ký thao tác nhạy cảm bất biến (Append-only Audit Log - Spec mục 2.3 & 5.1.B).
/// </summary>
[Table("auditLogs")]
public class AuditLogEntry : BaseEntity
{
    public DateTimeOffset TimestampUtc { get; set; } = DateTimeOffset.UtcNow;

    [Required, MaxLength(40)]
    public string BranchId { get; set; } = "";

    [Required, MaxLength(100)]
    public string ActorName { get; set; } = "";

    public UserRole ActorRole { get; set; }

    [Required, MaxLength(80)]
    public string Action { get; set; } = "";

    [Required, MaxLength(80)]
    public string EntityType { get; set; } = "";

    [Required, MaxLength(80)]
    public string EntityId { get; set; } = "";

    [Required, MaxLength(500)]
    public string Reason { get; set; } = "";

    [MaxLength(1000)]
    public string BeforeValue { get; set; } = "";

    [MaxLength(1000)]
    public string AfterValue { get; set; } = "";
}

