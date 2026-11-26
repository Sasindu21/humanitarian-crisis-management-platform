using System.ComponentModel.DataAnnotations;
using System.Data;
using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Models;
using HumanitarianCrisis.Api.Operations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianCrisis.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/volunteers")]
public sealed class VolunteersController(ApplicationDbContext db) : ControllerBase
{
    [HttpGet]
    [Authorize(Roles = OperationsAccess.Volunteers)]
    [EndpointSummary("List volunteer profiles")]
    [EndpointDescription("Returns volunteer contact names, skills, availability, and recorded coverage for staff coordination.")]
    public async Task<IActionResult> List(CancellationToken ct) =>
        Ok(await (from profile in db.VolunteerProfiles.AsNoTracking()
                  join user in db.Users.AsNoTracking() on profile.UserId equals user.Id
                  orderby user.FullName, profile.Id
                  select new
                  {
                      profile.Id,
                      user.FullName,
                      profile.Skills,
                      profile.District,
                      profile.LocationNotes,
                      profile.Available,
                      profile.AvailableFrom,
                      profile.AvailableUntil,
                      profile.Verified
                  }).ToListAsync(ct));

    [HttpGet("me")]
    [EndpointSummary("Get my volunteer profile and assignments")]
    public async Task<IActionResult> Mine(CancellationToken ct)
    {
        var userId = User.ActorId();
        var profile = await db.VolunteerProfiles.AsNoTracking().Where(row => row.UserId == userId)
            .Select(row => new
            {
                row.Id, row.Skills, row.District, row.LocationNotes, row.Available,
                row.AvailableFrom, row.AvailableUntil, row.Verified
            })
            .SingleOrDefaultAsync(ct);
        var assignments = profile is null ? [] : await AssignmentDetails(profile.Id, ct);
        return Ok(new { profile, assignments });
    }

