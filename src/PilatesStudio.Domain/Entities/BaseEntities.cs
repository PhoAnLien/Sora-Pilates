using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace PilatesStudio.Domain.Entities;

/// <summary>
/// Lớp cơ sở cho mọi thực thể Code-First (hỗ trợ cả EF Core và MongoDB BSON ClassMap mà không phụ thuộc thư viện ngoài trong Domain).
/// </summary>
public abstract class BaseEntity
{
    [Key]
    [MaxLength(40)]
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..12];

    /// <summary>
    /// Token kiểm soát đồng thời lạc quan (Optimistic Concurrency) chống overbooking, trừ buổi đúp hoặc dùng voucher đúp.
    /// </summary>
    [ConcurrencyCheck]
    [MaxLength(36)]
    public string ConcurrencyStamp { get; set; } = Guid.NewGuid().ToString("N");
}

/// <summary>
/// Thực thể có dấu vết thời gian tạo / cập nhật UTC và cờ xóa mềm (Soft Delete).
/// </summary>
public abstract class AuditableEntity : BaseEntity
{
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;

    [MaxLength(100)]
    public string CreatedBy { get; set; } = "System";

    public DateTimeOffset? UpdatedAtUtc { get; set; }

    [MaxLength(100)]
    public string? UpdatedBy { get; set; }

    public bool IsDeleted { get; set; }
}

/// <summary>
/// Đánh dấu các trường nhạy cảm (PII / Hồ sơ bệnh án sức khỏe) cần mã hóa cấp trường (CSFLE / ValueConverter) khi lưu xuống CSDL.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class EncryptedPiiFieldAttribute : Attribute
{
}

public sealed class DomainException : Exception
{
    public string Code { get; }
    public DomainException(string code, string message) : base(message) => Code = code;
}

public sealed class SecurityAccessDeniedException : Exception
{
    public SecurityAccessDeniedException(string message) : base(message) { }
}

