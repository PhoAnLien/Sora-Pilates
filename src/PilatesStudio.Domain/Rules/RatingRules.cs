using PilatesStudio.Domain.Entities;
using PilatesStudio.Domain.Enums;

namespace PilatesStudio.Domain.Rules;

/// <summary>
/// Thực thi quy tắc nghiệp vụ Đánh giá lớp học RT-01 đến RT-07 (Spec v1.2 mục 3.8).
/// </summary>
public static class RatingRules
{
    public const int RatingWindowDays = 7;
    public const int EditWindowHours = 24;
    public const int MinRatingsForPublicInstructorAverage = 3;

    public static readonly string[] PresetPositiveTags =
    {
        "Hướng dẫn dễ hiểu",
        "Chỉnh tư thế kỹ",
        "Đúng trình độ",
        "Phòng tập sạch & thơm",
        "Máy Reformer êm",
        "Năng lượng tích cực"
    };

    public static readonly string[] PresetImprovementTags =
    {
        "Nhịp độ hơi nhanh",
        "Bài tập hơi nặng",
        "Phòng hơi lạnh",
        "Cần giải thích kỹ hơn"
    };

    /// <summary>
    /// Kiểm tra điều kiện gửi hoặc sửa đánh giá (RT-01, RT-02, RT-03)
    /// </summary>
    public static (bool IsAllowed, string ErrorMessage) ValidateRatingSubmission(
        Booking booking,
        ClassSession session,
        ClassRating? existingRating,
        int classStars,
        int instructorStars,
        string? comment,
        DateTimeOffset now)
    {
        // Biên: lớp bị hủy không có đánh giá
        if (session.IsCancelled)
            return (false, "Lớp học đã hủy nên không thể đánh giá.");

        // Chỉ học viên đã được điểm danh 'Có mặt' (Attended) mới đánh giá được; No-show bị chặn
        if (booking.Status != BookingStatus.Attended)
            return (false, $"Chỉ học viên đã tham dự lớp ('Có mặt') mới được gửi đánh giá (Trạng thái hiện tại: {booking.Status}).");

        if (classStars is < 1 or > 5 || instructorStars is < 1 or > 5)
            return (false, "Điểm đánh giá sao cho Lớp và HLV phải từ 1 đến 5 sao.");

        if (!string.IsNullOrWhiteSpace(comment) && comment.Trim().Length > 500)
            return (false, "Nội dung nhận xét tối đa 500 ký tự.");

        if (existingRating is null)
        {
            // Cửa sổ gửi đánh giá mới trong vòng 7 ngày kể từ khi lớp kết thúc
            var daysSinceEnd = (now - session.EndTime).TotalDays;
            if (daysSinceEnd > RatingWindowDays)
                return (false, $"Đã quá thời hạn {RatingWindowDays} ngày kể từ khi buổi học kết thúc ({session.EndTime:dd/MM/yyyy HH:mm}), không thể gửi đánh giá mới.");
        }
        else
        {
            // Đã gửi đánh giá -> chỉ được sửa trong vòng 24 giờ sau khi gửi
            var hoursSinceSubmit = (now.ToUniversalTime() - existingRating.SubmittedAtUtc).TotalHours;
            if (hoursSinceSubmit > EditWindowHours)
                return (false, $"Mỗi buổi học chỉ được đánh giá 1 lần và chỉ được chỉnh sửa trong vòng {EditWindowHours} giờ sau khi gửi.");
        }

        return (true, "");
    }

    public static string ComputeEligibilityState(Booking booking, ClassSession session, ClassRating? existingRating, DateTimeOffset now)
    {
        if (session.IsCancelled) return "Cancelled";
        if (booking.Status != BookingStatus.Attended) return "NotAttended";
        if (existingRating is not null)
        {
            var canEdit = (now.ToUniversalTime() - existingRating.SubmittedAtUtc).TotalHours <= EditWindowHours;
            return canEdit ? "RatedCanEdit24h" : "RatedLocked";
        }

        var daysSinceEnd = (now - session.EndTime).TotalDays;
        if (daysSinceEnd > RatingWindowDays) return "Expired7Days";
        return "PendingRating";
    }
}

