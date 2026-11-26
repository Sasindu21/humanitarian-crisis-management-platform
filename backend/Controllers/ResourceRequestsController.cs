using System.ComponentModel.DataAnnotations;
using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Models;
using HumanitarianCrisis.Api.Operations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianCrisis.Api.Controllers;

/// <summary>
/// Requests for additional supplies or support. Logistics raises them for stock shortages and shelter
/// administrators when capacity or supplies run short; partner organisation officers pledge help;
/// the requester confirms fulfilment. Pledges are records only and never move stock automatically.
/// </summary>
[ApiController]
[Authorize(Roles = OperationsAccess.SupplyParticipants)]
[Route("api/resource-requests")]
public sealed class ResourceRequestsController(ApplicationDbContext db, TimeProvider clock) : ControllerBase
{
    [HttpGet]
    [EndpointSummary("List supply requests, newest first (optionally only open ones)")]
    public async Task<IActionResult> List([FromQuery] bool openOnly = false, CancellationToken ct = default)
    {
        var query = db.ResourceRequests.AsNoTracking();
        if (openOnly) query = query.Where(row => row.Status == "Open" || row.Status == "Pledged");
        var rows = await query.OrderByDescending(row => row.Id).Take(200)
            .Select(row => new
            {
                row.Id, row.ItemDescription, row.ResourceTypeId, row.Quantity, row.Unit, row.Reason, row.Urgency,
                row.ShelterId, ShelterName = db.Shelters.Where(s => s.Id == row.ShelterId).Select(s => s.Name).FirstOrDefault(),
                row.EmergencyRequestId, row.ReliefOrganizationId,
                OrganizationName = db.ReliefOrganizations.Where(o => o.Id == row.ReliefOrganizationId).Select(o => o.Name).FirstOrDefault(),
                row.Status, row.ResponseNote, row.CreatedAt, row.UpdatedAt,
                Version = Convert.ToBase64String(row.Version),
            })
            .ToListAsync(ct);
        return Ok(rows);
    }

    [HttpPost]
    [Authorize(Roles = OperationsAccess.SupplyRequesters)]
    [EndpointSummary("Ask partners for additional supplies, optionally for a shelter or request")]
    public async Task<IActionResult> Create(ResourceRequestInput input, CancellationToken ct)
    {
        // Shelter administrators raise requests for shelters; logistics may raise any request.
        if (!User.InAnyRole(OperationsAccess.Logistics) && input.ShelterId is null)
            return ValidationProblem(Invalid("shelterId", "Choose the shelter that needs the supplies."));
        if (input.ShelterId is { } shelterId && !await db.Shelters.AnyAsync(row => row.Id == shelterId, ct))
            return ValidationProblem(Invalid("shelterId", "Choose an existing shelter."));
        if (input.EmergencyRequestId is { } requestId && !await db.EmergencyRequests.AnyAsync(row => row.Id == requestId, ct))
            return ValidationProblem(Invalid("emergencyRequestId", "Choose an existing assistance request."));
        if (input.ReliefOrganizationId is { } organizationId && !await db.ReliefOrganizations.AnyAsync(row => row.Id == organizationId, ct))
            return ValidationProblem(Invalid("reliefOrganizationId", "Choose a registered partner organisation."));
        if (input.ResourceTypeId is { } typeId && !await db.ResourceTypes.AnyAsync(row => row.Id == typeId, ct))
            return ValidationProblem(Invalid("resourceTypeId", "Choose an existing resource type."));

        var row = new ResourceRequest
        {
            ItemDescription = input.ItemDescription.Trim(), ResourceTypeId = input.ResourceTypeId, Quantity = input.Quantity,
            Unit = input.Unit.Trim(), Reason = input.Reason.Trim(), Urgency = input.Urgency, ShelterId = input.ShelterId,
            EmergencyRequestId = input.EmergencyRequestId, ReliefOrganizationId = input.ReliefOrganizationId,
            RequestedByUserId = User.ActorId(), CreatedAt = clock.GetUtcNow(),
        };
        db.ResourceRequests.Add(row);
        await db.SaveChangesAsync(ct);
        return StatusCode(StatusCodes.Status201Created, new { row.Id, row.Status });
    }

