using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Models;
using HumanitarianCrisis.Api.Operations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianCrisis.Api.Controllers;

/// <summary>
/// Case coordination on an assistance request: escalation, merging duplicates (without deleting
/// them), the full decision timeline and supporting evidence.
/// </summary>
[ApiController]
[Authorize]
[Route("api/emergency-requests/{id:int}")]
public sealed partial class CaseCoordinationController(ApplicationDbContext db, TimeProvider clock) : ControllerBase
{
    public const long MaxEvidenceBytes = 5 * 1024 * 1024;
    public const int MaxEvidencePerRequest = 5;
    private static readonly string[] PriorityOrder = ["Low", "Medium", "High", "Critical"];

    [HttpPost("escalate")]
    [Authorize(Roles = OperationsAccess.Cases)]
    [EndpointSummary("Escalate a request for urgent attention (raises priority to at least High)")]
    public async Task<IActionResult> Escalate(int id, EscalationInput input, CancellationToken ct)
    {
        var request = await db.EmergencyRequests.SingleOrDefaultAsync(row => row.Id == id, ct);
        if (request is null) return NotFound();
        if (request.Status is "Fulfilled" or "Cancelled")
            return Conflict(new { message = "A closed request cannot be escalated." });
        if (request.IsEscalated) return Conflict(new { message = "This request is already escalated." });

        request.IsEscalated = true;
        request.EscalatedAt = clock.GetUtcNow();
        request.EscalationReason = input.Reason.Trim();
        if (Array.IndexOf(PriorityOrder, request.Priority) < Array.IndexOf(PriorityOrder, "High")) request.Priority = "High";
        CaseNotices.Add(db, request, "A case manager escalated your assistance request for urgent attention.");
        return await SaveAsync(() => Ok(Summary(request)), ct);
    }

    [HttpDelete("escalation")]
    [Authorize(Roles = OperationsAccess.Cases)]
    [EndpointSummary("Clear an escalation once the urgent issue is handled")]
    public async Task<IActionResult> ClearEscalation(int id, CancellationToken ct)
    {
        var request = await db.EmergencyRequests.SingleOrDefaultAsync(row => row.Id == id, ct);
        if (request is null) return NotFound();
        if (!request.IsEscalated) return NoContent();
        request.IsEscalated = false;
        return await SaveAsync(() => NoContent(), ct);
    }

    [HttpPost("merge")]
    [Authorize(Roles = OperationsAccess.Cases)]
    [EndpointSummary("Combine this duplicate request into a matching request; the duplicate is kept and cancelled")]
    public async Task<IActionResult> Merge(int id, MergeInput input, CancellationToken ct)
    {
        if (input.IntoRequestId == id) return BadRequest(new { message = "Choose a different request to merge into." });
        var source = await db.EmergencyRequests.SingleOrDefaultAsync(row => row.Id == id, ct);
        var target = await db.EmergencyRequests.SingleOrDefaultAsync(row => row.Id == input.IntoRequestId, ct);
        if (source is null || target is null) return NotFound();
        if (source.Status is "Fulfilled" or "Cancelled" || source.MergedIntoRequestId is not null)
            return Conflict(new { message = "Only an open request can be merged." });
        if (target.Status == "Cancelled" || target.MergedIntoRequestId is not null)
            return Conflict(new { message = "The surviving request must be open and not merged itself." });
        if (source.CrisisReportId != target.CrisisReportId || source.RequestType != target.RequestType)
            return Conflict(new { message = "Only requests for the same crisis and type of need can be merged." });
        var activeAllocations = await db.ResourceAllocations.AnyAsync(row => row.EmergencyRequestId == id
            && row.Status != "Cancelled" && row.Status != "Rejected", ct);
        var activePlacements = await db.ShelterPlacements.AnyAsync(row => row.EmergencyRequestId == id && row.ReleasedAt == null, ct);
        if (activeAllocations || activePlacements)
            return Conflict(new { message = "Cancel or release this request's allocations and placements before merging." });

        source.Status = "Cancelled";
        source.MergedIntoRequestId = target.Id;
        if (Array.IndexOf(PriorityOrder, source.Priority) > Array.IndexOf(PriorityOrder, target.Priority))
            target.Priority = source.Priority;
        if (source.IsEscalated && !target.IsEscalated)
        {
            target.IsEscalated = true;
            target.EscalatedAt = clock.GetUtcNow();
            target.EscalationReason = source.EscalationReason;
        }
        source.IsEscalated = false;
        db.RequestHistory.Add(new RequestHistoryEntry
        {
            EmergencyRequestId = target.Id, Action = "MergedFrom", ToValue = $"#{source.Id}",
            Note = input.Note?.Trim(), ActorUserId = User.ActorId(), OccurredAt = clock.GetUtcNow(),
        });
        CaseNotices.Add(db, source, "Your assistance request was combined with a matching request. Updates continue on the combined request.");
        return await SaveAsync(() => Ok(new { merged = Summary(source), into = Summary(target) }), ct);
    }

