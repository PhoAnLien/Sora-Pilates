using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using PilatesStudio.Domain.Enums;

namespace PilatesStudio.Domain.Entities;

[Table("packageDefinitions")]
public class PackageDefinition : AuditableEntity
{
    [Required, MaxLength(120)]
    public string Name { get; set; } = "";

    /// <summary>
    /// Gói gắn với đúng 1 hình thức lớp (1-1, 1-2, 1-4... - Spec v1.2 mục 3.3 & CL-15).
    /// </summary>
    public ClassFormat Format { get; set; } = ClassFormat.OneToFour;

    public PackageType Type { get; set; }

    [Range(1, 1000)]
    public int TotalSessions { get; set; }

    [Range(1, 730)]
    public int ValidityDays { get; set; }

    [Range(0, 500_000_000)]
    public long PriceVnd { get; set; }

    public List<ClassType> AllowedClassTypes { get; set; } = new();

    [Range(1, 10)]
    public int MaxBookingsPerDay { get; set; } = 2;

    [Range(0, 10)]
    public int MaxFreezeCount { get; set; } = 1;

    [Range(0, 180)]
    public int MaxFreezeDays { get; set; } = 30;

    public bool SellOnline { get; set; } = true;

    public bool IsActive { get; set; } = true;
}

[Table("memberPackages")]
public class MemberPackage : AuditableEntity
{
    [Required, MaxLength(40)]
    public string MemberId { get; set; } = "";

    [Required, MaxLength(40)]
    public string PackageDefinitionId { get; set; } = "";

    [Required, MaxLength(140)]
    public string PackageName { get; set; } = "";

    /// <summary>
    /// Quy tắc CL-15: Gói nào chỉ đặt được lớp thuộc đúng hình thức đó.
    /// </summary>
    public ClassFormat Format { get; set; } = ClassFormat.OneToFour;

    public PackageType PackageType { get; set; }

    public int TotalSessions { get; set; }

    /// <summary>
    /// Số buổi tập còn lại (luôn đối chiếu khớp tổng các dòng trong SessionLedger của gói này).
    /// </summary>
    public int RemainingSessions { get; set; }

    public DateOnly PurchasedDate { get; set; }

    public DateOnly? ActivatedDate { get; set; }

    public DateOnly ExpiryDate { get; set; }

    public PackageActivationMode ActivationMode { get; set; } = PackageActivationMode.ImmediateOnPurchase;

    public bool IsFrozen { get; set; }

    public int FreezeUsedCount { get; set; }

    public int MaxFreezeCount { get; set; } = 1;

    public int TotalFrozenDays { get; set; }

    public DateOnly? FrozenUntilDate { get; set; }

    [MaxLength(300)]
    public string? FreezeReason { get; set; }

    public List<ClassType> AllowedClassTypes { get; set; } = new();

    [ForeignKey(nameof(MemberId))]
    public Member? Member { get; set; }

    [ForeignKey(nameof(PackageDefinitionId))]
    public PackageDefinition? PackageDefinition { get; set; }

    public ICollection<SessionLedgerEntry> LedgerEntries { get; set; } = new List<SessionLedgerEntry>();
}

/// <summary>
/// Sổ buổi tập bất biến (Append-only Session Ledger - MP-04 & mục 3.3).
/// </summary>
[Table("sessionLedger")]
public class SessionLedgerEntry : BaseEntity
{
    [Required, MaxLength(40)]
    public string MemberId { get; set; } = "";

    [Required, MaxLength(40)]
    public string MemberPackageId { get; set; } = "";

    public SessionTransactionType TransactionType { get; set; }

    /// <summary>
    /// +đăng ký, -giữ/dùng, +hoàn, ±điều chỉnh số buổi thủ công.
    /// </summary>
    public int DeltaSessions { get; set; }

    [MaxLength(60)]
    public string ReferenceId { get; set; } = "";

    [Required, MaxLength(400)]
    public string Reason { get; set; } = "";

    [Required, MaxLength(100)]
    public string PerformedBy { get; set; } = "";

    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;

    [ForeignKey(nameof(MemberId))]
    public Member? Member { get; set; }

    [ForeignKey(nameof(MemberPackageId))]
    public MemberPackage? MemberPackage { get; set; }
}