    [HttpPut("me")]
    [EndpointSummary("Create or update my volunteer profile")]
    public async Task<IActionResult> SaveProfile(ProfileInput input, CancellationToken ct)
    {
        if (input.AvailableFrom.HasValue != input.AvailableUntil.HasValue
            || input.AvailableFrom is { } start && input.AvailableUntil is { } end && start >= end)
            return BadRequest(new { message = "Set a complete availability window with an end after its start, or leave both times blank." });

        var userId = User.ActorId();
        var skills = input.Skills.Trim();
        var district = input.District.Trim();
        var locationNotes = string.IsNullOrWhiteSpace(input.LocationNotes) ? null : input.LocationNotes.Trim();
        var profile = await db.VolunteerProfiles.SingleOrDefaultAsync(row => row.UserId == userId, ct);
        if (profile is null)
        {
            profile = new VolunteerProfile { UserId = userId };
            db.VolunteerProfiles.Add(profile);
        }
        if (profile.Skills != skills || profile.District != district || profile.LocationNotes != locationNotes)
        {
            profile.Verified = false;
            profile.VerifiedBy = null;
            profile.VerifiedAt = null;
        }
        profile.Skills = skills;
        profile.District = district;
        profile.LocationNotes = locationNotes;
        profile.Available = input.Available;
        profile.AvailableFrom = input.AvailableFrom;
        profile.AvailableUntil = input.AvailableUntil;
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 })
        {
            return Conflict(new { message = "A profile was saved in another session. Refresh before retrying." });
        }
        return NoContent();
    }

    [HttpPut("{id:int}/verification")]
    [Authorize(Roles = OperationsAccess.Volunteers)]
    [EndpointSummary("Verify a volunteer profile")]
    public async Task<IActionResult> Verify(int id, CancellationToken ct)
    {
        var actor = User.ActorId();
        var now = DateTimeOffset.UtcNow;
        var affected = await db.VolunteerProfiles.Where(row => row.Id == id)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.Verified, true)
                .SetProperty(row => row.VerifiedBy, actor).SetProperty(row => row.VerifiedAt, now), ct);
        return affected == 0 ? NotFound() : NoContent();
    }

    [HttpGet("requests/{requestId:int}/matches")]
    [Authorize(Roles = OperationsAccess.Volunteers)]
    [EndpointSummary("Recommend volunteers for a scheduled task")]
    [EndpointDescription("Ranks verified, available volunteers by relevant skills and locality. Suggestions are advisory; a coordinator must create the assignment.")]
    public async Task<IActionResult> Matches(
        int requestId,
        [FromQuery] DateTimeOffset scheduledStart,
        [FromQuery] DateTimeOffset scheduledEnd,
        CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        if (scheduledStart <= now || scheduledEnd <= scheduledStart)
            return BadRequest(new { message = "Choose a future schedule with an end after its start." });

        var request = await db.EmergencyRequests.AsNoTracking()
            .Include(row => row.CrisisReport)
            .Include(row => row.GNDivision)
                .ThenInclude(row => row!.DSDivision)
                    .ThenInclude(row => row.District)
            .SingleOrDefaultAsync(row => row.Id == requestId, ct);
        if (request is null) return NotFound();
        if (request.Status is not ("Approved" or "InProgress"))
            return Conflict(new { message = "Volunteer suggestions are available only for approved assistance requests." });

        var candidates = await (
            from profile in db.VolunteerProfiles.AsNoTracking()
            join user in db.Users.AsNoTracking() on profile.UserId equals user.Id
            where profile.Available && profile.Verified
            orderby profile.Id
            select new
            {
                profile.Id,
                user.FullName,
                profile.Skills,
                profile.District,
                profile.AvailableFrom,
                profile.AvailableUntil
            })
            .ToListAsync(ct);
        var candidateIds = candidates.Select(row => row.Id).ToArray();
        var assignments = await db.VolunteerAssignments.AsNoTracking()
            .Where(row => candidateIds.Contains(row.VolunteerProfileId))
            .Select(row => new
            {
                row.VolunteerProfileId,
                row.Status,
                row.CompletedAt,
                row.ScheduledStart,
                row.ScheduledEnd
            })
            .ToListAsync(ct);
        var eligibleCandidates = candidates.Where(profile =>
            ((profile.AvailableFrom is null && profile.AvailableUntil is null)
                || (profile.AvailableFrom <= scheduledStart && profile.AvailableUntil >= scheduledEnd))
            && !assignments.Any(assignment => assignment.VolunteerProfileId == profile.Id
                && IsActiveAssignment(assignment.Status, assignment.CompletedAt)
                && (assignment.ScheduledStart is null || assignment.ScheduledEnd is null
                    || assignment.ScheduledStart < scheduledEnd && assignment.ScheduledEnd > scheduledStart)));

        var gn = request.GNDivision;
        var district = gn?.DSDivision.District;
        var location = new OperationalRecommendationEngine.LocationContext(
            gn?.Id, district?.Id, gn?.NameEnglish, gn?.NameSinhala, gn?.NameTamil,
            district?.NameEnglish, district?.NameSinhala, district?.NameTamil, request.CrisisReport.Location);
        var suggestions = OperationalRecommendationEngine.MatchVolunteers(request.RequestType, location,
            eligibleCandidates.Select(row => new OperationalRecommendationEngine.VolunteerCandidate(
                row.Id, row.FullName, row.Skills, row.District, true, true,
                new OperationalRecommendationEngine.LocationCoverage(null, null, null, null, null,
                    row.District, row.District, row.District))));

        return Ok(new
        {
            requestId,
            scheduledStart,
            scheduledEnd,
            advisoryOnly = true,
            humanApprovalRequired = true,
            suggestions
        });
    }

    [HttpGet("{id:int}/assignments")]
    [Authorize(Roles = OperationsAccess.Volunteers)]
    public async Task<IActionResult> Assignments(int id, CancellationToken ct) =>
        Ok(await AssignmentDetails(id, ct));

    [HttpGet("assignments/{id:int}")]
    [EndpointSummary("Get a volunteer assignment")]
    public async Task<IActionResult> Assignment(int id, CancellationToken ct)
    {
        var actor = User.ActorId();
        var staff = User.InAnyRole(OperationsAccess.Volunteers);
        var assignment = await db.VolunteerAssignments.AsNoTracking()
            .Where(row => row.Id == id && (staff || row.VolunteerProfile.UserId == actor))
            .Select(row => new
            {
                row.Id, row.VolunteerProfileId, row.EmergencyRequestId, row.Task, row.AssignedAt,
                row.ScheduledStart, row.ScheduledEnd, row.Status, row.AcceptedAt, row.DeclinedAt,
                row.StartedAt, row.CompletedAt
            })
            .SingleOrDefaultAsync(ct);
        return assignment is null ? NotFound() : Ok(assignment);
    }

    [HttpGet("assignments/{id:int}/history")]
    [EndpointSummary("Get the audit history for an assignment")]
    public async Task<IActionResult> AssignmentHistory(int id, CancellationToken ct)
    {
        var actor = User.ActorId();
        var staff = User.InAnyRole(OperationsAccess.Volunteers);
        if (!await db.VolunteerAssignments.AnyAsync(row => row.Id == id
            && (staff || row.VolunteerProfile.UserId == actor), ct))
            return NotFound();
        return Ok(await db.VolunteerAssignmentAudits.AsNoTracking()
            .Where(row => row.VolunteerAssignmentId == id)
            .OrderBy(row => row.Id)
            .Select(row => new AssignmentAuditResponse(
                row.Action, row.Note, row.ActorId, row.OccurredAt))
            .ToListAsync(ct));
    }

    [HttpPost("{id:int}/assignments")]
    [Authorize(Roles = OperationsAccess.Volunteers)]
    [EndpointSummary("Assign a scheduled task to a volunteer")]
    [EndpointDescription("Creates a pending-acceptance assignment for an approved assistance request. The volunteer must be verified, available, and free for the selected time.")]
    public async Task<IActionResult> Assign(int id, AssignmentInput input, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        if (input.ScheduledStart <= now || input.ScheduledEnd <= input.ScheduledStart)
            return BadRequest(new { message = "Choose a future schedule with an end after its start." });

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var profile = await db.VolunteerProfiles.SingleOrDefaultAsync(row => row.Id == id, ct);
        if (profile is null) return NotFound();
        if (!profile.Verified || !profile.Available)
            return Conflict(new { message = "Choose a verified volunteer who is available." });
        if ((profile.AvailableFrom.HasValue || profile.AvailableUntil.HasValue)
            && (!profile.AvailableFrom.HasValue || !profile.AvailableUntil.HasValue
                || profile.AvailableFrom.Value > input.ScheduledStart
                || profile.AvailableUntil.Value < input.ScheduledEnd))
            return Conflict(new { message = "The volunteer is not available for the full selected schedule." });

        var request = await db.EmergencyRequests.SingleOrDefaultAsync(row => row.Id == input.EmergencyRequestId, ct);
        if (request is null) return NotFound(new { message = "Assistance request not found." });
        if (request.Status is not ("Approved" or "InProgress"))
            return Conflict(new { message = "A coordinator must approve the request before assignment." });

        var existingAssignments = await db.VolunteerAssignments.AsNoTracking()
            .Where(assignment => assignment.VolunteerProfileId == id)
            .Select(assignment => new
            {
                assignment.Status,
                assignment.CompletedAt,
                assignment.ScheduledStart,
                assignment.ScheduledEnd
            })
            .ToListAsync(ct);
        var overlap = existingAssignments.Any(assignment =>
            IsActiveAssignment(assignment.Status, assignment.CompletedAt)
            && (assignment.ScheduledStart is null || assignment.ScheduledEnd is null
                || assignment.ScheduledStart < input.ScheduledEnd && assignment.ScheduledEnd > input.ScheduledStart));
        if (overlap)
            return Conflict(new { message = "The volunteer already has an unfinished assignment during this time." });

        var assignment = new VolunteerAssignment
        {
            VolunteerProfileId = id,
            EmergencyRequestId = input.EmergencyRequestId,
            Task = input.Task.Trim(),
            AssignedBy = User.ActorId(),
            AssignedAt = now,
            ScheduledStart = input.ScheduledStart,
            ScheduledEnd = input.ScheduledEnd,
            Status = "PendingAcceptance"
        };
        db.VolunteerAssignments.Add(assignment);
        await db.SaveChangesAsync(ct);
        db.VolunteerAssignmentAudits.Add(new VolunteerAssignmentAudit
        {
            VolunteerAssignmentId = assignment.Id,
            Action = "Assigned",
            Note = input.Note?.Trim() ?? "",
            ActorId = User.ActorId(),
            OccurredAt = now
        });
        // The volunteer is told through the same outbox channels (in-app, email, SMS, push).
        CaseNotices.AddForUser(db, profile.UserId, request.Id, "You have a new volunteer assignment. Open Volunteers to accept or decline it.",
            $"volunteer-assigned:{assignment.Id}");
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return CreatedAtAction(nameof(Assignment), new { id = assignment.Id }, new { assignment.Id, assignment.Status });
    }

    [HttpPut("assignments/{id:int}/status")]
    [EndpointSummary("Update volunteer assignment status")]
    [EndpointDescription("Allows the assigned volunteer to accept, decline, start, or complete their task. Staff may cancel an unfinished task. Every transition is audited.")]
    public async Task<IActionResult> UpdateAssignmentStatus(int id, AssignmentStatusInput input, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var assignment = await db.VolunteerAssignments
            .Include(row => row.VolunteerProfile)
            .SingleOrDefaultAsync(row => row.Id == id, ct);
        if (assignment is null || (!User.InAnyRole(OperationsAccess.Volunteers) && assignment.VolunteerProfile.UserId != User.ActorId()))
            return NotFound();

        var actor = User.ActorId();
        var now = DateTimeOffset.UtcNow;
        var action = input.Action;
        var current = assignment.Status ?? (assignment.CompletedAt.HasValue ? "Completed" : "Assigned");
        if (action == "Cancel")
        {
            if (!User.InAnyRole(OperationsAccess.Volunteers)) return Forbid();
            if (current is not ("PendingAcceptance" or "Accepted" or "InProgress" or "Assigned"))
                return Conflict(new { message = "Only unfinished assignments can be cancelled." });
            assignment.Status = "Cancelled";
        }
        else
        {
            if (assignment.VolunteerProfile.UserId != actor)
                return Forbid();
            switch ((current, action))
            {
                case ("PendingAcceptance", "Accept"):
                    assignment.Status = "Accepted";
                    assignment.AcceptedAt = now;
                    break;
                case ("PendingAcceptance", "Decline"):
                    assignment.Status = "Declined";
                    assignment.DeclinedAt = now;
                    break;
                case ("Accepted", "Start"):
                    assignment.Status = "InProgress";
                    assignment.StartedAt = now;
                    break;
                case ("InProgress", "Complete"):
                    assignment.Status = "Completed";
                    assignment.CompletedAt = now;
                    break;
                default:
                    return Conflict(new { message = "That assignment status transition is unavailable." });
            }
        }

        db.VolunteerAssignmentAudits.Add(new VolunteerAssignmentAudit
        {
            VolunteerAssignmentId = assignment.Id,
            Action = action,
            Note = input.Note?.Trim() ?? "",
            ActorId = actor,
            OccurredAt = now
        });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Ok(new { assignment.Id, status = assignment.Status, occurredAt = now });
    }

    [HttpPut("assignments/{id:int}/complete")]
    public async Task<IActionResult> Complete(int id, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var assignment = await db.VolunteerAssignments.Include(row => row.VolunteerProfile)
            .SingleOrDefaultAsync(row => row.Id == id && row.VolunteerProfile.UserId == User.ActorId(), ct);
        if (assignment is null) return NotFound();
        if (assignment.CompletedAt is not null) return NoContent();
        if (assignment.Status is not (null or "Assigned" or "InProgress"))
            return Conflict(new { message = "Accept and start this assignment before completing it." });
        var now = DateTimeOffset.UtcNow;
        assignment.Status = "Completed";
        assignment.CompletedAt = now;
        db.VolunteerAssignmentAudits.Add(new VolunteerAssignmentAudit
        {
            VolunteerAssignmentId = assignment.Id,
            Action = "Complete",
            ActorId = User.ActorId(),
            OccurredAt = now
        });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return NoContent();
    }

    private async Task<object[]> AssignmentDetails(int id, CancellationToken ct) =>
        await db.VolunteerAssignments.AsNoTracking().Where(row => row.VolunteerProfileId == id)
            .OrderByDescending(row => row.Id)
            .Select(row => new
            {
                row.Id, row.EmergencyRequestId, row.Task, row.AssignedAt, row.ScheduledStart,
                row.ScheduledEnd, row.Status, row.AcceptedAt, row.DeclinedAt, row.StartedAt, row.CompletedAt
            })
            .ToArrayAsync(ct);

    private static bool IsActiveAssignment(string? status, DateTimeOffset? completedAt) =>
        status is null
            ? completedAt is null
            : status is not ("Declined" or "Cancelled" or "Completed");

    /// <summary>Payload for creating or updating a volunteer profile.</summary>
    public sealed record ProfileInput(
        [Required, StringLength(250)] string Skills,
        [Required, StringLength(150)] string District,
        bool Available,
        [StringLength(250)] string? LocationNotes = null,
        DateTimeOffset? AvailableFrom = null,
        DateTimeOffset? AvailableUntil = null);

    /// <summary>Payload for assigning an approved request to a volunteer.</summary>
    public sealed record AssignmentInput(
        [Range(1, int.MaxValue)] int EmergencyRequestId,
        [Required, StringLength(250)] string Task,
        DateTimeOffset ScheduledStart,
        DateTimeOffset ScheduledEnd,
        [StringLength(500)] string? Note);

    /// <summary>Payload for a volunteer or coordinator assignment status transition.</summary>
    public sealed record AssignmentStatusInput(
        [Required, RegularExpression("^(Accept|Decline|Start|Complete|Cancel)$")] string Action,
        [StringLength(500)] string? Note);

    /// <summary>Represents one volunteer assignment history event.</summary>
    public sealed record AssignmentAuditResponse(string Action, string Note, string ActorId, DateTimeOffset OccurredAt);
}
