using PilatesStudio.Domain.Entities;

namespace PilatesStudio.Application.DTOs;

public sealed record InstructorProfileDto(
    Instructor Instructor,
    bool CanViewCompensation,
    int TotalClassesTaught,
    int TotalStudentsTaught,
    double AverageOccupancyPercent,
    double AverageRatingStars,
    int TotalRatingsCount,
    bool HasEnoughRatingsForBadge,
    IReadOnlyList<SessionViewDto> UpcomingSessions,
    IReadOnlyList<ClassRatingViewDto> RecentRatings);

public sealed record TeachingHistoryItemDto(
    ClassSession Session,
    Room Room,
    int ActiveStudentsCount,
    int AttendedCount,
    int NoShowCount,
    bool IsAssistant);

