using System.ComponentModel.DataAnnotations;
using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Models;
using HumanitarianCrisis.Api.Operations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianCrisis.Api.Controllers;

/// <summary>Requester feedback after assistance is delivered.</summary>
[ApiController]
[Authorize]
[Route("api/emergency-requests/{requestId:int}/feedback")]
public sealed class AssistanceFeedbackController(ApplicationDbContext db, TimeProvider clock) : ControllerBase
{
    [HttpGet]
    [EndpointSummary("Get feedback for a request (requester or case staff)")]
    public async Task<IActionResult> Get(int requestId, CancellationToken ct)
    {
        var request = await db.EmergencyRequests.AsNoTracking().SingleOrDefaultAsync(row => row.Id == requestId, ct);
        if (request is null || (request.RequesterUserId != User.ActorId() && !User.InAnyRole(OperationsAccess.CaseReaders)))
            return NotFound();
        var feedback = await db.AssistanceFeedback.AsNoTracking()
            .Where(row => row.EmergencyRequestId == requestId)
            .Select(row => new { row.Rating, row.Comment, row.SubmittedAt })
            .SingleOrDefaultAsync(ct);
        return feedback is null ? NoContent() : Ok(feedback);
    }

    [HttpPost]
    [EndpointSummary("Submit feedback once a request has been fulfilled (requester only, once)")]
    public async Task<IActionResult> Submit(int requestId, FeedbackInput input, CancellationToken ct)
    {
        var request = await db.EmergencyRequests.AsNoTracking().SingleOrDefaultAsync(row => row.Id == requestId, ct);
        if (request is null || request.RequesterUserId != User.ActorId()) return NotFound();
        if (request.Status != "Fulfilled")
            return Conflict(new { message = "Feedback can be given after the request is fulfilled." });
        if (await db.AssistanceFeedback.AnyAsync(row => row.EmergencyRequestId == requestId, ct))
            return Conflict(new { message = "Feedback has already been submitted for this request." });

        db.AssistanceFeedback.Add(new AssistanceFeedback
        {
            EmergencyRequestId = requestId,
            UserId = User.ActorId(),
            Rating = input.Rating,
            Comment = string.IsNullOrWhiteSpace(input.Comment) ? null : input.Comment.Trim(),
            SubmittedAt = clock.GetUtcNow(),
        });
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { return Conflict(new { message = "Feedback has already been submitted for this request." }); }
        return StatusCode(201, new { message = "Thank you for your feedback." });
    }

    public sealed record FeedbackInput([Range(1, 5)] int Rating, [StringLength(500)] string? Comment);
}
