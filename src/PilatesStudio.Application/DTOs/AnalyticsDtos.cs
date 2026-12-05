namespace PilatesStudio.Application.DTOs;

public sealed record PeriodCustomerComparisonDto(
    string PeriodLabel,
    int NewLeadsCount,
    int NewMembersCount,
    int ActiveMembersCount,
    int TrialConversionPercent,
    int RetentionRatePercent,
    int DormantOrChurnPercent,
    double? ActiveGrowthPercentVsPrev,
    int? NewMembersDeltaVsPrev,
    int? RetentionDeltaPointsVsPrev);

