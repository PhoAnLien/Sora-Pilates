using PilatesStudio.Domain.Entities;
using PilatesStudio.Domain.Enums;

namespace PilatesStudio.Domain.Rules;

/// <summary>
/// Thực thi toàn bộ quy tắc nghiệp vụ CL-01 đến CL-14 và BK-01..BK-10 trong tầng Domain.
/// </summary>
public static class ClassScheduleRules
{
    public const int DefaultInstructorBreakMinutes = 10;
    public const int AdvanceBookingRequiredHours = 2; // Đóng đăng ký trực tuyến trước giờ học 2 giờ để học viên dễ dàng chọn lớp
    public const int PrivateOrDuoAdvanceBookingHours = 2;

    public static int GetRequiredAdvanceHours(ClassFormat format) => AdvanceBookingRequiredHours;

    public static int GetFormatCapacity(ClassFormat format) => format switch
    {
        ClassFormat.OneToOne => 1,
        ClassFormat.OneToTwo => 2,
        ClassFormat.OneToFour => 4,
        ClassFormat.OneToSix => 6,
        _ => 4
    };

    public static string FormatShort(ClassFormat format) => format switch
    {
        ClassFormat.OneToOne => "1-1",
        ClassFormat.OneToTwo => "1-2",
        ClassFormat.OneToFour => "1-4",
        ClassFormat.OneToSix => "1-6",
        _ => "1-4"
    };

    public static string FormatLabel(ClassFormat format) => format switch
    {
        ClassFormat.OneToOne => "1-1 (1 HLV : 1 HV)",
        ClassFormat.OneToTwo => "1-2 (1 HLV : 2 HV)",
        ClassFormat.OneToFour => "1-4 (1 HLV : 4 HV)",
        ClassFormat.OneToSix => "1-6 (1 HLV : 6 HV)",
        _ => "1-4 (1 HLV : 4 HV)"
    };

    public static (int DefaultCapacity, int DefaultFreeCancelHours, int OpenDaysBefore, int CloseMinutesBefore) GetDefaultsForFormat(ClassFormat format, int roomReformerCapacity)
    {
        var cap = Math.Min(GetFormatCapacity(format), Math.Max(1, roomReformerCapacity));
        var freeCancel = format == ClassFormat.OneToOne ? 12 : 6;
        // Lớp 1-2 & 1-4 mở sẵn theo tháng (30 ngày); đóng đăng ký trực tuyến trước 2 giờ (120 phút)
        var openDays = format is ClassFormat.OneToFour or ClassFormat.OneToTwo ? 30 : 14;
        return (cap, freeCancel, openDays, GetRequiredAdvanceHours(format) * 60);
    }

    public static (int DefaultCapacity, int DefaultFreeCancelHours, int OpenDaysBefore, int CloseMinutesBefore) GetDefaultsForType(ClassType type, int roomReformerCapacity)
    {
        return type switch
        {
            ClassType.ReformerGroup => (Math.Min(4, roomReformerCapacity), 6, 30, 120),
            ClassType.Mat => (Math.Min(6, roomReformerCapacity + 4), 6, 30, 120),
            ClassType.Private => (1, 12, 14, 120),
            ClassType.SemiPrivate => (Math.Min(2, roomReformerCapacity), 6, 30, 120),
            ClassType.Trial => (Math.Min(4, roomReformerCapacity), 6, 14, 120),
            _ => (Math.Min(4, roomReformerCapacity), 6, 30, 120)
        };
    }

    /// <summary>
    /// Tính trạng thái vòng đời buổi học theo thời gian thực.
    /// </summary>
    public static SessionStatus ComputeLifecycleStatus(ClassSession session, int activeBookingCount, DateTimeOffset now)
    {
        if (session.IsCancelled) return SessionStatus.Cancelled;
        if (session.IsDraft) return SessionStatus.Draft;
        if (now >= session.EndTime) return SessionStatus.Completed;
        if (now >= session.StartTime && now < session.EndTime) return SessionStatus.InProgress;
        if (now < session.OpenBookingAt) return SessionStatus.PublishedNotOpen;
        if (now >= session.CloseBookingAt || (session.StartTime - now).TotalHours < AdvanceBookingRequiredHours)
            return SessionStatus.BookingClosed;
        var publicAvailable = session.MaxCapacity - session.ReservedWalkInSlots - activeBookingCount;
        if (publicAvailable <= 0) return SessionStatus.Full;
        return SessionStatus.OpenForBooking;
    }

