using PilatesStudio.Domain.Entities;
using PilatesStudio.Domain.Enums;

namespace PilatesStudio.Domain.Rules;

/// <summary>
/// Thực thi toàn bộ quy tắc nghiệp vụ CL-01 đến CL-14 và BK-01..BK-10 trong tầng Domain.
/// </summary>
public static class ClassScheduleRules
{
    public const int DefaultInstructorBreakMinutes = 0; // Đã bỏ yêu cầu nghỉ 10 phút giữa 2 lớp của HLV
    public const int AdvanceBookingRequiredHours = 2; // Đóng đăng ký trực tuyến trước giờ học 2 giờ để học viên dễ dàng chọn lớp
    public const int PrivateOrDuoAdvanceBookingHours = 2;
    public const int MaxYogaCapacity = 50;

    public static int GetRequiredAdvanceHours(ClassFormat format) => AdvanceBookingRequiredHours;

    public static int GetFormatCapacity(ClassFormat format) => format switch
    {
        ClassFormat.OneToOne => 1,
        ClassFormat.OneToTwo => 2,
        ClassFormat.OneToFour => 4,
        ClassFormat.OneToSix => 6,
        ClassFormat.Yoga => MaxYogaCapacity,
        _ => 4
    };

    public static string FormatShort(ClassFormat format) => format switch
    {
        ClassFormat.OneToOne => "1-1",
        ClassFormat.OneToTwo => "1-2",
        ClassFormat.OneToFour => "1-4",
        ClassFormat.OneToSix => "1-6",
        ClassFormat.Yoga => "Yoga",
        _ => "1-4"
    };

    public static string FormatLabel(ClassFormat format) => format switch
    {
        ClassFormat.OneToOne => "1-1 (1 HLV : 1 HV)",
        ClassFormat.OneToTwo => "1-2 (1 HLV : 2 HV)",
        ClassFormat.OneToFour => "1-4 (1 HLV : 4 HV)",
        ClassFormat.OneToSix => "1-6 (1 HLV : 6 HV)",
        ClassFormat.Yoga => "Yoga (Sĩ số linh hoạt)",
        _ => "1-4 (1 HLV : 4 HV)"
    };

    public static (int DefaultCapacity, int DefaultFreeCancelHours, int OpenDaysBefore, int CloseMinutesBefore) GetDefaultsForFormat(ClassFormat format, int roomReformerCapacity)
    {
        if (format == ClassFormat.Yoga)
        {
            return (12, 6, 30, GetRequiredAdvanceHours(format) * 60);
        }
        var cap = Math.Min(GetFormatCapacity(format), Math.Max(1, roomReformerCapacity));
        var freeCancel = format == ClassFormat.OneToOne ? 12 : 6;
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
            ClassType.Yoga => (12, 6, 30, 120),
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

        var maxRoomLimit = candidate.Format == ClassFormat.Yoga
            ? MaxYogaCapacity
            : (candidate.ClassType == ClassType.Mat ? room.ReformerCapacity + 4 : room.ReformerCapacity);
        var formatLimit = GetFormatCapacity(candidate.Format);
        if (candidate.MaxCapacity < 1 || candidate.MaxCapacity > maxRoomLimit)
            errors.Add(candidate.Format == ClassFormat.Yoga
                ? $"Sức chứa lớp Yoga phải từ 1 đến {MaxYogaCapacity} học viên."
                : $"Sức chứa tối đa ({candidate.MaxCapacity}) vượt quá giới hạn phòng '{room.Name}' ({maxRoomLimit} máy/chỗ).");

        if (candidate.Format != ClassFormat.Yoga && candidate.MaxCapacity > formatLimit)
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
                var bufferedStart = breakMinutes > 0 ? other.StartTime.AddMinutes(-breakMinutes) : other.StartTime;
                var bufferedEnd = breakMinutes > 0 ? other.EndTime.AddMinutes(breakMinutes) : other.EndTime;
                if (candidate.StartTime < bufferedEnd && candidate.EndTime > bufferedStart)
                {
                    var otherLocal = other.StartTime.ToOffset(TimeSpan.FromHours(7));
                    errors.Add($"[HLV:{instructor.FullName}|{other.TitleVi}|{otherLocal:HH:mm}–{other.EndTime.ToOffset(TimeSpan.FromHours(7)):HH:mm}] {otherLocal:dd/MM}");
                }
            }

            if (!string.IsNullOrWhiteSpace(candidate.AssistantInstructorId)
                && (other.InstructorId == candidate.AssistantInstructorId || other.AssistantInstructorId == candidate.AssistantInstructorId))
            {
                var bufferedStart = breakMinutes > 0 ? other.StartTime.AddMinutes(-breakMinutes) : other.StartTime;
                var bufferedEnd = breakMinutes > 0 ? other.EndTime.AddMinutes(breakMinutes) : other.EndTime;
                if (candidate.StartTime < bufferedEnd && candidate.EndTime > bufferedStart)
                {
                    var otherLocal = other.StartTime.ToOffset(TimeSpan.FromHours(7));
                    errors.Add($"[Trợ giảng|Trùng|{other.TitleVi}|{otherLocal:HH:mm}–{other.EndTime.ToOffset(TimeSpan.FromHours(7)):HH:mm}] {otherLocal:dd/MM}");
                }
            }

            if (other.RoomId == candidate.RoomId)
            {
                if (candidate.StartTime < other.EndTime && candidate.EndTime > other.StartTime)
                {
                    var otherLocal = other.StartTime.ToOffset(TimeSpan.FromHours(7));
                    errors.Add($"[Phòng:{room.Name}|{other.TitleVi}|{otherLocal:HH:mm}–{other.EndTime.ToOffset(TimeSpan.FromHours(7)):HH:mm}] {otherLocal:dd/MM}");
                }
            }
        }

        return errors;
    }

    /// <summary>
    /// Gom nhóm các lỗi trùng lịch lặp lại thành câu ngắn gọn, dễ đọc cho người dùng.
    /// </summary>
    public static List<string> CompactValidationErrors(IEnumerable<string> rawErrors)
    {
        var result = new List<string>();
        var grouped = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var groupOrder = new List<string>();

        foreach (var err in rawErrors)
        {
            if (err.StartsWith('[') && err.Contains("] "))
            {
                var closeIdx = err.IndexOf("] ", StringComparison.Ordinal);
                var header = err[1..closeIdx];
                var datePart = err[(closeIdx + 2)..].Trim();
                if (!grouped.TryGetValue(header, out var dates))
                {
                    dates = new List<string>();
                    grouped[header] = dates;
                    groupOrder.Add(header);
                }
                if (!dates.Contains(datePart))
                    dates.Add(datePart);
            }
            else if (!result.Contains(err))
            {
                result.Add(err);
            }
        }

        foreach (var header in groupOrder)
        {
            var dates = grouped[header];
            var shownDates = dates.Count <= 5
                ? string.Join(", ", dates)
                : $"{string.Join(", ", dates.Take(5))} (+{dates.Count - 5} buổi khác)";

            var parts = header.Split('|');
            if (parts.Length >= 3)
            {
                var target = parts[0].Replace("HLV:", "Trùng HLV ").Replace("Phòng:", "Trùng phòng ");
                var classTitle = parts[1];
                var timeRange = parts[^1];
                var countSuffix = dates.Count > 1 ? $" ({dates.Count} buổi)" : "";
                result.Add($"{target}{countSuffix}: {shownDates} · {timeRange} (lớp '{classTitle}')");
            }
            else
            {
                result.Add($"{header}: {shownDates}");
            }
        }

        return result;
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