    [HttpPost("reopen")]
    [Authorize(Roles = OperationsAccess.Cases)]
    [EndpointSummary("Reopen a fulfilled or cancelled request with a recorded reason (merged duplicates stay closed)")]
    public async Task<IActionResult> Reopen(int id, ReopenInput input, CancellationToken ct)
    {
        var request = await db.EmergencyRequests.SingleOrDefaultAsync(row => row.Id == id, ct);
        if (request is null) return NotFound();
        if (request.Status is not ("Fulfilled" or "Cancelled"))
            return Conflict(new { message = "Only a fulfilled or cancelled request can be reopened." });
        if (request.MergedIntoRequestId is not null)
            return Conflict(new { message = "A merged duplicate stays closed; continue work on the surviving request." });

        // A fulfilled case resumes delivery work; a cancelled one returns to review.
        request.Status = request.Status == "Fulfilled" ? "InProgress" : "Pending";
        db.RequestHistory.Add(new RequestHistoryEntry
        {
            EmergencyRequestId = request.Id, Action = "Reopened", ToValue = request.Status,
            Note = input.Reason.Trim(), ActorUserId = User.ActorId(), OccurredAt = clock.GetUtcNow(),
        });
        CaseNotices.Add(db, request, "A case manager reopened your assistance request. You will receive further updates.");
        return await SaveAsync(() => Ok(Summary(request)), ct);
    }

    [HttpPost("cancel")]
    [Authorize(Roles = OperationsAccess.Cases)]
    [EndpointSummary("Cancel an open request with a recorded reason (withdrawn, unreachable, invalid); the record and its history are kept and it can be reopened")]
    public async Task<IActionResult> Cancel(int id, CancelInput input, CancellationToken ct)
    {
        var request = await db.EmergencyRequests.SingleOrDefaultAsync(row => row.Id == id, ct);
        if (request is null) return NotFound();
        if (request.Status is "Fulfilled" or "Cancelled")
            return Conflict(new { message = "Only an open request can be cancelled." });
        var activeAllocations = await db.ResourceAllocations.AnyAsync(row => row.EmergencyRequestId == id
            && row.Status != "Cancelled" && row.Status != "Rejected" && row.Status != "Delivered", ct);
        var activePlacements = await db.ShelterPlacements.AnyAsync(row => row.EmergencyRequestId == id && row.ReleasedAt == null, ct);
        var activeAssignments = await db.VolunteerAssignments.AnyAsync(row => row.EmergencyRequestId == id
            && row.CompletedAt == null && row.Status != "Declined" && row.Status != "Cancelled" && row.Status != "Completed", ct);
        if (activeAllocations || activePlacements || activeAssignments)
            return Conflict(new { message = "Cancel or release this request's allocations, placements and volunteer tasks before cancelling it." });

        request.Status = "Cancelled";
        request.IsEscalated = false;
        db.RequestHistory.Add(new RequestHistoryEntry
        {
            EmergencyRequestId = request.Id, Action = "Cancelled", ToValue = request.Status,
            Note = input.Reason.Trim(), ActorUserId = User.ActorId(), OccurredAt = clock.GetUtcNow(),
        });
        CaseNotices.Add(db, request, "A case manager closed your assistance request without further action. Submit a new request if you still need help.");
        return await SaveAsync(() => Ok(Summary(request)), ct);
    }

