using PilatesStudio.Domain.Entities;
using PilatesStudio.Domain.Enums;

namespace PilatesStudio.Application.DTOs;

public sealed class SubmitOrUpdateRatingRequest
{
    public string BookingId { get; set; } = "";
    public int ClassStars { get; set; } = 5;
    public int InstructorStars { get; set; } = 5;
    public List<string> SelectedTags { get; set; } = new();
    public string Comment { get; set; } = "";
    public bool IsAnonymousToInstructor { get; set; } = true;
}

public sealed record MemberAttendableRatingItemDto(
    Booking Booking,
    ClassSession Session,
    Room Room,
    Instructor Instructor,
    ClassRating? ExistingRating,
    string EligibilityState, // PendingRating | RatedCanEdit24h | RatedLocked | Expired7Days
    DateTimeOffset RatingDeadline);

public sealed record ClassRatingViewDto(
    ClassRating Rating,
    ClassSession Session,
    Room Room,
    Instructor Instructor,
    string DisplayMemberName, // Đã ẩn danh với HLV nếu IsAnonymousToInstructor = true
    string DisplayComment,    // Đã che nếu IsCommentHiddenByManager = true (trừ Quản lý vẫn thấy chú thích)
    RatingFollowUp? FollowUp);

public sealed record InstructorRatingSummaryDto(
    Instructor Instructor,
    int TotalRatingsCount,
    bool HasEnoughRatingsForBadge, // RT-04: >= 3 đánh giá mới hiển thị điểm TB chính thức
    double AverageInstructorStars,
    double AverageClassStars,
    int LowRatingsCount);

public sealed record StudioRatingOverviewDto(
    int TotalRatingsCount,
    int TotalAttendedBookingsCount,
    int ResponseRatePercent,
    double AverageClassStars,
    double AverageInstructorStars,
    int PendingLowRatingAlertsCount,
    Dictionary<int, int> StarDistribution, // 5 -> count, 4 -> count...
    IReadOnlyList<InstructorRatingSummaryDto> InstructorSummaries);

