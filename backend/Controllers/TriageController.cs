using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.RegularExpressions;
using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Models;
using HumanitarianCrisis.Api.Operations;
using HumanitarianCrisis.Api.Operations.Triage;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianCrisis.Api.Controllers;

[ApiController]
[Authorize(Roles = OperationsAccess.Cases)]
[Route("api/triage")]
public sealed class TriageController(
    ApplicationDbContext db,
    ITriageRepository triage,
    ITriageStrategyFactory strategies,
    ILogger<TriageController> logger) : ControllerBase
{
    [HttpGet("{requestId:int}/recommendations")]
    public async Task<IActionResult> Recommendations(int requestId, CancellationToken cancellationToken)
    {
        var request = await db.EmergencyRequests.AsNoTracking()
            .Include(row => row.CrisisReport)
            .Include(row => row.GNDivision)
                .ThenInclude(row => row!.DSDivision)
                    .ThenInclude(row => row.District)
            .SingleOrDefaultAsync(row => row.Id == requestId, cancellationToken);
        if (request is null) return NotFound();
        if (request.Status is "Fulfilled" or "Cancelled")
            return Conflict(new { message = "Recommendations are available only for open requests." });

        var gn = request.GNDivision;
        var district = gn?.DSDivision.District;
        var location = new OperationalRecommendationEngine.LocationContext(
            gn?.Id, district?.Id, gn?.NameEnglish, gn?.NameSinhala, gn?.NameTamil,
            district?.NameEnglish, district?.NameSinhala, district?.NameTamil, request.CrisisReport.Location);

        var allocated = await db.ResourceAllocations.AsNoTracking()
            .Where(row => row.EmergencyRequestId == request.Id
                && row.Status != "Cancelled" && row.Status != "Rejected")
            .SumAsync(row => (decimal?)row.QuantityAllocated, cancellationToken) ?? 0m;
        var resources = await db.ResourceInventories.AsNoTracking()
            .Where(row => row.ResourceType.IsActive && row.QuantityAvailable > 0
                && row.ResourceType.UnitOfMeasure.ToLower() == request.UnitOfMeasure.Trim().ToLower())
            .OrderByDescending(row => row.LastUpdatedAt)
            .Select(row => new
            {
                row.Id,
                row.ResourceType.Code,
                row.ResourceType.NameEnglish,
                row.ResourceType.NameSinhala,
                row.ResourceType.NameTamil,
                row.ResourceType.UnitOfMeasure,
                row.QuantityAvailable,
                row.StorageLocation,
                GnDivisionId = row.GNDivisionId,
                GnEnglish = row.GNDivision == null ? null : row.GNDivision.NameEnglish,
                GnSinhala = row.GNDivision == null ? null : row.GNDivision.NameSinhala,
                GnTamil = row.GNDivision == null ? null : row.GNDivision.NameTamil,
                DistrictId = row.GNDivision == null ? (int?)null : row.GNDivision.DSDivision.DistrictId,
                DistrictEnglish = row.GNDivision == null ? null : row.GNDivision.DSDivision.District.NameEnglish,
                DistrictSinhala = row.GNDivision == null ? null : row.GNDivision.DSDivision.District.NameSinhala,
                DistrictTamil = row.GNDivision == null ? null : row.GNDivision.DSDivision.District.NameTamil
            })
            .ToListAsync(cancellationToken);
        var resourceSuggestions = OperationalRecommendationEngine.MatchResources(
            request.RequestType, request.UnitOfMeasure, Math.Max(0, request.QuantityRequested - allocated), location,
            resources.Select(row => new OperationalRecommendationEngine.ResourceCandidate(
                row.Id, row.Code, row.NameEnglish, row.NameSinhala, row.NameTamil, row.UnitOfMeasure,
                row.QuantityAvailable, row.StorageLocation,
                new OperationalRecommendationEngine.LocationCoverage(row.GnDivisionId, row.DistrictId,
                    row.GnEnglish, row.GnSinhala, row.GnTamil,
                    row.DistrictEnglish, row.DistrictSinhala, row.DistrictTamil))));

        var placed = await db.ShelterPlacements.AsNoTracking()
            .Where(row => row.EmergencyRequestId == request.Id && row.ReleasedAt == null)
            .SumAsync(row => (int?)row.People, cancellationToken) ?? 0;
        var shelters = await db.Shelters.AsNoTracking()
            .Where(row => row.Capacity > row.Occupied)
            .OrderByDescending(row => row.Capacity - row.Occupied)
            .Select(row => new { row.Id, row.Name, row.District, row.Address, row.Accessibility, row.Capacity, row.Occupied })
            .ToListAsync(cancellationToken);
        var shelterSuggestions = OperationalRecommendationEngine.MatchShelters(
            request.RequestType, request.Description,
            Math.Max(0, (int)Math.Floor(request.QuantityRequested - placed)), location,
            shelters.Select(row => new OperationalRecommendationEngine.ShelterCandidate(
                row.Id, row.Name, row.District, row.Address, row.Accessibility, row.Capacity, row.Occupied,
                new OperationalRecommendationEngine.LocationCoverage(null, null, null, null, null,
                    row.District, row.District, row.District))));

        var volunteers = await (
            from profile in db.VolunteerProfiles.AsNoTracking()
            join user in db.Users.AsNoTracking() on profile.UserId equals user.Id
            where profile.Available && profile.Verified
                && !db.VolunteerAssignments.Any(assignment =>
                    assignment.VolunteerProfileId == profile.Id
                    && ((assignment.Status == null && assignment.CompletedAt == null)
                        || (assignment.Status != null && assignment.Status != "Declined"
                            && assignment.Status != "Cancelled" && assignment.Status != "Completed")))
            orderby profile.Id
            select new { profile.Id, user.FullName, profile.Skills, profile.District })
            .ToListAsync(cancellationToken);
        var volunteerSuggestions = OperationalRecommendationEngine.MatchVolunteers(
            request.RequestType, location,
            volunteers.Select(row => new OperationalRecommendationEngine.VolunteerCandidate(
                row.Id, row.FullName, row.Skills, row.District, true, true,
                new OperationalRecommendationEngine.LocationCoverage(null, null, null, null, null,
                    row.District, row.District, row.District))));

        return Ok(new
        {
            requestId = request.Id,
            request.Status,
            generatedAt = DateTimeOffset.UtcNow,
            advisoryOnly = true,
            humanApprovalRequired = true,
            resources = resourceSuggestions,
            shelters = shelterSuggestions,
            volunteers = volunteerSuggestions
        });
    }

    [HttpGet("{requestId:int}/possible-duplicates")]
    public async Task<IActionResult> PossibleDuplicates(int requestId, CancellationToken cancellationToken)
    {
        var request = await db.EmergencyRequests.AsNoTracking().Include(row => row.CrisisReport)
            .SingleOrDefaultAsync(row => row.Id == requestId, cancellationToken);
        if (request is null) return NotFound();

        var cutoff = request.RequestedAt.AddDays(-7);
        var candidates = await db.EmergencyRequests.AsNoTracking()
            .Where(row => row.Id != request.Id
                && (row.CrisisReportId == request.CrisisReportId
                    || row.CrisisReport.Location == request.CrisisReport.Location
                    || (request.GNDivisionId.HasValue && row.GNDivisionId == request.GNDivisionId))
                && row.RequestType == request.RequestType
                && row.RequestedAt >= cutoff && row.RequestedAt <= request.RequestedAt
                && row.Status != "Cancelled")
            .OrderByDescending(row => row.RequestedAt).ThenByDescending(row => row.Id)
            .Take(200).Select(row => new { row.Id, row.Description, row.Status })
            .ToListAsync(cancellationToken);

        var words = Words(request.Description);
        if (words.Count < 4) return Ok(Array.Empty<object>());
        return Ok(candidates.Where(row =>
        {
            var other = Words(row.Description);
            var shared = words.Count(other.Contains);
            var union = words.Count + other.Count - shared;
            return shared >= 4 && union > 0 && shared * 10 >= union * 7;
        }).Take(5));
    }

    private static HashSet<string> Words(string description) =>
        Regex.Matches(description.Normalize().ToUpperInvariant(), @"[\p{L}\p{M}\p{N}]+")
            .Select(match => match.Value).ToHashSet(StringComparer.Ordinal);

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        Ok((await triage.ListRecentAsync(100, cancellationToken)).Select(ToResponse));

    [HttpPost("{requestId:int}")]
    public async Task<IActionResult> Generate(int requestId, CancellationToken cancellationToken)
    {
        var request = await triage.FindRequestForAssessmentAsync(requestId, cancellationToken);
        if (request is null) return NotFound();
        if (request.Status != "Pending")
            return Conflict(new { message = "Only a pending assistance request can be assessed." });

        var input = new TriageInput(request.RequestType, request.Description, request.CrisisReport.AffectedPeople);
        TriageResult assessment;
        try
        {
            assessment = await strategies.Create().AssessAsync(input, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // The configured strategy (for example an external AI service) failed. Use the
            // conservative fallback so triage continues; a human still reviews the result.
            logger.LogWarning("Primary triage strategy failed ({ErrorType}); using the fallback strategy.",
                exception.GetType().Name);
            assessment = await strategies.CreateFallback().AssessAsync(input, cancellationToken);
        }

        var recommendation = new TriageRecommendation
        {
            EmergencyRequestId = request.Id,
            Priority = assessment.Priority,
            Score = assessment.Score,
            Confidence = assessment.Confidence,
            // The classification note is advisory: it helps the reviewer spot a mis-categorised request.
            ReasonsJson = JsonSerializer.Serialize(assessment.Reasons
                .Append(RequestClassifier.Explain(request.RequestType, request.Description)).ToArray()),
            Method = assessment.Method,
            CreatedAt = DateTimeOffset.UtcNow,
            GeneratedBy = User.ActorId()
        };
        triage.Add(recommendation, request);
        try
        {
            await triage.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict(new { message = "The request was updated while it was being assessed. Refresh the queue." });
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 or 547 })
        {
            return Conflict(new { message = "This request already has an assessment or was removed. Refresh the queue." });
        }
        return StatusCode(StatusCodes.Status201Created, ToResponse(recommendation));
    }

    [HttpPost("{id:int}/reviews")]
    public async Task<IActionResult> Review(int id, TriageReviewInput input, CancellationToken cancellationToken)
    {
        var note = input.Note?.Trim() ?? "";
        if ((input.Action is "Override" or "Reject") && note.Length == 0)
            return BadRequest(new { message = "An override or rejection requires a reason." });
        if (input.Action == "Override" && input.Priority is null)
            return BadRequest(new { message = "Choose the replacement priority." });

        var recommendation = await triage.FindForReviewAsync(id, cancellationToken);
        if (recommendation is null) return NotFound();
        if (recommendation.State is not ("Pending" or "Deferred"))
            return Conflict(new { message = "A final decision has already been recorded." });

        var priority = input.Action == "Approve" ? recommendation.Priority
            : input.Action == "Override" ? input.Priority : null;
        recommendation.State = input.Action switch
        {
            "Approve" or "Override" => "Approved",
            "Reject" => "Rejected",
            _ => "Deferred"
        };
        triage.MarkReviewed(recommendation);
        recommendation.Reviews.Add(new TriageReview
        {
            Action = input.Action,
            Priority = priority,
            Note = note,
            ActorId = User.ActorId(),
            ReviewedAt = DateTimeOffset.UtcNow
        });
        // A recommendation receives at most one final decision, so this key identifies the event.
        var decisionKey = $"triage-decision:{recommendation.Id}";
        if (priority is not null)
        {
            recommendation.EmergencyRequest.Priority = priority;
            recommendation.EmergencyRequest.Status = "Approved";
            triage.RaiseCaseNotice(recommendation.EmergencyRequest, "A coordinator approved your assistance request.", decisionKey);
        }
        else if (input.Action == "Reject")
        {
            triage.RaiseCaseNotice(recommendation.EmergencyRequest,
                "A coordinator declined the automated recommendation for your assistance request.", decisionKey);
        }

        try
        {
            await triage.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict(new { message = "Another reviewer changed this case. Refresh the queue." });
        }
        return Ok(ToResponse(recommendation));
    }

    private static object ToResponse(TriageRecommendation row) => new
    {
        row.Id,
        row.EmergencyRequestId,
        row.Priority,
        row.Score,
        row.Confidence,
        reasons = JsonSerializer.Deserialize<string[]>(row.ReasonsJson),
        row.Method,
        row.CreatedAt,
        row.GeneratedBy,
        row.State,
        reviews = row.Reviews.OrderBy(review => review.ReviewedAt).ThenBy(review => review.Id)
            .Select(review => new { review.Action, review.Priority, review.Note, review.ActorId, review.ReviewedAt })
    };

    public sealed record TriageReviewInput(
        [Required, RegularExpression("^(Approve|Override|Reject|Defer)$")] string Action,
        [RegularExpression("^(Low|Medium|High|Critical)$")] string? Priority,
        [StringLength(500)] string? Note);
}
