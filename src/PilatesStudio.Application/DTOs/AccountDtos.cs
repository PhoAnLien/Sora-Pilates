using PilatesStudio.Domain.Entities;
using PilatesStudio.Domain.Enums;

namespace PilatesStudio.Application.DTOs;

public sealed class CreateMemberAccountRequest
{
    public string BranchId { get; set; } = "br-hcm-01";
    public string FullName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Email { get; set; } = "";
    public string InitialPassword { get; set; } = "";
    public DateOnly? BirthDate { get; set; }
    public string Gender { get; set; } = "";
    public string EmergencyContact { get; set; } = "";
    public string Source { get; set; } = "Vãng lai";
    public string? InitialPackageDefinitionId { get; set; } // Tùy chọn: tạo tài khoản kèm đăng ký gói ngay tại quầy
    public NotificationChannel SendCredentialsChannel { get; set; } = NotificationChannel.Email;
}

public sealed class CreateStaffOrInstructorAccountRequest
{
    public string BranchId { get; set; } = "br-hcm-01";
    public string FullName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Email { get; set; } = "";
    public string InitialPassword { get; set; } = "";
    public UserRole Role { get; set; } = UserRole.Staff; // Chỉ Staff hoặc Instructor
    public string Certifications { get; set; } = "BASI Pilates Comprehensive";
    public long BaseRatePerSessionVnd { get; set; } = 420_000;
}

/// <summary>
/// Kết quả cấp tài khoản: mật khẩu tạm (OneTimePlainPassword) chỉ trả về đúng 1 lần lúc tạo/reset, không lưu dạng rõ trong Store.
/// </summary>
public sealed record IssuedAccountCredentialsDto(
    UserAccount Account,
    string OneTimePlainPassword,
    string? CreatedMemberId,
    string? CreatedInstructorId,
    string DeliverySummary);

