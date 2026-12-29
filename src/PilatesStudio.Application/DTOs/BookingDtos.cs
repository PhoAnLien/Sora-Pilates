using PilatesStudio.Domain.Entities;
using PilatesStudio.Domain.Enums;

namespace PilatesStudio.Application.DTOs;

public sealed record ServiceResult<T>(bool Success, string Message, T? Data = default, List<string>? Errors = null)
{
    public static ServiceResult<T> Ok(T data, string message = "Thành công.") => new(true, message, data);
    public static ServiceResult<T> Fail(string message, List<string>? errors = null) => new(false, message, default, errors);
}

public sealed class CreateOrUpdateClassRequest
{
    public string? ExistingSessionId { get; set; }
    public string BranchId { get; set; } = "br-hcm-01";
    public string RoomId { get; set; } = "rm-01";
    public string TitleVi { get; set; } = "Reformer Pilates Cơ Bản";
    public string TitleEn { get; set; } = "Reformer Foundation";
    public ClassType ClassType { get; set; } = ClassType.ReformerGroup;
    public ClassFormat Format { get; set; } = ClassFormat.OneToFour;
    public ClassLevel Level { get; set; } = ClassLevel.Beginner;
    public string Description { get; set; } = "Lớp tập trung vào hơi thở, kiểm soát core và căn chỉnh cột sống trên máy Reformer.";
    public string TagsCsv { get; set; } = "Core, Căn chỉnh tư thế";
    public DateOnly StartDate { get; set; } = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).DateTime.AddDays(4));
    public TimeOnly StartTimeOfDay { get; set; } = new(18, 0);
    public int DurationMinutes { get; set; } = 60;
    public RecurrencePattern Recurrence { get; set; } = RecurrencePattern.Once;
    public List<DayOfWeek> RepeatDays { get; set; } = new() { DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday };
    public int RepeatWeeks { get; set; } = 4;
    public bool SkipHolidays { get; set; } = true;
    public string InstructorId { get; set; } = "ins-01";
    public string? AssistantInstructorId { get; set; }
    public int MaxCapacity { get; set; } = 4;
    public int MinCapacity { get; set; } = 1;
    public int ReservedWalkInSlots { get; set; } = 0;
    public bool AllowWaitlist { get; set; } = false;
    public int MaxWaitlist { get; set; } = 0;
    public int OpenDaysBefore { get; set; } = 30;
    public int CloseMinutesBefore { get; set; } = 120; // Đóng đăng ký trực tuyến trước giờ học 2 giờ (120 phút)
    public int FreeCancelHoursBefore { get; set; } = 6;
    public stringTargetAudience TargetAudience { get; set; } = stringTargetAudience.AllMembers;
    public bool IsDraft { get; set; } = false;
    public bool IsHidden { get; set; } = false;
    public bool ShowRemainingSlots { get; set; } = true;
    public string MemberNote { get; set; } = "Mang tất chống trượt, đến trước 10 phút.";
    public string InternalNote { get; set; } = "";
    public string? ChangeReason { get; set; }
    public string EditSeriesScope { get; set; } = "Single";
    public string? InitialAssignMemberId { get; set; }
}

public sealed record SessionViewDto(
    ClassSession Session,
    Room Room,
    Instructor Instructor,
    Instructor? AssistantInstructor,
    SessionStatus LifecycleStatus,
    int ActiveBookingCount,
    int WaitlistCount,
    int RemainingPublicSlots,
    bool IsAlmostFull,
    bool IsUnderMinCapacityWarning);

public sealed record BookingDetailDto(
    Booking Booking,
    Member Member,
    string MaskedHealthSummary,
    string PackageName,
    int RemainingSessionsAfter);

public sealed record WaitlistDetailDto(
    WaitlistEntry Entry,
    Member Member,
    int Position);

public sealed class SaveInstructorRequest
{
    public string? ExistingInstructorId { get; set; }
    public string BranchId { get; set; } = "br-hcm-01";
    public string FullName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Email { get; set; } = "";
    public string Certifications { get; set; } = "";
    public string Bio { get; set; } = "";
    public string ContractType { get; set; } = "Full-time";
    public List<ClassFormat> AllowedFormats { get; set; } = new() { ClassFormat.OneToOne, ClassFormat.OneToTwo, ClassFormat.OneToFour };
    public List<DayOfWeek> OffDays { get; set; } = new();
    public bool IsActive { get; set; } = true;
}

