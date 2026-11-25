namespace HumanitarianCrisis.Api.Analytics;

/// <summary>Filter values applied to an operations analytics request.</summary>
public sealed record OperationsAnalyticsFilter(
    DateOnly From,
    DateOnly To,
    int? ProvinceId,
    int? DistrictId,
    string? ReportStatus);

/// <summary>Aggregated operations data safe for authorized administrative dashboards.</summary>
public sealed record OperationsAnalyticsResponse(
    OperationsAnalyticsFilters Filters,
    OperationsAnalyticsKpis Kpis,
    IReadOnlyList<AnalyticsCountMetric> ReportsByType,
    IReadOnlyList<AnalyticsCountMetric> ReportsBySeverity,
    IReadOnlyList<AnalyticsCountMetric> ReportsByStatus,
    IReadOnlyList<AnalyticsDateMetric> ReportsByDate,
    IReadOnlyList<AnalyticsCountMetric> RequestsByStatus,
    IReadOnlyList<AnalyticsDateMetric> RequestsByDate,
    IReadOnlyList<AnalyticsLocationMetric> RequestsByDistrict,
    IReadOnlyList<AnalyticsInventoryMetric> InventoryByResource,
    IReadOnlyList<AnalyticsStatusQuantityMetric> AllocationsByStatus,
    IReadOnlyList<AnalyticsShelterMetric> SheltersByDistrict,
    IReadOnlyList<AnalyticsCountMetric> VolunteersByAvailability,
    IReadOnlyList<AnalyticsCountMetric> AssignmentsByStatus,
    IReadOnlyList<AnalyticsCampaignMetric> CampaignProgress,
    IReadOnlyList<AnalyticsDonationMetric> DonationsByKindAndStatus,
    IReadOnlyList<AnalyticsDonationMovementMetric> DonationMovements,
    IReadOnlyList<AnalyticsMoneyMetric> FinancialDonationsByCurrency,
    IReadOnlyList<AnalyticsExpenditureMetric> ExpendituresByStatusAndCurrency,
    IReadOnlyList<AnalyticsCountMetric> RecommendationsByState,
    IReadOnlyList<AnalyticsCountMetric> RecommendationReviewsByAction);

/// <summary>Filters echoed by the analytics response.</summary>
public sealed record OperationsAnalyticsFilters(
    DateOnly From,
    DateOnly To,
    int? ProvinceId,
    int? DistrictId,
    string? ReportStatus);

/// <summary>Database-backed high-level operations totals.</summary>
public sealed record OperationsAnalyticsKpis(
    int CrisisReports,
    int CriticalReports,
    int PendingReports,
    long AffectedPeople,
    int EmergencyRequests,
    int OpenRequests,
    int CriticalOpenRequests,
    int ResourceTypesWithStock,
    int ResourceTypesWithShortages,
    int Allocations,
    int Shelters,
    long ShelterCapacity,
    long OccupiedShelterPlaces,
    long AvailableShelterPlaces,
    int Volunteers,
    int VolunteersAvailableNow,
    int Assignments,
    int CompletedAssignments,
    int Campaigns,
    int ActiveCampaigns,
    int FlaggedDonationsPendingReview,
    int PendingExpenditures,
    int AiRecommendations,
    int PendingAiRecommendations,
    int HumanApprovedAiRecommendations,
    int HumanRecommendationDecisions,
    int AiOverrides,
    double? AiOverrideRatePercent,
    double? AverageResponseHours);

/// <summary>A named count used in charts and status summaries.</summary>
public sealed record AnalyticsCountMetric(string Label, int Count);

/// <summary>A date-bucketed count of records and affected people.</summary>
public sealed record AnalyticsDateMetric(DateOnly Date, int Count, long AffectedPeople);

/// <summary>Request counts associated with a province and district.</summary>
public sealed record AnalyticsLocationMetric(
    string Province,
    string District,
    int Requests,
    int CrisisReports);

/// <summary>Current stock compared with outstanding demand and active allocations.</summary>
public sealed record AnalyticsInventoryMetric(
    string ResourceType,
    string Unit,
    decimal AvailableQuantity,
    decimal OutstandingRequestQuantity,
    decimal AllocatedQuantity,
    decimal ShortageQuantity);

/// <summary>Resource allocations grouped by status and measurement unit.</summary>
public sealed record AnalyticsStatusQuantityMetric(
    string Status,
    string Unit,
    int Count,
    decimal Quantity);

/// <summary>Shelter capacity totals for one district.</summary>
public sealed record AnalyticsShelterMetric(
    string District,
    int Shelters,
    long Capacity,
    long Occupied,
    long Available);

/// <summary>Donation campaign progress within the selected reporting period.</summary>
public sealed record AnalyticsCampaignMetric(
    string Name,
    string Kind,
    string Status,
    decimal Target,
    decimal Progress,
    string Unit,
    double PercentComplete);

/// <summary>Donation record totals grouped without exposing donor details.</summary>
public sealed record AnalyticsDonationMetric(
    string Kind,
    string Status,
    string Unit,
    int Count,
    decimal Quantity,
    int FlaggedForReview);

/// <summary>Collected or distributed material quantities grouped by unit.</summary>
public sealed record AnalyticsDonationMovementMetric(
    string Kind,
    string Unit,
    int Count,
    decimal Quantity);

/// <summary>Received financial donations grouped by currency.</summary>
public sealed record AnalyticsMoneyMetric(string Currency, int Count, decimal Amount);

/// <summary>Expenditure totals grouped by approval status and currency.</summary>
public sealed record AnalyticsExpenditureMetric(
    string Status,
    string Currency,
    int Count,
    decimal Amount);

/// <summary>Exposes aggregate operational analytics from the persistence store.</summary>
public interface IOperationsAnalyticsService
{
    Task<OperationsAnalyticsResponse> GetAsync(
        OperationsAnalyticsFilter filter,
        CancellationToken cancellationToken);
}