    [HttpPut("{id:int}/pledge")]
    [Authorize(Roles = "Admin,Coordinator,PartnerOfficer,LogisticsManager")]
    [EndpointSummary("Record a partner's pledge to supply the request")]
    public Task<IActionResult> Pledge(int id, ResponseInput input, CancellationToken ct) =>
        Transition(id, input, from: ["Open"], to: "Pledged", requesterOnly: false, ct);

    [HttpPut("{id:int}/fulfil")]
    [Authorize(Roles = OperationsAccess.SupplyRequesters)]
    [EndpointSummary("Confirm the supplies were received")]
    public Task<IActionResult> Fulfil(int id, ResponseInput input, CancellationToken ct) =>
        Transition(id, input, from: ["Open", "Pledged"], to: "Fulfilled", requesterOnly: true, ct);

    [HttpPut("{id:int}/cancel")]
    [Authorize(Roles = OperationsAccess.SupplyRequesters)]
    [EndpointSummary("Withdraw a supply request that is no longer needed")]
    public Task<IActionResult> Cancel(int id, ResponseInput input, CancellationToken ct) =>
        Transition(id, input, from: ["Open", "Pledged"], to: "Cancelled", requesterOnly: true, ct);

    private async Task<IActionResult> Transition(int id, ResponseInput input, string[] from, string to, bool requesterOnly, CancellationToken ct)
    {
        var row = await db.ResourceRequests.SingleOrDefaultAsync(item => item.Id == id, ct);
        if (row is null) return NotFound();
        // Only the person who raised it (or logistics/coordination) closes a request.
        if (requesterOnly && row.RequestedByUserId != User.ActorId() && !User.InAnyRole(OperationsAccess.Logistics))
            return Forbid();
        if (!from.Contains(row.Status))
            return Conflict(new { message = $"A {row.Status.ToLowerInvariant()} request cannot be marked {to.ToLowerInvariant()}." });
        if (input.Version is { Length: > 0 })
        {
            try { db.Entry(row).Property(item => item.Version).OriginalValue = Convert.FromBase64String(input.Version); }
            catch (FormatException) { return BadRequest(new { message = "The version is invalid." }); }
        }
        row.Status = to;
        row.ResponseNote = string.IsNullOrWhiteSpace(input.Note) ? row.ResponseNote : input.Note.Trim();
        row.RespondedByUserId = User.ActorId();
        row.UpdatedAt = clock.GetUtcNow();
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict(new { message = "Someone else updated this request. Refresh and try again." });
        }
        return Ok(new { row.Id, row.Status });
    }

    private static Microsoft.AspNetCore.Mvc.ModelBinding.ModelStateDictionary Invalid(string key, string message)
    {
        var state = new Microsoft.AspNetCore.Mvc.ModelBinding.ModelStateDictionary();
        state.AddModelError(key, message);
        return state;
    }

    public sealed record ResourceRequestInput(
        [Required, StringLength(200, MinimumLength = 2)] string ItemDescription,
        [Range(1, int.MaxValue)] int? ResourceTypeId,
        [Range(typeof(decimal), "0.01", "9999999999999999.99")] decimal Quantity,
        [Required, StringLength(30)] string Unit,
        [Required, StringLength(500, MinimumLength = 5)] string Reason,
        [Required, RegularExpression("^(Low|Medium|High|Critical)$")] string Urgency,
        [Range(1, int.MaxValue)] int? ShelterId,
        [Range(1, int.MaxValue)] int? EmergencyRequestId,
        [Range(1, int.MaxValue)] int? ReliefOrganizationId);

    public sealed record ResponseInput([StringLength(500)] string? Note, string? Version);
}