    [HttpGet("history")]
    [EndpointSummary("Timeline of status, priority, escalation, merge and AI-review decisions")]
    public async Task<IActionResult> History(int id, CancellationToken ct)
    {
        var staff = User.InAnyRole(OperationsAccess.CaseReaders);
        if (!await CanSeeAsync(id, staff, ct)) return NotFound();

        var entries = await db.RequestHistory.AsNoTracking().Where(row => row.EmergencyRequestId == id)
            .OrderBy(row => row.Id)
            .Select(row => new TimelineItem(row.Action, row.FromValue, row.ToValue, row.Note, row.ActorUserId, row.OccurredAt))
            .ToListAsync(ct);
        var reviews = (await db.TriageRecommendations.AsNoTracking().Include(row => row.Reviews)
            .Where(row => row.EmergencyRequestId == id).ToListAsync(ct))
            .SelectMany(row => row.Reviews.Select(review => new TimelineItem("AiReview" + review.Action, row.Priority,
                review.Priority, review.Note, review.ActorId, review.ReviewedAt)));
        // Requesters see what happened and when; staff identities are shown to case staff only.
        var timeline = entries.Concat(reviews).OrderBy(row => row.OccurredAt)
            .Select(row => new { row.Action, row.FromValue, row.ToValue, row.Note, ActorUserId = staff ? row.ActorUserId : null, row.OccurredAt });
        return Ok(timeline);
    }

    [HttpGet("evidence")]
    [EndpointSummary("List supporting evidence attached to the request (metadata only)")]
    public async Task<IActionResult> Evidence(int id, CancellationToken ct)
    {
        if (!await CanSeeAsync(id, User.InAnyRole(OperationsAccess.CaseReaders), ct)) return NotFound();
        return Ok(await db.RequestEvidence.AsNoTracking().Where(row => row.EmergencyRequestId == id).OrderBy(row => row.Id)
            .Select(row => new { row.Id, row.FileName, row.ContentType, row.SizeBytes, row.UploadedAt })
            .ToListAsync(ct));
    }

    [HttpPost("evidence")]
    [Consumes("multipart/form-data")]
    [EnableRateLimiting("evidence-upload")]
    [RequestSizeLimit(MaxEvidenceBytes + 64 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxEvidenceBytes + 64 * 1024)]
    [EndpointSummary("Attach a photo (JPEG, PNG, WebP) or PDF of up to 5 MB as supporting evidence")]
    public async Task<IActionResult> Upload(int id, IFormFile file, CancellationToken ct)
    {
        var request = await db.EmergencyRequests.AsNoTracking().SingleOrDefaultAsync(row => row.Id == id, ct);
        var caseStaff = User.InAnyRole(OperationsAccess.Cases);
        if (request is null || !(caseStaff || request.RequesterUserId == User.ActorId())) return NotFound();
        if (!caseStaff && request.Status is "Fulfilled" or "Cancelled")
            return Conflict(new { message = "Evidence cannot be added to a closed request." });
        if (file is null || file.Length == 0) return Problem("Choose a file to upload.", statusCode: 400);
        if (file.Length > MaxEvidenceBytes) return Problem("The file is larger than 5 MB.", statusCode: 413);
        if (await db.RequestEvidence.CountAsync(row => row.EmergencyRequestId == id, ct) >= MaxEvidencePerRequest)
            return Conflict(new { message = $"A request can have at most {MaxEvidencePerRequest} evidence files." });

        await using var buffer = new MemoryStream((int)file.Length);
        await file.CopyToAsync(buffer, ct);
        var content = buffer.ToArray();
        var detected = DetectType(content);
        if (detected is null)
            return Problem("Only JPEG, PNG or WebP photos and PDF documents are accepted.", statusCode: 415);
        var hash = Convert.ToHexString(SHA256.HashData(content));
        if (await db.RequestEvidence.AnyAsync(row => row.EmergencyRequestId == id && row.Sha256 == hash, ct))
            return Conflict(new { message = "This file is already attached to the request." });

        var evidence = new RequestEvidence
        {
            EmergencyRequestId = id, UploadedByUserId = User.ActorId(), FileName = SafeName(file.FileName, detected.Value.Extension),
            ContentType = detected.Value.ContentType, SizeBytes = content.Length, Sha256 = hash, Content = content,
            UploadedAt = clock.GetUtcNow(),
        };
        db.RequestEvidence.Add(evidence);
        db.RequestHistory.Add(new RequestHistoryEntry
        {
            EmergencyRequestId = id, Action = "EvidenceAdded", Note = evidence.FileName,
            ActorUserId = User.ActorId(), OccurredAt = evidence.UploadedAt,
        });
        await db.SaveChangesAsync(ct);
        return StatusCode(StatusCodes.Status201Created,
            new { evidence.Id, evidence.FileName, evidence.ContentType, evidence.SizeBytes, evidence.UploadedAt });
    }

