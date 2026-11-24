using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.RegularExpressions;
using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Models;
using HumanitarianCrisis.Api.Operations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianCrisis.Api.Controllers;

[ApiController]
[Authorize(Roles = OperationsAccess.Staff)]
[Route("api/triage")]
public sealed class TriageController(ApplicationDbContext db) : ControllerBase
{
    [HttpGet("{requestId:int}/possible-duplicates")]
    public async Task<IActionResult> PossibleDuplicates(int requestId, CancellationToken cancellationToken)
    {
        var request = await db.EmergencyRequests.AsNoTracking()
            .SingleOrDefaultAsync(row => row.Id == requestId, cancellationToken);
        if (request is null) return NotFound();

        var cutoff = request.RequestedAt.AddDays(-7);
        var candidates = await db.EmergencyRequests.AsNoTracking()
            .Where(row => row.Id != request.Id && row.CrisisReportId == request.CrisisReportId
                && row.RequestType == request.RequestType && row.GNDivisionId == request.GNDivisionId
                && row.UnitOfMeasure == request.UnitOfMeasure && row.QuantityRequested == request.QuantityRequested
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
            return shared >= 4 && shared * 5 >= (words.Count + other.Count - shared) * 4;
        }).Take(5));
    }

    private static HashSet<string> Words(string description) =>
        Regex.Matches(description.Normalize().ToUpperInvariant(), @"[\p{L}\p{M}\p{N}]+")
            .Select(match => match.Value).ToHashSet(StringComparer.Ordinal);

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        var cases = await db.TriageRecommendations.AsNoTracking().Include(row => row.Reviews)
            .OrderByDescending(row => row.CreatedAt).Take(100)
            .ToListAsync(cancellationToken);
        return Ok(cases.Select(ToResponse));
    }

    [HttpPost("{requestId:int}")]
    public async Task<IActionResult> Generate(int requestId, CancellationToken cancellationToken)
    {
        var request = await db.EmergencyRequests.Include(row => row.CrisisReport)
            .SingleOrDefaultAsync(row => row.Id == requestId, cancellationToken);
        if (request is null) return NotFound();
        if (request.Status != "Pending")
            return Conflict(new { message = "Only a pending assistance request can be assessed." });

        var assessment = TriageRules.Assess(request.RequestType, request.Description, request.CrisisReport.AffectedPeople);
        var recommendation = new TriageRecommendation
        {
            EmergencyRequestId = request.Id,
            Priority = assessment.Priority,
            Score = assessment.Score,
            Confidence = assessment.Confidence,
            ReasonsJson = JsonSerializer.Serialize(assessment.Reasons),
            Method = assessment.Method,
            CreatedAt = DateTimeOffset.UtcNow,
            GeneratedBy = User.ActorId()
        };
        db.TriageRecommendations.Add(recommendation);
        db.Entry(request).Property(row => row.Status).IsModified = true;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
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
    public async Task<IActionResult> Review(int id, ReviewInput input, CancellationToken cancellationToken)
    {
        var note = input.Note?.Trim() ?? "";
        if ((input.Action is "Override" or "Reject") && note.Length == 0)
            return BadRequest(new { message = "An override or rejection requires a reason." });
        if (input.Action == "Override" && input.Priority is null)
            return BadRequest(new { message = "Choose the replacement priority." });

        var recommendation = await db.TriageRecommendations.Include(row => row.Reviews)
            .Include(row => row.EmergencyRequest).SingleOrDefaultAsync(row => row.Id == id, cancellationToken);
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
        db.Entry(recommendation).Property(row => row.State).IsModified = true;
        recommendation.Reviews.Add(new TriageReview
        {
            Action = input.Action,
            Priority = priority,
            Note = note,
            ActorId = User.ActorId(),
            ReviewedAt = DateTimeOffset.UtcNow
        });
        if (priority is not null)
        {
            recommendation.EmergencyRequest.Priority = priority;
            recommendation.EmergencyRequest.Status = "Approved";
            CaseNotices.Add(db, recommendation.EmergencyRequest, "A coordinator approved your assistance request.");
        }
        else if (input.Action == "Reject")
        {
            CaseNotices.Add(db, recommendation.EmergencyRequest, "A coordinator declined the automated recommendation for your assistance request.");
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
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

    public sealed record ReviewInput(
        [Required, RegularExpression("^(Approve|Override|Reject|Defer)$")] string Action,
        [RegularExpression("^(Low|Medium|High|Critical)$")] string? Priority,
        [StringLength(500)] string? Note);
}
