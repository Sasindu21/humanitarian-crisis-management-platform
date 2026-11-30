using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Security.Cryptography;
using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Models;
using HumanitarianCrisis.Api.Operations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianCrisis.Api.Controllers;

[ApiController]
[Authorize(Roles = OperationsAccess.Cases)]
[Route("api/case-workflow")]
public sealed class CaseResolutionController(ApplicationDbContext db) : ControllerBase
{
    [HttpPost("{id:int}/transition")]
    public async Task<IActionResult> Transition(int id, TransitionInput input, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.Note)) return BadRequest(new { message = "A reason is required." });
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var request = await db.EmergencyRequests.SingleOrDefaultAsync(row => row.Id == id, ct);
            if (request is null) return NotFound();
            if (!request.Version.SequenceEqual(input.Version)) return Changed();
            if (request.MergedIntoRequestId.HasValue || request.Status is "Fulfilled" or "Cancelled")
                return Conflict(new { message = "This case is already closed or merged." });
            var action = input.Action;
            if (action == "StartWork")
            {
                if (request.Status != "Approved") return Conflict(new { message = "Approve the request through triage review before starting work." });
                if (request.AssignedCaseWorkerId is null) return Conflict(new { message = "Assign a case staff member before starting work." });
                request.Status = "InProgress";
            }
            else
            {
                if (await HasUnfinishedWork(id, ct))
                    return Conflict(new { message = "Finish or cancel outstanding resource allocations and volunteer tasks first." });
                if (action == "Complete")
                {
                    if (request.Status is not ("Approved" or "InProgress"))
                        return Conflict(new { message = "Only approved or in-progress requests can be completed." });
                    if (request.IsEscalated) return Conflict(new { message = "Resolve the active escalation before completing this case." });
                    if (!await HasDeliveryEvidence(request, ct))
                        return Conflict(new { message = "Record sufficient delivered supplies, shelter placements, or a completed rescue task before completing this case." });
                    request.Status = "Fulfilled";
                }
                else
                {
                    if (await db.ShelterPlacements.AnyAsync(row => row.EmergencyRequestId == id && row.ReleasedAt == null, ct))
                        return Conflict(new { message = "Release active shelter placements before cancelling this case." });
                    request.Status = "Cancelled";
                    request.IsEscalated = false;
                }
            }
            Touch(request);
            AddAudit(request, action, input.Note);
            CaseNotices.Add(db, request, action switch
            {
                "StartWork" => "Work has started on your assistance request.",
                "Complete" => "Your assistance request has been completed. You can now provide feedback.",
                _ => "Your assistance request has been cancelled following staff review."
            });
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return Ok(State(request));
        }
        catch (DbUpdateConcurrencyException) { return Changed(); }
        catch (SqlException error) when (error.Number == 1205) { return Changed(); }
        catch (DbUpdateException error) when (error.InnerException is SqlException { Number: 1205 }) { return Changed(); }
    }

    [HttpGet("{id:int}/merge-candidates")]
    public async Task<IActionResult> Candidates(int id, CancellationToken ct)
    {
        var source = await db.EmergencyRequests.AsNoTracking().SingleOrDefaultAsync(row => row.Id == id, ct);
        if (source is null) return NotFound();
        if (source.RequesterUserId is null) return Ok(Array.Empty<object>());
        return Ok(await db.EmergencyRequests.AsNoTracking().Where(row => row.Id != id
            && row.RequesterUserId == source.RequesterUserId && row.CrisisReportId == source.CrisisReportId
            && row.RequestType == source.RequestType && row.UnitOfMeasure == source.UnitOfMeasure
            && row.QuantityRequested == source.QuantityRequested && row.MergedIntoRequestId == null
            && (row.Status == "Pending" || row.Status == "Approved" || row.Status == "InProgress"))
            .OrderBy(row => row.Id).Select(row => new { row.Id, row.Description, row.Status, row.Priority, row.Version })
            .Take(100).ToArrayAsync(ct));
    }

    [HttpPost("{id:int}/merge")]
    public async Task<IActionResult> Merge(int id, MergeInput input, CancellationToken ct)
    {
        if (id == input.TargetRequestId || string.IsNullOrWhiteSpace(input.Note) || !input.ConfirmedDuplicate)
            return BadRequest(new { message = "Choose another request, give a reason, and confirm it is the same need." });
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            // Read in stable ID order to reduce lock-order conflicts between staff operations.
            var pair = await db.EmergencyRequests.Where(row => row.Id == id || row.Id == input.TargetRequestId)
                .OrderBy(row => row.Id).ToListAsync(ct);
            var source = pair.SingleOrDefault(row => row.Id == id);
            var target = pair.SingleOrDefault(row => row.Id == input.TargetRequestId);
            if (source is null || target is null) return NotFound();
            if (!source.Version.SequenceEqual(input.Version) || !target.Version.SequenceEqual(input.TargetVersion)) return Changed();
            if (source.Status is "Fulfilled" or "Cancelled" || target.Status is "Fulfilled" or "Cancelled"
                || source.MergedIntoRequestId.HasValue || target.MergedIntoRequestId.HasValue)
                return Conflict(new { message = "Only open, unmerged requests can be consolidated." });
            if (source.RequesterUserId is null || source.RequesterUserId != target.RequesterUserId
                || source.CrisisReportId != target.CrisisReportId || source.RequestType != target.RequestType
                || source.UnitOfMeasure != target.UnitOfMeasure || source.QuantityRequested != target.QuantityRequested)
                return Conflict(new { message = "Merge only the same person's identical quantity, unit, assistance type and crisis. Separate needs must remain separate." });
            if (await db.EmergencyRequests.AnyAsync(row => row.MergedIntoRequestId == id, ct))
                return Conflict(new { message = "This request already has linked duplicates. Keep it as the main case." });
            if (await db.ResourceAllocations.AnyAsync(row => row.EmergencyRequestId == id, ct)
                || await db.ShelterPlacements.AnyAsync(row => row.EmergencyRequestId == id, ct)
                || await db.VolunteerAssignments.AnyAsync(row => row.EmergencyRequestId == id, ct)
                || await db.DonationRecords.AnyAsync(row => row.EmergencyRequestId == id, ct)
                || await db.DonationMovements.AnyAsync(row => row.EmergencyRequestId == id, ct)
                || await db.DonationExpenditures.AnyAsync(row => row.EmergencyRequestId == id, ct))
                return Conflict(new { message = "The duplicate has operational records. Keep it separate to preserve allocations and accountability." });

            source.MergedIntoRequestId = target.Id;
            source.Status = "Cancelled";
            target.IsEscalated |= source.IsEscalated;
            var priorities = new[] { "Low", "Medium", "High", "Critical" };
            if (Array.IndexOf(priorities, source.Priority) > Array.IndexOf(priorities, target.Priority))
                target.Priority = source.Priority;
            source.IsEscalated = false;
            Touch(source);
            Touch(target);
            AddAudit(source, "MergeDuplicate", input.Note, target.Id);
            AddAudit(target, "DuplicateLinked", input.Note, source.Id);
            CaseNotices.Add(db, source, $"Your duplicate assistance request has been linked to request #{target.Id}. Follow the main request for progress.");
            // Preserve each record, evidence file and original assessment. Quantities are not added for the same need.
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return Ok(State(source));
        }
        catch (DbUpdateConcurrencyException) { return Changed(); }
        catch (SqlException error) when (error.Number == 1205) { return Changed(); }
        catch (DbUpdateException error) when (error.InnerException is SqlException { Number: 1205 }) { return Changed(); }
    }

    private async Task<bool> HasUnfinishedWork(int id, CancellationToken ct) =>
        await db.ResourceAllocations.AnyAsync(row => row.EmergencyRequestId == id
            && row.Status != "Delivered" && row.Status != "Cancelled" && row.Status != "Rejected", ct)
        || await db.VolunteerAssignments.AnyAsync(row => row.EmergencyRequestId == id && row.CompletedAt == null
            && row.Status != "Completed" && row.Status != "Cancelled" && row.Status != "Declined", ct);

    private async Task<bool> HasDeliveryEvidence(EmergencyRequest request, CancellationToken ct)
    {
        if (request.RequestType == "Shelter")
            return await db.ShelterPlacements.Where(row => row.EmergencyRequestId == request.Id && row.ReleasedAt == null)
                .SumAsync(row => (long)row.People, ct) >= request.QuantityRequested;
        if (request.RequestType == "Rescue")
            return await db.VolunteerAssignments.AnyAsync(row => row.EmergencyRequestId == request.Id
                && row.Status == "Completed" && row.CompletedAt != null, ct);
        // SQLite tests cannot aggregate decimal directly; sum the small per-case projection in memory.
        var deliveries = await db.ResourceAllocations.Where(row => row.EmergencyRequestId == request.Id && row.Status == "Delivered")
            .Select(row => row.QuantityAllocated).ToListAsync(ct);
        return deliveries.Sum() >= request.QuantityRequested;
    }

    private void Touch(EmergencyRequest request)
    {
        request.CaseWorkflowUpdatedAt = DateTimeOffset.UtcNow;
        if (db.Database.ProviderName == "Microsoft.EntityFrameworkCore.Sqlite") request.Version = RandomNumberGenerator.GetBytes(8);
    }
    private void AddAudit(EmergencyRequest request, string action, string note, int? relatedId = null) =>
        db.CaseWorkflowEvents.Add(new CaseWorkflowEvent { EmergencyRequestId = request.Id, Action = action,
            Note = note.Trim(), ActorId = User.ActorId(), AssignedCaseWorkerId = request.AssignedCaseWorkerId,
            RelatedRequestId = relatedId, OccurredAt = DateTimeOffset.UtcNow });
    private ConflictObjectResult Changed() => Conflict(new { message = "This case changed. Refresh before retrying." });
    private static object State(EmergencyRequest request) => new
        { request.AssignedCaseWorkerId, request.IsEscalated, request.Version, request.Status, request.MergedIntoRequestId };

    public sealed record TransitionInput(
        [Required, RegularExpression("^(StartWork|Complete|Cancel)$")] string Action,
        [Required, StringLength(500, MinimumLength = 1)] string Note,
        [Required, MinLength(1), MaxLength(8)] byte[] Version);
    public sealed record MergeInput(
        [Range(1, int.MaxValue)] int TargetRequestId,
        [Required, MinLength(1), MaxLength(8)] byte[] Version,
        [Required, MinLength(1), MaxLength(8)] byte[] TargetVersion,
        [Required, StringLength(500, MinimumLength = 1)] string Note,
        bool ConfirmedDuplicate);
}
