using PilatesStudio.Application.DTOs;
using PilatesStudio.Domain.Enums;

namespace PilatesStudio.Application.Interfaces;

/// <summary>
/// Hợp đồng dịch vụ Đánh giá lớp học & Giảng viên.
/// </summary>
public interface IRatingService
{
    IReadOnlyList<MemberAttendableRatingItemDto> GetMemberRatingItems(string memberId);
    ServiceResult<string> SubmitOrUpdateRating(SubmitOrUpdateRatingRequest request, bool isEditAllowed = false);
    IReadOnlyList<ClassRatingViewDto> GetRatings(
        string branchId,
        string? instructorId = null,
        ClassFormat? formatFilter = null,
        int? maxStarsFilter = null,
        bool onlyLowRatingAlerts = false);
    PagedResult<ClassRatingViewDto> GetRatingsPaged(
        string branchId,
        int page,
        int pageSize,
        string? instructorId = null,
        ClassFormat? formatFilter = null,
        int? maxStarsFilter = null,
        bool onlyLowRatingAlerts = false)
        => GetRatings(branchId, instructorId, formatFilter, maxStarsFilter, onlyLowRatingAlerts).ToPaged(page, pageSize);

    StudioRatingOverviewDto GetStudioRatingOverview(string branchId);
    InstructorRatingSummaryDto? GetInstructorRatingSummary(string instructorId);
    ServiceResult<bool> UpdateLowRatingFollowUp(string ratingId, RatingFollowUpStatus newStatus, string note);
    ServiceResult<bool> HideOrRestoreRatingComment(string ratingId, bool hide, string reason);
}

