using System.Text.Json;
using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Events;
using HumanitarianCrisis.Api.Operations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianCrisis.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/emergency-requests")]
public sealed class RequestTimelineController(ApplicationDbContext db) : ControllerBase
{
    [HttpGet("{id:int}/timeline")]
    public async Task<IActionResult> Get(int id, CancellationToken cancellationToken)
    {
        var staff = User.InAnyRole(OperationsAccess.CaseReaders);
        var owner = User.ActorId();
        var request = await db.EmergencyRequests.AsNoTracking()
            .Where(row => row.Id == id && (staff || row.RequesterUserId == owner))
            .Select(row => new { row.Id, row.Status, row.RequestedAt, row.RequesterUserId, row.MergedIntoRequestId })
            .SingleOrDefaultAsync(cancellationToken);
        if (request is null) return NotFound();

        var events = new List<TimelineEvent>
        {
            new($"request:{id}", "Submitted",
                new DateTimeOffset(DateTime.SpecifyKind(request.RequestedAt, DateTimeKind.Utc)),
                null, staff ? request.RequesterUserId : null)
        };
        var assessments = await db.TriageRecommendations.AsNoTracking()
            .Where(row => row.EmergencyRequestId == id).Include(row => row.Reviews)
            .ToListAsync(cancellationToken);
        foreach (var assessment in assessments)
        {
            events.Add(new($"assessment:{assessment.Id}", "Assessed", assessment.CreatedAt,
                null, staff ? assessment.GeneratedBy : null));
            foreach (var review in assessment.Reviews)
                events.Add(new($"review:{review.Id}", $"Review{review.Action}", review.ReviewedAt,
                    staff ? review.Note : null, staff ? review.ActorId : null));
        }

        var workflow = await db.CaseWorkflowEvents.AsNoTracking()
            .Where(row => row.EmergencyRequestId == id).ToListAsync(cancellationToken);
        foreach (var update in workflow)
            events.Add(new($"workflow:{update.Id}", update.Action, update.OccurredAt,
                staff ? update.Note : null, staff ? update.ActorId : null, update.RelatedRequestId));

        var evidence = await db.RequestEvidence.AsNoTracking().Where(row => row.EmergencyRequestId == id)
            .Select(row => new { row.Id, row.FileName, row.UploadedAt, row.UploadedBy }).ToListAsync(cancellationToken);
        foreach (var file in evidence)
            events.Add(new($"evidence:{file.Id}", "EvidenceUploaded", file.UploadedAt,
                file.FileName, staff ? file.UploadedBy : null));

        // Outbox timestamps record when a business update was committed, rather
        // than when its notification happened to be delivered.
        var notices = await db.OutboxEvents.AsNoTracking()
            .Where(row => row.EmergencyRequestId == id && row.EventType == CaseNoticeEvent.EventType)
            .OrderBy(row => row.Id)
            .Select(row => new { row.Id, row.PayloadJson, row.OccurredAt })
            .ToListAsync(cancellationToken);
        var incomplete = false;
        foreach (var notice in notices)
        {
            try
            {
                var payload = JsonSerializer.Deserialize<CaseNoticeEvent>(notice.PayloadJson);
                if (payload is null || payload.EmergencyRequestId != id
                    || payload.UserId != request.RequesterUserId)
                {
                    incomplete = true;
                    continue;
                }
                events.Add(new($"notice:{notice.Id}", "CaseUpdate", notice.OccurredAt, payload.Message, null));
            }
            catch (JsonException)
            {
                incomplete = true;
            }
        }

        return Ok(new
        {
            requestId = id,
            currentStatus = request.Status,
            request.MergedIntoRequestId,
            incomplete,
            events = events.OrderBy(row => row.OccurredAt).ThenBy(row => row.Id).ToArray()
        });
    }

    private sealed record TimelineEvent(
        string Id, string Kind, DateTimeOffset OccurredAt, string? Detail, string? ActorId, int? RelatedRequestId = null);
}
