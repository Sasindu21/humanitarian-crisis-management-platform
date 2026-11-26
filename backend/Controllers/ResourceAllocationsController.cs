using System.ComponentModel.DataAnnotations;
using System.Data;
using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Models;
using HumanitarianCrisis.Api.Operations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianCrisis.Api.Controllers;

[ApiController]
[Authorize(Roles = OperationsAccess.Logistics)]
[Route("api/resource-allocations")]
public sealed class ResourceAllocationsController(ApplicationDbContext db, ResourceRecommendationService recommendations) : ControllerBase
{
    [HttpGet("recommendations/{emergencyRequestId:int}")]
    [EndpointSummary("Distance-aware stock recommendations with alternatives and an advisory split plan (nothing is reserved)")]
    public async Task<IActionResult> Recommendations(int emergencyRequestId, CancellationToken ct)
    {
        var recommendation = await recommendations.RecommendAsync(emergencyRequestId, ct);
        if (recommendation is null) return NotFound();
        if (recommendation.Request.Status is "Fulfilled" or "Cancelled")
            return Conflict(new { message = "Recommendations are available only for open requests." });
        return Ok(new
        {
            emergencyRequestId,
            recommendation.Request.Status,
            recommendation.Request.Priority,
            recommendation.QuantityRemaining,
            unitOfMeasure = recommendation.Request.UnitOfMeasure,
            generatedAt = DateTimeOffset.UtcNow,
            advisoryOnly = true,
            humanApprovalRequired = true,
            approvalNote = recommendation.Request.Status is "Approved" or "InProgress"
                ? "Reserve each source explicitly below; the plan is not applied automatically."
                : "A coordinator must approve this request before any stock can be reserved.",
            method = "Score = travel-time nearness, quantity coverage and suitability, weighted by request priority (Critical 45/40/15, High 40/45/15, Medium 30/55/15, Low 20/65/15). Nearness falls to zero at 240 minutes.",
            routing = recommendation.Routing,
            resources = recommendation.Resources,
            plan = recommendation.Plan,
        });
    }

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] int emergencyRequestId, CancellationToken ct) =>
        Ok(await db.ResourceAllocations.AsNoTracking().Where(row => row.EmergencyRequestId == emergencyRequestId)
            .OrderByDescending(row => row.Id).Select(row => new { row.Id, row.ResourceInventoryId,
                row.ResourceInventory.StorageLocation, row.QuantityAllocated, row.Status, row.ApprovedBy,
                row.ApprovedAt, row.ApprovalNotes, row.AllocatedAt })
            .ToListAsync(ct));

    [HttpPost]
    public async Task<IActionResult> Allocate(AllocationInput input, CancellationToken ct)
    {
        if (decimal.Round(input.Quantity, 2) != input.Quantity)
            return BadRequest(new { message = "Quantity supports up to two decimal places." });

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var request = await db.EmergencyRequests.SingleOrDefaultAsync(row => row.Id == input.EmergencyRequestId, ct);
            if (request is null) return NotFound();
            if (request.Status is not ("Approved" or "InProgress"))
                return Conflict(new { message = "A coordinator must approve the request before stock can be allocated." });
            var reserved = await db.ResourceAllocations.Where(row => row.EmergencyRequestId == request.Id &&
                row.Status != "Cancelled" && row.Status != "Rejected").SumAsync(row => row.QuantityAllocated, ct);
            if (request.QuantityRequested - reserved < input.Quantity)
                return Conflict(new { message = "This allocation exceeds the quantity still required." });
            var unit = request.UnitOfMeasure.Trim().ToLowerInvariant();
            var updated = await db.ResourceInventories.Where(row => row.Id == input.ResourceInventoryId
                && row.ResourceType.IsActive && row.ResourceType.UnitOfMeasure.ToLower() == unit
                && row.QuantityAvailable >= input.Quantity)
                .ExecuteUpdateAsync(update => update.SetProperty(row => row.QuantityAvailable,
                    row => row.QuantityAvailable - input.Quantity)
                    .SetProperty(row => row.LastUpdatedAt, DateTime.UtcNow), ct);
            if (updated == 0)
                return Conflict(new { message = "Choose active stock with enough quantity and the same unit as the request." });

            var allocation = new ResourceAllocation
            {
                EmergencyRequestId = request.Id,
                ResourceInventoryId = input.ResourceInventoryId,
                QuantityAllocated = input.Quantity,
                Status = "Approved",
                ApprovedBy = User.ActorId(),
                ApprovedAt = DateTime.UtcNow,
                ApprovalNotes = input.Note?.Trim()
            };
            db.ResourceAllocations.Add(allocation);
            CaseNotices.Add(db, request, "A coordinator reserved supplies for your assistance request.");
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return StatusCode(StatusCodes.Status201Created, new { allocation.Id });
        }
        catch (Exception ex) when (SqlErrors.IsConcurrencyConflict(ex))
        {
            // Another officer reserved the same stock at the same moment. SQL Server chose this request as
            // the deadlock victim and rolled it back, so no stock was taken. EF's retrying strategy may wrap
            // the SqlException, so the whole exception chain is checked.
            return Conflict(new { message = "Stock changed during allocation. Refresh and try again." });
        }
    }

    [HttpPut("{id:int}/status")]
    public async Task<IActionResult> UpdateStatus(int id, StatusInput input, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var allocation = await db.ResourceAllocations.Include(row => row.EmergencyRequest)
                .SingleOrDefaultAsync(row => row.Id == id, ct);
            if (allocation is null) return NotFound();
            if (allocation.Status == input.Status) return NoContent();
            if ((allocation.Status, input.Status) is not (("Approved", "Dispatched") or
                ("Approved", "Cancelled") or ("Dispatched", "Delivered")))
                return Conflict(new { message = "That allocation status change is unavailable." });

            var request = allocation.EmergencyRequest;
            allocation.Status = input.Status;
            if (input.Status == "Cancelled")
            {
                await db.ResourceInventories.Where(row => row.Id == allocation.ResourceInventoryId)
                    .ExecuteUpdateAsync(update => update.SetProperty(row => row.QuantityAvailable,
                        row => row.QuantityAvailable + allocation.QuantityAllocated)
                        .SetProperty(row => row.LastUpdatedAt, DateTime.UtcNow), ct);
            }
            if (input.Status == "Dispatched") request.Status = "InProgress";
            CaseNotices.Add(db, request, $"A coordinator marked a resource allocation as {input.Status.ToLowerInvariant()}.",
                $"allocation-status:{allocation.Id}:{input.Status}");
            await db.SaveChangesAsync(ct);

            if (input.Status == "Delivered")
            {
                var delivered = await db.ResourceAllocations.Where(row => row.EmergencyRequestId == request.Id
                    && row.Status == "Delivered").SumAsync(row => row.QuantityAllocated, ct);
                if (delivered >= request.QuantityRequested)
                {
                    request.Status = "Fulfilled";
                    await db.SaveChangesAsync(ct);
                }
            }
            await transaction.CommitAsync(ct);
            return NoContent();
        }
        catch (Exception ex) when (SqlErrors.Number(ex) == 8115)
        {
            return Conflict(new { message = "The stock record changed or cannot hold this quantity. Refresh before retrying." });
        }
        catch (Exception ex) when (SqlErrors.IsConcurrencyConflict(ex) || ex is DbUpdateConcurrencyException)
        {
            return Conflict(new { message = "Another coordinator changed this allocation. Refresh before retrying." });
        }
    }

    public sealed record AllocationInput([Range(1, int.MaxValue)] int EmergencyRequestId,
        [Range(1, int.MaxValue)] int ResourceInventoryId,
        [Range(typeof(decimal), "0.01", "9999999999999999.99")] decimal Quantity,
        [StringLength(1000)] string? Note);

    public sealed record StatusInput([Required, RegularExpression("^(Dispatched|Delivered|Cancelled)$")] string Status);
}