    [HttpGet("evidence/{evidenceId:int}")]
    [EndpointSummary("Download one evidence file (always as an attachment)")]
    public async Task<IActionResult> Download(int id, int evidenceId, CancellationToken ct)
    {
        if (!await CanSeeAsync(id, User.InAnyRole(OperationsAccess.CaseReaders), ct)) return NotFound();
        var evidence = await db.RequestEvidence.AsNoTracking()
            .SingleOrDefaultAsync(row => row.Id == evidenceId && row.EmergencyRequestId == id, ct);
        if (evidence is null) return NotFound();
        // Never render uploaded content inline in the application's origin.
        Response.Headers.ContentSecurityPolicy = "default-src 'none'; sandbox";
        Response.Headers.CacheControl = "private, no-store";
        return File(evidence.Content, evidence.ContentType, evidence.FileName);
    }

    private async Task<bool> CanSeeAsync(int id, bool staff, CancellationToken ct)
    {
        var requester = User.ActorId();
        return await db.EmergencyRequests.AsNoTracking().AnyAsync(row => row.Id == id && (staff || row.RequesterUserId == requester), ct);
    }

    private async Task<IActionResult> SaveAsync(Func<IActionResult> success, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return success();
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict(new { message = "The request changed while you were working on it. Refresh and try again." });
        }
    }

    private static object Summary(EmergencyRequest row) => new
    {
        row.Id, row.Status, row.Priority, row.IsEscalated, row.EscalatedAt, row.EscalationReason, row.MergedIntoRequestId,
    };

    /// <summary>Identifies the file type from its leading bytes (magic numbers), ignoring the client's claim.</summary>
    public static (string ContentType, string Extension)? DetectType(ReadOnlySpan<byte> content)
    {
        if (content.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF])) return ("image/jpeg", ".jpg");
        if (content.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A])) return ("image/png", ".png");
        if (content.Length >= 12 && content[..4].SequenceEqual("RIFF"u8) && content[8..12].SequenceEqual("WEBP"u8)) return ("image/webp", ".webp");
        if (content.StartsWith("%PDF-"u8)) return ("application/pdf", ".pdf");
        return null;
    }

    [GeneratedRegex(@"[^\p{L}\p{N} ._-]")]
    private static partial Regex UnsafeCharacters();

    public static string SafeName(string? original, string extension)
    {
        var stem = Path.GetFileNameWithoutExtension(Path.GetFileName(original ?? "")) ?? "";
        stem = UnsafeCharacters().Replace(stem, "").Trim(' ', '.');
        if (stem.Length == 0) stem = "evidence";
        if (stem.Length > 80) stem = stem[..80];
        return stem + extension;
    }

    private sealed record TimelineItem(string Action, string? FromValue, string? ToValue, string? Note, string? ActorUserId, DateTimeOffset OccurredAt);

    public sealed record EscalationInput([Required, StringLength(500, MinimumLength = 5)] string Reason);

    public sealed record ReopenInput([Required, StringLength(500, MinimumLength = 5)] string Reason);

    public sealed record CancelInput([Required, StringLength(500, MinimumLength = 5)] string Reason);

    public sealed record MergeInput([Range(1, int.MaxValue)] int IntoRequestId, [StringLength(500)] string? Note);
}