    /// <summary>
    /// Kiểm tra các điều kiện hợp lệ về thời gian, sức chứa, phòng và giảng viên khi tạo/sửa buổi học.
    /// </summary>
    public static List<string> ValidateSession(
        ClassSession candidate,
        Room room,
        Instructor instructor,
        IEnumerable<ClassSession> existingSessions,
        int currentBookedCount,
        DateTimeOffset now,
        UserRole actorRole,
        string? backdateReason,
        int breakMinutes = DefaultInstructorBreakMinutes)
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(candidate.TitleVi) || candidate.TitleVi.Length > 100)
            errors.Add("Tên lớp (Tiếng Việt) bắt buộc và tối đa 100 ký tự.");

        if (candidate.DurationMinutes < 15 || candidate.DurationMinutes > 180)
            errors.Add("Thời lượng buổi học phải từ 15 đến 180 phút.");

        if (candidate.StartTime < now.AddMinutes(-5))
        {
            if (actorRole != UserRole.Manager || string.IsNullOrWhiteSpace(backdateReason))
                errors.Add("Không thể tạo hoặc xếp lớp ở thời điểm trong quá khứ (Quản lý cần nhập lý do nếu ghi bù).");
        }

        var maxRoomLimit = candidate.ClassType == ClassType.Mat ? room.ReformerCapacity + 4 : room.ReformerCapacity;
        var formatLimit = GetFormatCapacity(candidate.Format);
        if (candidate.MaxCapacity < 1 || candidate.MaxCapacity > maxRoomLimit)
            errors.Add($"Sức chứa tối đa ({candidate.MaxCapacity}) vượt quá giới hạn phòng '{room.Name}' ({maxRoomLimit} máy/chỗ).");

        if (candidate.MaxCapacity > formatLimit)
            errors.Add($"Lớp hình thức {FormatShort(candidate.Format)} có sức chứa tối đa không vượt quá {formatLimit} học viên.");

        if (candidate.Format == ClassFormat.OneToOne && candidate.MaxCapacity != 1)
            errors.Add("Lớp hình thức 1-1 phải có sức chứa tối đa = 1 học viên.");

        if (candidate.MinCapacity < 0 || candidate.MinCapacity > candidate.MaxCapacity)
            errors.Add("Số học viên tối thiểu không được lớn hơn số học viên tối đa.");

        if (candidate.MaxCapacity < currentBookedCount)
            errors.Add($"Không thể giảm sức chứa xuống {candidate.MaxCapacity} vì đã có {currentBookedCount} học viên đăng ký.");

        if (candidate.OpenBookingAt >= candidate.CloseBookingAt)
            errors.Add("Thời điểm mở đăng ký phải trước thời điểm đóng đăng ký.");
        if (candidate.CloseBookingAt > candidate.StartTime)
            errors.Add("Thời điểm đóng đăng ký không được muộn hơn giờ bắt đầu lớp.");

        var localStart = candidate.StartTime.ToOffset(TimeSpan.FromHours(7));
        if (instructor.OffDays.Contains(localStart.DayOfWeek))
            errors.Add($"Giảng viên {instructor.FullName} nghỉ cố định vào {FormatDayOfWeekVi(localStart.DayOfWeek)}.");

        foreach (var other in existingSessions)
        {
            if (other.Id == candidate.Id || other.IsCancelled || other.IsDeleted) continue;

            if (other.InstructorId == candidate.InstructorId || other.AssistantInstructorId == candidate.InstructorId)
            {
                var bufferedStart = other.StartTime.AddMinutes(-breakMinutes);
                var bufferedEnd = other.EndTime.AddMinutes(breakMinutes);
                if (candidate.StartTime < bufferedEnd && candidate.EndTime > bufferedStart)
                {
                    var otherLocal = other.StartTime.ToOffset(TimeSpan.FromHours(7));
                    errors.Add($"Trùng lịch giảng viên {instructor.FullName} với lớp '{other.TitleVi}' ({otherLocal:dd/MM HH:mm}–{other.EndTime.ToOffset(TimeSpan.FromHours(7)):HH:mm}, cần nghỉ {breakMinutes} phút giữa 2 lớp).");
                }
            }

            if (!string.IsNullOrWhiteSpace(candidate.AssistantInstructorId)
                && (other.InstructorId == candidate.AssistantInstructorId || other.AssistantInstructorId == candidate.AssistantInstructorId))
            {
                var bufferedStart = other.StartTime.AddMinutes(-breakMinutes);
                var bufferedEnd = other.EndTime.AddMinutes(breakMinutes);
                if (candidate.StartTime < bufferedEnd && candidate.EndTime > bufferedStart)
                {
                    var otherLocal = other.StartTime.ToOffset(TimeSpan.FromHours(7));
                    errors.Add($"Trùng lịch trợ giảng với lớp '{other.TitleVi}' ({otherLocal:dd/MM HH:mm}–{other.EndTime.ToOffset(TimeSpan.FromHours(7)):HH:mm}, cần nghỉ {breakMinutes} phút giữa 2 lớp).");
                }
            }

            if (other.RoomId == candidate.RoomId)
            {
                if (candidate.StartTime < other.EndTime && candidate.EndTime > other.StartTime)
                {
                    var otherLocal = other.StartTime.ToOffset(TimeSpan.FromHours(7));
                    errors.Add($"Trùng phòng tập với lớp '{other.TitleVi}' ({otherLocal:dd/MM HH:mm}–{other.EndTime.ToOffset(TimeSpan.FromHours(7)):HH:mm}).");
                }
            }
        }

        return errors;
    }

    public static string FormatDayOfWeekVi(DayOfWeek day) => day switch
    {
        DayOfWeek.Monday => "Thứ Hai",
        DayOfWeek.Tuesday => "Thứ Ba",
        DayOfWeek.Wednesday => "Thứ Tư",
        DayOfWeek.Thursday => "Thứ Năm",
        DayOfWeek.Friday => "Thứ Sáu",
        DayOfWeek.Saturday => "Thứ Bảy",
        DayOfWeek.Sunday => "Chủ Nhật",
        _ => ""
    };
}

