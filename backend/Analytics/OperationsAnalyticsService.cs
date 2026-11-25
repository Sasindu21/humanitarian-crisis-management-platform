using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianCrisis.Api.Analytics;

public sealed class OperationsAnalyticsService(ApplicationDbContext db, TimeProvider clock)
    : IOperationsAnalyticsService
{
    private static readonly string[] OpenRequestStatuses = ["Pending", "Approved", "InProgress"];
    private static readonly string[] ActiveAllocationStatuses = ["Approved", "Dispatched", "Delivered"];

    public async Task<OperationsAnalyticsResponse> GetAsync(
        OperationsAnalyticsFilter filter,
        CancellationToken cancellationToken)
    {
        var startUtc = filter.From.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var endUtc = filter.To.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var startOffset = new DateTimeOffset(startUtc);
        var endOffset = new DateTimeOffset(endUtc);
        var hasLocationFilter = filter.ProvinceId.HasValue || filter.DistrictId.HasValue;

        var matchingDistricts = db.Districts.AsNoTracking().AsQueryable();
        if (filter.ProvinceId is int provinceId)
            matchingDistricts = matchingDistricts.Where(row => row.ProvinceId == provinceId);
        if (filter.DistrictId is int districtId)
            matchingDistricts = matchingDistricts.Where(row => row.Id == districtId);
        var districtIds = matchingDistricts.Select(row => row.Id);
        var districtNames = matchingDistricts.Select(row => row.NameEnglish);
        var isSqlite = db.Database.ProviderName == "Microsoft.EntityFrameworkCore.Sqlite";
        var locationDistrictIds = isSqlite && hasLocationFilter
            ? await districtIds.ToHashSetAsync(cancellationToken)
            : null;

        var reports = db.CrisisReports.AsNoTracking()
            .Where(row => row.ReportedAt >= startUtc && row.ReportedAt < endUtc);
        if (filter.ReportStatus is not null)
            reports = reports.Where(row => row.Status == filter.ReportStatus);
        if (hasLocationFilter)
        {
            reports = reports.Where(report => db.EmergencyRequests.Any(request =>
                request.CrisisReportId == report.Id
                && request.GNDivisionId.HasValue
                && districtIds.Contains(request.GNDivision!.DSDivision.DistrictId)));
        }

        var reportTotals = await reports.GroupBy(_ => 1)
            .Select(group => new
            {
                Count = group.Count(),
                Critical = group.Count(row => row.Severity == "Critical"),
                Pending = group.Count(row => row.Status == "Pending"),
                AffectedPeople = group.Sum(row => (long)row.AffectedPeople)
            })
            .SingleOrDefaultAsync(cancellationToken);

        var reportsByType = await reports.GroupBy(row => row.CrisisType)
            .OrderBy(group => group.Key)
            .Select(group => new AnalyticsCountMetric(group.Key, group.Count()))
            .ToListAsync(cancellationToken);
        var reportsBySeverity = await reports.GroupBy(row => row.Severity)
            .OrderBy(group => group.Key)
            .Select(group => new AnalyticsCountMetric(group.Key, group.Count()))
            .ToListAsync(cancellationToken);
        var reportsByStatus = await reports.GroupBy(row => row.Status)
            .OrderBy(group => group.Key)
            .Select(group => new AnalyticsCountMetric(group.Key, group.Count()))
            .ToListAsync(cancellationToken);
        var reportsByDateRows = await reports.GroupBy(row => row.ReportedAt.Date)
            .Select(group => new { Date = group.Key, Count = group.Count(), AffectedPeople = group.Sum(row => (long)row.AffectedPeople) })
            .OrderBy(row => row.Date).ToListAsync(cancellationToken);
        var reportsByDate = reportsByDateRows.Select(row =>
            new AnalyticsDateMetric(DateOnly.FromDateTime(row.Date), row.Count, row.AffectedPeople)).ToArray();

        var requests = db.EmergencyRequests.AsNoTracking()
            .Where(row => row.RequestedAt >= startUtc && row.RequestedAt < endUtc);
        if (hasLocationFilter)
            requests = requests.Where(row => row.GNDivisionId.HasValue
                && districtIds.Contains(row.GNDivision!.DSDivision.DistrictId));

        var requestsByStatus = await requests.GroupBy(row => row.Status)
            .OrderBy(group => group.Key)
            .Select(group => new AnalyticsCountMetric(group.Key, group.Count()))
            .ToListAsync(cancellationToken);
        var requestsByDateRows = await requests.GroupBy(row => row.RequestedAt.Date)
            .Select(group => new { Date = group.Key, Count = group.Count() })
            .OrderBy(row => row.Date).ToListAsync(cancellationToken);
        var requestsByDate = requestsByDateRows.Select(row =>
            new AnalyticsDateMetric(DateOnly.FromDateTime(row.Date), row.Count, 0)).ToArray();
        var requestTotals = await requests.GroupBy(_ => 1)
            .Select(group => new
            {
                Count = group.Count(),
                Open = group.Count(row => OpenRequestStatuses.Contains(row.Status)),
                CriticalOpen = group.Count(row => row.Priority == "Critical" && OpenRequestStatuses.Contains(row.Status))
            })
            .SingleOrDefaultAsync(cancellationToken);
        var requestsByDistrict = await (
            from request in requests
            where request.GNDivisionId.HasValue
            group request by new
            {
                Province = request.GNDivision!.DSDivision.District.Province.NameEnglish,
                District = request.GNDivision.DSDivision.District.NameEnglish
            }
            into groupedRequests
            orderby groupedRequests.Key.Province, groupedRequests.Key.District
            select new AnalyticsLocationMetric(
                groupedRequests.Key.Province,
                groupedRequests.Key.District,
                groupedRequests.Count(),
                groupedRequests.Select(row => row.CrisisReportId).Distinct().Count()))
            .ToListAsync(cancellationToken);

        var demandRows = await requests
            .Where(row => OpenRequestStatuses.Contains(row.Status))
            .GroupBy(row => new { row.RequestType, row.UnitOfMeasure })
            .Select(group => new DemandSource(
                group.Key.RequestType,
                group.Key.UnitOfMeasure,
                group.Sum(row => row.QuantityRequested)))
            .ToListAsync(cancellationToken);
        var inventoryQuery = db.ResourceInventories.AsNoTracking()
            .Where(row => row.ResourceType.IsActive);
        if (hasLocationFilter)
            inventoryQuery = inventoryQuery.Where(row => row.GNDivisionId.HasValue
                && districtIds.Contains(row.GNDivision!.DSDivision.DistrictId));
        var inventoryRows = await inventoryQuery
            .GroupBy(row => new { row.ResourceType.NameEnglish, row.ResourceType.UnitOfMeasure })
            .Select(group => new InventorySource(
                group.Key.NameEnglish,
                group.Key.UnitOfMeasure,
                group.Sum(row => row.QuantityAvailable)))
            .ToListAsync(cancellationToken);

        var allocations = db.ResourceAllocations.AsNoTracking()
            .Where(row => row.AllocatedAt >= startUtc && row.AllocatedAt < endUtc);
        if (hasLocationFilter)
            allocations = allocations.Where(row => row.EmergencyRequest.GNDivisionId.HasValue
                && districtIds.Contains(row.EmergencyRequest.GNDivision!.DSDivision.DistrictId));
        var allocationStatusRows = await allocations
            .GroupBy(row => new { row.Status, Unit = row.EmergencyRequest.UnitOfMeasure })
            .Select(group => new
            {
                group.Key.Status,
                group.Key.Unit,
                Count = group.Count(),
                Quantity = group.Sum(row => row.QuantityAllocated)
            })
            .OrderBy(row => row.Status).ThenBy(row => row.Unit)
            .ToListAsync(cancellationToken);
        var allocationsByStatus = allocationStatusRows.Select(row =>
            new AnalyticsStatusQuantityMetric(row.Status, row.Unit, row.Count, row.Quantity)).ToArray();

        var openRequestIds = requests.Where(row => OpenRequestStatuses.Contains(row.Status)).Select(row => row.Id);
        var demandAllocationRows = await db.ResourceAllocations.AsNoTracking()
            .Where(row => openRequestIds.Contains(row.EmergencyRequestId)
                && ActiveAllocationStatuses.Contains(row.Status))
            .GroupBy(row => new
            {
                Type = row.EmergencyRequest.RequestType,
                Unit = row.EmergencyRequest.UnitOfMeasure
            })
            .Select(group => new AllocationSource(
                group.Key.Type,
                group.Key.Unit,
                group.Sum(row => row.QuantityAllocated)))
            .ToListAsync(cancellationToken);
        var inventoryByResource = BuildInventoryAnalytics(inventoryRows, demandRows, demandAllocationRows);

        var shelters = db.Shelters.AsNoTracking().AsQueryable();
        if (hasLocationFilter)
            shelters = shelters.Where(row => districtNames.Contains(row.District));
        var shelterTotals = await shelters.GroupBy(_ => 1)
            .Select(group => new
            {
                Count = group.Count(),
                Capacity = group.Sum(row => (long)row.Capacity),
                Occupied = group.Sum(row => (long)row.Occupied)
            })
            .SingleOrDefaultAsync(cancellationToken);
        var sheltersByDistrict = await shelters.GroupBy(row => row.District)
            .OrderBy(group => group.Key)
            .Select(group => new AnalyticsShelterMetric(
                group.Key,
                group.Count(),
                group.Sum(row => (long)row.Capacity),
                group.Sum(row => (long)row.Occupied),
                group.Sum(row => (long)(row.Capacity - row.Occupied))))
            .ToListAsync(cancellationToken);

        var volunteers = db.VolunteerProfiles.AsNoTracking().AsQueryable();
        if (hasLocationFilter)
            volunteers = volunteers.Where(row => districtNames.Contains(row.District));
        var volunteerCount = await volunteers.CountAsync(cancellationToken);
        var now = clock.GetUtcNow();
        int availableVolunteers;
        if (isSqlite)
        {
            var availabilityWindows = await volunteers.Where(row => row.Available && row.Verified)
                .Select(row => new { row.AvailableFrom, row.AvailableUntil })
                .ToListAsync(cancellationToken);
            availableVolunteers = availabilityWindows.Count(row =>
                (!row.AvailableFrom.HasValue || row.AvailableFrom.Value <= now)
                && (!row.AvailableUntil.HasValue || row.AvailableUntil.Value >= now));
        }
        else
        {
            availableVolunteers = await volunteers.CountAsync(row => row.Available && row.Verified
                && (!row.AvailableFrom.HasValue || row.AvailableFrom.Value <= now)
                && (!row.AvailableUntil.HasValue || row.AvailableUntil.Value >= now), cancellationToken);
        }
        var volunteersByAvailability = new[]
        {
            new AnalyticsCountMetric("Available now", availableVolunteers),
            new AnalyticsCountMetric("Not available or unverified", volunteerCount - availableVolunteers)
        };

        List<AnalyticsCountMetric> assignmentRows;
        if (isSqlite)
        {
            var assignmentSnapshots = await db.VolunteerAssignments.AsNoTracking()
                .Select(row => new
                {
                    row.AssignedAt,
                    row.Status,
                    row.CompletedAt,
                    DistrictId = row.EmergencyRequest.GNDivisionId.HasValue
                        ? row.EmergencyRequest.GNDivision!.DSDivision.DistrictId
                        : (int?)null
                })
                .ToListAsync(cancellationToken);
            assignmentRows = assignmentSnapshots
                .Where(row => row.AssignedAt >= startOffset && row.AssignedAt < endOffset
                    && (!hasLocationFilter || row.DistrictId.HasValue
                        && locationDistrictIds!.Contains(row.DistrictId.Value)))
                .GroupBy(row => row.Status ?? (row.CompletedAt.HasValue ? "Completed" : "Assigned"))
                .OrderBy(group => group.Key)
                .Select(group => new AnalyticsCountMetric(group.Key, group.Count()))
                .ToList();
        }
        else
        {
            var assignments = db.VolunteerAssignments.AsNoTracking()
                .Where(row => row.AssignedAt >= startOffset && row.AssignedAt < endOffset);
            if (hasLocationFilter)
                assignments = assignments.Where(row => row.EmergencyRequest.GNDivisionId.HasValue
                    && districtIds.Contains(row.EmergencyRequest.GNDivision!.DSDivision.DistrictId));
            assignmentRows = await assignments
                .GroupBy(row => row.Status ?? (row.CompletedAt.HasValue ? "Completed" : "Assigned"))
                .OrderBy(group => group.Key)
                .Select(group => new AnalyticsCountMetric(group.Key, group.Count()))
                .ToListAsync(cancellationToken);
        }

        var donations = db.DonationRecords.AsNoTracking().AsQueryable();
        if (!isSqlite)
            donations = donations.Where(row => row.RecordedAt >= startOffset && row.RecordedAt < endOffset);
        if (hasLocationFilter)
            donations = donations.Where(row => row.EmergencyRequestId.HasValue
                && row.EmergencyRequest!.GNDivisionId.HasValue
                && districtIds.Contains(row.EmergencyRequest.GNDivision!.DSDivision.DistrictId));
        List<AnalyticsDonationMetric> donationsByKindAndStatus;
        List<AnalyticsMoneyMetric> financialDonationsByCurrency;
        List<DonationSnapshot>? donationSnapshots = null;
        int flaggedDonationsPendingReview;
        if (isSqlite)
        {
            donationSnapshots = await donations.Select(row => new DonationSnapshot(
                row.RecordedAt,
                row.Kind,
                row.Status,
                row.Unit,
                row.Quantity,
                row.IsFlagged,
                row.CampaignId)).ToListAsync(cancellationToken);
            donationSnapshots = donationSnapshots
                .Where(row => IsInRange(row.RecordedAt, startOffset, endOffset)).ToList();
            donationsByKindAndStatus = donationSnapshots
                .GroupBy(row => new { row.Kind, Status = row.Status ?? "RecordedLegacy", row.Unit })
                .OrderBy(group => group.Key.Kind).ThenBy(group => group.Key.Status).ThenBy(group => group.Key.Unit)
                .Select(group => new AnalyticsDonationMetric(
                    group.Key.Kind, group.Key.Status, group.Key.Unit, group.Count(),
                    group.Sum(row => row.Quantity), group.Count(row => row.IsFlagged == true)))
                .ToList();
            flaggedDonationsPendingReview = donationSnapshots.Count(
                row => row.IsFlagged == true && row.Status == "PendingReview");
            financialDonationsByCurrency = donationSnapshots
                .Where(row => row.Kind == "Monetary" && row.Status == "Received")
                .GroupBy(row => row.Unit)
                .OrderBy(group => group.Key)
                .Select(group => new AnalyticsMoneyMetric(group.Key, group.Count(), group.Sum(row => row.Quantity)))
                .ToList();
        }
        else
        {
            donationsByKindAndStatus = await donations
                .GroupBy(row => new { row.Kind, Status = row.Status ?? "RecordedLegacy", row.Unit })
                .OrderBy(group => group.Key.Kind).ThenBy(group => group.Key.Status).ThenBy(group => group.Key.Unit)
                .Select(group => new AnalyticsDonationMetric(
                    group.Key.Kind,
                    group.Key.Status,
                    group.Key.Unit,
                    group.Count(),
                    group.Sum(row => row.Quantity),
                    group.Count(row => row.IsFlagged == true)))
                .ToListAsync(cancellationToken);
            flaggedDonationsPendingReview = await donations
                .CountAsync(row => row.IsFlagged == true && row.Status == "PendingReview", cancellationToken);
            financialDonationsByCurrency = await donations
                .Where(row => row.Kind == "Monetary" && row.Status == "Received")
                .GroupBy(row => row.Unit)
                .OrderBy(group => group.Key)
                .Select(group => new AnalyticsMoneyMetric(group.Key, group.Count(), group.Sum(row => row.Quantity)))
                .ToListAsync(cancellationToken);
        }

        var donationMovements = db.DonationMovements.AsNoTracking().AsQueryable();
        if (!isSqlite)
            donationMovements = donationMovements.Where(row => row.RecordedAt >= startOffset && row.RecordedAt < endOffset);
        if (hasLocationFilter)
        {
            donationMovements = donationMovements.Where(row =>
                (row.EmergencyRequestId.HasValue && row.EmergencyRequest!.GNDivisionId.HasValue
                    && districtIds.Contains(row.EmergencyRequest.GNDivision!.DSDivision.DistrictId))
                || (row.DonationRecord.EmergencyRequestId.HasValue
                    && row.DonationRecord.EmergencyRequest!.GNDivisionId.HasValue
                    && districtIds.Contains(row.DonationRecord.EmergencyRequest.GNDivision!.DSDivision.DistrictId)));
        }
        List<DonationMovementSnapshot>? donationMovementSnapshots = null;
        List<AnalyticsDonationMovementMetric> donationMovementMetrics;
        if (isSqlite)
        {
            donationMovementSnapshots = await donationMovements.Select(row => new DonationMovementSnapshot(
                row.RecordedAt,
                row.Kind,
                row.DonationRecord.Unit,
                row.Quantity,
                row.DonationRecord.CampaignId)).ToListAsync(cancellationToken);
            donationMovementSnapshots = donationMovementSnapshots
                .Where(row => IsInRange(row.RecordedAt, startOffset, endOffset)).ToList();
            donationMovementMetrics = donationMovementSnapshots
                .GroupBy(row => new { row.Kind, row.Unit })
                .OrderBy(group => group.Key.Kind).ThenBy(group => group.Key.Unit)
                .Select(group => new AnalyticsDonationMovementMetric(
                    group.Key.Kind, group.Key.Unit, group.Count(), group.Sum(row => row.Quantity)))
                .ToList();
        }
        else
        {
            donationMovementMetrics = await donationMovements
                .GroupBy(row => new { row.Kind, row.DonationRecord.Unit })
                .OrderBy(group => group.Key.Kind).ThenBy(group => group.Key.Unit)
                .Select(group => new AnalyticsDonationMovementMetric(
                    group.Key.Kind, group.Key.Unit, group.Count(), group.Sum(row => row.Quantity)))
                .ToListAsync(cancellationToken);
        }

        var expenditures = db.DonationExpenditures.AsNoTracking().AsQueryable();
        if (!isSqlite)
            expenditures = expenditures.Where(row => row.RecordedAt >= startOffset && row.RecordedAt < endOffset);
        if (hasLocationFilter)
            expenditures = expenditures.Where(row => row.EmergencyRequestId.HasValue
                && row.EmergencyRequest!.GNDivisionId.HasValue
                && districtIds.Contains(row.EmergencyRequest.GNDivision!.DSDivision.DistrictId));
        List<AnalyticsExpenditureMetric> expendituresByStatus;
        if (isSqlite)
        {
            var expenditureSnapshots = await expenditures.Select(row => new
            {
                row.RecordedAt,
                row.Status,
                row.Currency,
                row.Amount
            }).ToListAsync(cancellationToken);
            expendituresByStatus = expenditureSnapshots
                .Where(row => IsInRange(row.RecordedAt, startOffset, endOffset))
                .GroupBy(row => new { row.Status, row.Currency })
                .OrderBy(group => group.Key.Status).ThenBy(group => group.Key.Currency)
                .Select(group => new AnalyticsExpenditureMetric(
                    group.Key.Status, group.Key.Currency, group.Count(), group.Sum(row => row.Amount)))
                .ToList();
        }
        else
        {
            expendituresByStatus = await expenditures
                .GroupBy(row => new { row.Status, row.Currency })
                .OrderBy(group => group.Key.Status).ThenBy(group => group.Key.Currency)
                .Select(group => new AnalyticsExpenditureMetric(
                    group.Key.Status, group.Key.Currency, group.Count(), group.Sum(row => row.Amount)))
                .ToListAsync(cancellationToken);
        }

        var campaigns = db.DonationCampaigns.AsNoTracking().AsQueryable();
        if (!isSqlite)
            campaigns = campaigns.Where(row => row.StartsAt < endOffset && row.EndsAt >= startOffset);
        if (hasLocationFilter)
        {
            campaigns = campaigns.Where(campaign => db.DonationRecords.Any(donation =>
                donation.CampaignId == campaign.Id
                && donation.EmergencyRequestId.HasValue
                && donation.EmergencyRequest!.GNDivisionId.HasValue
                && districtIds.Contains(donation.EmergencyRequest.GNDivision!.DSDivision.DistrictId)));
        }
        var campaignCandidates = await campaigns
            .Select(row => new
            {
                row.Id, row.Name, row.Kind, row.Status, row.TargetAmount, row.TargetUnit,
                row.StartsAt, row.EndsAt
            }).ToListAsync(cancellationToken);
        var campaignRows = campaignCandidates
            .Where(row => !isSqlite || row.StartsAt < endOffset && row.EndsAt >= startOffset)
            .OrderBy(row => row.Name)
            .Select(row => new { row.Id, row.Name, row.Kind, row.Status, row.TargetAmount, row.TargetUnit })
            .ToList();
        var campaignIds = campaignRows.Select(row => row.Id).ToArray();
        var financialCampaignProgress = campaignIds.Length == 0
            ? new Dictionary<int, decimal>()
            : isSqlite
                ? donationSnapshots!.Where(row => row.CampaignId.HasValue
                        && campaignIds.Contains(row.CampaignId.Value)
                        && row.Kind == "Monetary" && row.Status == "Received")
                    .GroupBy(row => row.CampaignId!.Value)
                    .ToDictionary(group => group.Key, group => group.Sum(row => row.Quantity))
                : await donations.Where(row => row.CampaignId.HasValue
                        && campaignIds.Contains(row.CampaignId.Value)
                        && row.Kind == "Monetary" && row.Status == "Received")
                    .GroupBy(row => row.CampaignId!.Value)
                    .Select(group => new { CampaignId = group.Key, Amount = group.Sum(row => row.Quantity) })
                    .ToDictionaryAsync(row => row.CampaignId, row => row.Amount, cancellationToken);
        var materialCampaignProgress = campaignIds.Length == 0
            ? new Dictionary<int, decimal>()
            : isSqlite
                ? donationMovementSnapshots!.Where(row => row.Kind == "Collected"
                        && row.CampaignId.HasValue && campaignIds.Contains(row.CampaignId.Value))
                    .GroupBy(row => row.CampaignId!.Value)
                    .ToDictionary(group => group.Key, group => group.Sum(row => row.Quantity))
                : await donationMovements.Where(row => row.Kind == "Collected"
                        && row.DonationRecord.CampaignId.HasValue
                        && campaignIds.Contains(row.DonationRecord.CampaignId.Value))
                    .GroupBy(row => row.DonationRecord.CampaignId!.Value)
                    .Select(group => new { CampaignId = group.Key, Amount = group.Sum(row => row.Quantity) })
                    .ToDictionaryAsync(row => row.CampaignId, row => row.Amount, cancellationToken);
        var campaignProgress = campaignRows.Select(row =>
        {
            var progress = row.Kind == "Monetary"
                ? financialCampaignProgress.GetValueOrDefault(row.Id)
                : materialCampaignProgress.GetValueOrDefault(row.Id);
            return new AnalyticsCampaignMetric(
                row.Name,
                row.Kind,
                row.Status,
                row.TargetAmount,
                progress,
                row.TargetUnit,
                Math.Min(100, (double)(progress / row.TargetAmount * 100)));
        }).ToArray();

        var recommendations = db.TriageRecommendations.AsNoTracking().AsQueryable();
        if (!isSqlite)
            recommendations = recommendations.Where(row => row.CreatedAt >= startOffset && row.CreatedAt < endOffset);
        if (hasLocationFilter)
            recommendations = recommendations.Where(row => row.EmergencyRequest.GNDivisionId.HasValue
                && districtIds.Contains(row.EmergencyRequest.GNDivision!.DSDivision.DistrictId));
        List<AnalyticsCountMetric> recommendationsByState;
        if (isSqlite)
        {
            var recommendationSnapshots = await recommendations
                .Select(row => new { row.CreatedAt, row.State }).ToListAsync(cancellationToken);
            recommendationsByState = recommendationSnapshots
                .Where(row => IsInRange(row.CreatedAt, startOffset, endOffset))
                .GroupBy(row => row.State).OrderBy(group => group.Key)
                .Select(group => new AnalyticsCountMetric(group.Key, group.Count())).ToList();
        }
        else
        {
            recommendationsByState = await recommendations
                .GroupBy(row => row.State)
                .OrderBy(group => group.Key)
                .Select(group => new AnalyticsCountMetric(group.Key, group.Count()))
                .ToListAsync(cancellationToken);
        }

        var reviews = db.Set<TriageReview>().AsNoTracking().AsQueryable();
        if (!isSqlite)
            reviews = reviews.Where(row => row.ReviewedAt >= startOffset && row.ReviewedAt < endOffset);
        if (hasLocationFilter)
        {
            var recommendationIdsInLocation = db.TriageRecommendations.AsNoTracking()
                .Where(row => row.EmergencyRequest.GNDivisionId.HasValue
                    && districtIds.Contains(row.EmergencyRequest.GNDivision!.DSDivision.DistrictId))
                .Select(row => row.Id);
            reviews = reviews.Where(row => recommendationIdsInLocation.Contains(row.TriageRecommendationId));
        }
        List<AnalyticsCountMetric> recommendationReviews;
        if (isSqlite)
        {
            var reviewSnapshots = await reviews
                .Select(row => new { row.ReviewedAt, row.Action }).ToListAsync(cancellationToken);
            recommendationReviews = reviewSnapshots
                .Where(row => IsInRange(row.ReviewedAt, startOffset, endOffset))
                .GroupBy(row => row.Action).OrderBy(group => group.Key)
                .Select(group => new AnalyticsCountMetric(group.Key, group.Count())).ToList();
        }
        else
        {
            recommendationReviews = await reviews
                .GroupBy(row => row.Action)
                .OrderBy(group => group.Key)
                .Select(group => new AnalyticsCountMetric(group.Key, group.Count()))
                .ToListAsync(cancellationToken);
        }

        var recommendationCount = recommendationsByState.Sum(row => row.Count);
        var pendingRecommendations = recommendationsByState
            .Where(row => row.Label is "Pending" or "Deferred").Sum(row => row.Count);
        var humanApprovedRecommendations = recommendationReviews
            .Where(row => row.Label is "Approve" or "Override").Sum(row => row.Count);
        var humanRecommendationDecisions = recommendationReviews
            .Where(row => row.Label is "Approve" or "Override" or "Reject").Sum(row => row.Count);

        // AI governance: how often a human replaced the AI priority with a different one.
        var aiOverrides = recommendationReviews.Where(row => row.Label == "Override").Sum(row => row.Count);
        double? aiOverrideRate = humanRecommendationDecisions == 0 ? null
            : Math.Round(aiOverrides * 100.0 / humanRecommendationDecisions, 1);

        // Responsiveness: time from request submission to the first final human triage decision.
        var decisionTimes = await reviews
            .Where(row => row.Action == "Approve" || row.Action == "Override" || row.Action == "Reject")
            .Join(db.TriageRecommendations.AsNoTracking(), review => review.TriageRecommendationId,
                recommendation => recommendation.Id,
                (review, recommendation) => new
                {
                    review.ReviewedAt,
                    recommendation.EmergencyRequestId,
                    recommendation.EmergencyRequest.RequestedAt
                })
            .ToListAsync(cancellationToken);
        var responseHours = decisionTimes
            .Where(row => IsInRange(row.ReviewedAt, startOffset, endOffset))
            .GroupBy(row => row.EmergencyRequestId)
            .Select(group =>
            {
                var requestedAt = new DateTimeOffset(DateTime.SpecifyKind(group.First().RequestedAt, DateTimeKind.Utc));
                return (group.Min(row => row.ReviewedAt) - requestedAt).TotalHours;
            })
            .Where(hours => hours >= 0)
            .ToList();
        double? averageResponseHours = responseHours.Count == 0 ? null : Math.Round(responseHours.Average(), 1);

        var kpis = new OperationsAnalyticsKpis(
            reportTotals?.Count ?? 0,
            reportTotals?.Critical ?? 0,
            reportTotals?.Pending ?? 0,
            reportTotals?.AffectedPeople ?? 0,
            requestTotals?.Count ?? 0,
            requestTotals?.Open ?? 0,
            requestTotals?.CriticalOpen ?? 0,
            inventoryByResource.Count(row => row.AvailableQuantity > 0),
            inventoryByResource.Count(row => row.ShortageQuantity > 0),
            allocationStatusRows.Sum(row => row.Count),
            shelterTotals?.Count ?? 0,
            shelterTotals?.Capacity ?? 0,
            shelterTotals?.Occupied ?? 0,
            (shelterTotals?.Capacity ?? 0) - (shelterTotals?.Occupied ?? 0),
            volunteerCount,
            availableVolunteers,
            assignmentRows.Sum(row => row.Count),
            assignmentRows.Where(row => row.Label == "Completed").Sum(row => row.Count),
            campaignProgress.Length,
            campaignProgress.Count(row => row.Status == "Active"),
            flaggedDonationsPendingReview,
            expendituresByStatus.Where(row => row.Status == "PendingApproval").Sum(row => row.Count),
            recommendationCount,
            pendingRecommendations,
            humanApprovedRecommendations,
            humanRecommendationDecisions,
            aiOverrides,
            aiOverrideRate,
            averageResponseHours);

        return new OperationsAnalyticsResponse(
            new OperationsAnalyticsFilters(filter.From, filter.To, filter.ProvinceId, filter.DistrictId, filter.ReportStatus),
            kpis,
            reportsByType,
            reportsBySeverity,
            reportsByStatus,
            reportsByDate,
            requestsByStatus,
            requestsByDate,
            requestsByDistrict,
            inventoryByResource,
            allocationsByStatus,
            sheltersByDistrict,
            volunteersByAvailability,
            assignmentRows,
            campaignProgress,
            donationsByKindAndStatus,
            donationMovementMetrics,
            financialDonationsByCurrency,
            expendituresByStatus,
            recommendationsByState,
            recommendationReviews);
    }

    private static IReadOnlyList<AnalyticsInventoryMetric> BuildInventoryAnalytics(
        IReadOnlyList<InventorySource> inventoryRows,
        IReadOnlyList<DemandSource> demandRows,
        IReadOnlyList<AllocationSource> allocationRows)
    {
        var resources = new Dictionary<(string Type, string Unit), InventoryAccumulator>();

        InventoryAccumulator Get(string type, string unit)
        {
            var key = (type.Trim().ToUpperInvariant(), unit.Trim().ToUpperInvariant());
            if (!resources.TryGetValue(key, out var item))
            {
                item = new InventoryAccumulator(type, unit);
                resources.Add(key, item);
            }
            return item;
        }

        foreach (var row in inventoryRows)
            Get(row.ResourceType, row.Unit).Available += row.Quantity;
        foreach (var row in demandRows)
            Get(row.RequestType, row.UnitOfMeasure).Requested += row.Quantity;
        foreach (var row in allocationRows)
            Get(row.Type, row.Unit).Allocated += row.Quantity;

        return resources.Values.OrderBy(row => row.Type).ThenBy(row => row.Unit)
            .Select(row =>
            {
                var outstanding = Math.Max(0m, row.Requested - row.Allocated);
                return new AnalyticsInventoryMetric(
                    row.Type,
                    row.Unit,
                    row.Available,
                    outstanding,
                    row.Allocated,
                    Math.Max(0m, outstanding - row.Available));
            }).ToArray();
    }

    private static bool IsInRange(DateTimeOffset value, DateTimeOffset start, DateTimeOffset end) =>
        value >= start && value < end;

    private sealed class InventoryAccumulator(string type, string unit)
    {
        public string Type { get; } = type;
        public string Unit { get; } = unit;
        public decimal Available { get; set; }
        public decimal Requested { get; set; }
        public decimal Allocated { get; set; }
    }

    private sealed record InventorySource(string ResourceType, string Unit, decimal Quantity);
    private sealed record DemandSource(string RequestType, string UnitOfMeasure, decimal Quantity);
    private sealed record AllocationSource(string Type, string Unit, decimal Quantity);
    private sealed record DonationSnapshot(
        DateTimeOffset RecordedAt,
        string Kind,
        string? Status,
        string Unit,
        decimal Quantity,
        bool? IsFlagged,
        int? CampaignId);
    private sealed record DonationMovementSnapshot(
        DateTimeOffset RecordedAt,
        string Kind,
        string Unit,
        decimal Quantity,
        int? CampaignId);
}
