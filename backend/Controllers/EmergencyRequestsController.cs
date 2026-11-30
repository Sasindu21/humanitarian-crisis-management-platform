
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;
using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Models;
using HumanitarianCrisis.Api.Operations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianCrisis.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/emergency-requests")]
public class EmergencyRequestsController : ControllerBase
{
    private readonly ApplicationDbContext _context;

    public EmergencyRequestsController(ApplicationDbContext context)
    {
        _context = context;
    }

    // GET: api/emergency-requests
    // Optional filter: ?crisisReportId=1
    [HttpGet]
    public async Task<ActionResult<IEnumerable<EmergencyRequestResponse>>> GetAll(
        [FromQuery] int? crisisReportId)
        => Ok(await ListRequests(crisisReportId, ownerOnly: !User.InAnyRole(OperationsAccess.CaseReaders)));

    /// <summary>
    /// Server-side paging, filtering and sorting for case staff, so large request volumes never load in full.
    /// </summary>
    [HttpGet("search")]
    [Authorize(Roles = OperationsAccess.CaseReaders)]
    [EndpointSummary("Page, filter and sort assistance requests (case staff)")]
    public async Task<IActionResult> Search(
        [FromQuery, Range(1, 100000)] int page = 1,
        [FromQuery, Range(1, 100)] int pageSize = 25,
        [FromQuery, RegularExpression("^(Pending|Approved|InProgress|Fulfilled|Cancelled)$")] string? status = null,
        [FromQuery, RegularExpression("^(Food|Water|Medicine|Shelter|Rescue|Transport|Accessibility)$")] string? type = null,
        [FromQuery, RegularExpression("^(Low|Medium|High|Critical)$")] string? priority = null,
        [FromQuery] bool? escalated = null,
        [FromQuery, StringLength(100)] string? search = null,
        [FromQuery, RegularExpression("^(newest|oldest|priority)$")] string sort = "newest",
        CancellationToken ct = default)
    {
        var query = _context.EmergencyRequests.AsNoTracking();
        if (status is not null) query = query.Where(r => r.Status == status);
        if (type is not null) query = query.Where(r => r.RequestType == type);
        if (priority is not null) query = query.Where(r => r.Priority == priority);
        if (escalated is not null) query = query.Where(r => r.IsEscalated == escalated);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = int.TryParse(term.TrimStart('#'), out var number)
                ? query.Where(r => r.Id == number || r.CrisisReportId == number)
                : query.Where(r => r.Description.Contains(term) || (r.LocationDescription != null && r.LocationDescription.Contains(term)));
        }

        var total = await query.CountAsync(ct);
        query = sort switch
        {
            "oldest" => query.OrderBy(r => r.Id),
            // Critical first, then longest waiting.
            "priority" => query.OrderBy(r => r.Priority == "Critical" ? 0 : r.Priority == "High" ? 1 : r.Priority == "Medium" ? 2 : 3).ThenBy(r => r.Id),
            _ => query.OrderByDescending(r => r.Id),
        };
        var items = await query.Skip((page - 1) * pageSize).Take(pageSize)
            .Select(r => new EmergencyRequestResponse
            {
                Id = r.Id, CrisisReportId = r.CrisisReportId, CrisisReportTitle = r.CrisisReport.Title, RequestType = r.RequestType,
                Description = r.Description, QuantityRequested = r.QuantityRequested, UnitOfMeasure = r.UnitOfMeasure,
                GNDivisionId = r.GNDivisionId, LocationDescription = r.LocationDescription, Latitude = r.Latitude, Longitude = r.Longitude,
                Priority = r.Priority, Status = r.Status, RequestedAt = r.RequestedAt, IsEscalated = r.IsEscalated,
                EscalationReason = r.EscalationReason, MergedIntoRequestId = r.MergedIntoRequestId,
            })
            .ToListAsync(ct);
        return Ok(new { items, total, page, pageSize, totalPages = (int)Math.Ceiling(total / (double)pageSize) });
    }

    [HttpGet("mine")]
    public async Task<ActionResult<IEnumerable<EmergencyRequestResponse>>> GetMine()
        => Ok(await ListRequests(crisisReportId: null, ownerOnly: true));

    private async Task<List<EmergencyRequestResponse>> ListRequests(int? crisisReportId, bool ownerOnly)
    {
        var query = _context.EmergencyRequests.AsNoTracking();
        if (ownerOnly)
        {
            var requesterId = User.ActorId();
            query = query.Where(r => r.RequesterUserId == requesterId);
        }

        if (crisisReportId.HasValue)
        {
            query = query.Where(r =>
                r.CrisisReportId == crisisReportId.Value);
        }

        var requests = await query
            .OrderBy(r => r.Id)
            .Select(r => new EmergencyRequestResponse
            {
                Id = r.Id,
                CrisisReportId = r.CrisisReportId,
                CrisisReportTitle = r.CrisisReport.Title,
                RequestType = r.RequestType,
                Description = r.Description,
                QuantityRequested = r.QuantityRequested,
                UnitOfMeasure = r.UnitOfMeasure,
                GNDivisionId = r.GNDivisionId,
                LocationDescription = r.LocationDescription,
                Latitude = r.Latitude,
                Longitude = r.Longitude,
                Priority = r.Priority,
                Status = r.Status,
                RequestedAt = r.RequestedAt,
                IsEscalated = r.IsEscalated,
                EscalationReason = r.EscalationReason,
                MergedIntoRequestId = r.MergedIntoRequestId
            })
            .ToListAsync();

        return requests;
    }

    // GET: api/emergency-requests/1
    [HttpGet("{id:int}")]
    public async Task<ActionResult<EmergencyRequestResponse>> GetById(int id)
    {
        var staff = User.InAnyRole(OperationsAccess.CaseReaders);
        var requesterId = User.ActorId();
        var request = await _context.EmergencyRequests
            .AsNoTracking()
            .Where(r => r.Id == id && (staff || r.RequesterUserId == requesterId))
            .Select(r => new EmergencyRequestResponse
            {
                Id = r.Id,
                CrisisReportId = r.CrisisReportId,
                CrisisReportTitle = r.CrisisReport.Title,
                RequestType = r.RequestType,
                Description = r.Description,
                QuantityRequested = r.QuantityRequested,
                UnitOfMeasure = r.UnitOfMeasure,
                GNDivisionId = r.GNDivisionId,
                LocationDescription = r.LocationDescription,
                Latitude = r.Latitude,
                Longitude = r.Longitude,
                Priority = r.Priority,
                Status = r.Status,
                RequestedAt = r.RequestedAt,
                IsEscalated = r.IsEscalated,
                EscalationReason = r.EscalationReason,
                MergedIntoRequestId = r.MergedIntoRequestId
            })
            .FirstOrDefaultAsync();

        if (request == null)
        {
            return NotFound(new
            {
                message = "Emergency request not found."
            });
        }

        return Ok(request);
    }

    // POST: api/emergency-requests
    [HttpPost]
    public async Task<ActionResult<EmergencyRequestResponse>> Create(
        [FromBody] SaveEmergencyRequestRequest request)
    {
        if (decimal.Round(request.QuantityRequested, 2) != request.QuantityRequested)
            return BadRequest(new { message = "Quantity supports up to two decimal places." });
        if (request.Latitude.HasValue != request.Longitude.HasValue)
            return BadRequest(new { message = "Provide both latitude and longitude, or neither." });

        if (request.ClientRequestId == Guid.Empty)
            return BadRequest(new { message = "The device request identifier is invalid." });
        // An offline draft may be sent more than once (lost response, reconnect); return the original.
        if (request.ClientRequestId is { } clientId && await FindByClientIdAsync(clientId) is { } existingRequest)
            return Ok(existingRequest);

        var crisis = await _context.CrisisReports
            .FindAsync(request.CrisisReportId);

        if (crisis == null)
        {
            return BadRequest(new
            {
                message = "Crisis report does not exist."
            });
        }

        if (crisis.Status == "Closed")
            return BadRequest(new { message = "This crisis has been closed. Choose an active crisis." });

        if (request.GNDivisionId.HasValue)
        {
            var gnExists = await _context.GNDivisions
                .AnyAsync(g => g.Id == request.GNDivisionId.Value);

            if (!gnExists)
            {
                return BadRequest(new
                {
                    message = "GN Division does not exist."
                });
            }
        }

        var emergencyRequest = new EmergencyRequest
        {
            RequesterUserId = User.ActorId(),
            CrisisReportId = request.CrisisReportId,
            RequestType = request.RequestType.Trim(),
            Description = request.Description.Trim(),
            QuantityRequested = request.QuantityRequested,
            UnitOfMeasure = request.UnitOfMeasure.Trim(),
            GNDivisionId = request.GNDivisionId,
            LocationDescription = string.IsNullOrWhiteSpace(request.LocationDescription) ? null : request.LocationDescription.Trim(),
            Latitude = request.Latitude,
            Longitude = request.Longitude,
            Priority = request.Priority,
            Status = "Pending",
            RequestedAt = DateTime.UtcNow,
            ClientRequestId = request.ClientRequestId,
        };

        _context.EmergencyRequests.Add(emergencyRequest);

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException) when (request.ClientRequestId is { } racedId)
        {
            // Two copies of the same draft arrived together; the unique index kept only one.
            _context.ChangeTracker.Clear();
            if (await FindByClientIdAsync(racedId) is { } original) return Ok(original);
            throw;
        }

        var response = ToResponse(emergencyRequest, crisis.Title);

        return CreatedAtAction(
            nameof(GetById),
            new { id = emergencyRequest.Id },
            response
        );
    }

    private async Task<EmergencyRequestResponse?> FindByClientIdAsync(Guid clientId)
    {
        var requester = User.ActorId();
        var existing = await _context.EmergencyRequests.AsNoTracking().Include(r => r.CrisisReport)
            .SingleOrDefaultAsync(r => r.RequesterUserId == requester && r.ClientRequestId == clientId);
        return existing is null ? null : ToResponse(existing, existing.CrisisReport.Title);
    }

    // PUT: api/emergency-requests/1
    [HttpPut("{id:int}")]
    [Authorize(Roles = OperationsAccess.Cases)]
    public async Task<ActionResult<EmergencyRequestResponse>> Update(
        int id,
        [FromBody] SaveEmergencyRequestRequest request)
    {
        if (decimal.Round(request.QuantityRequested, 2) != request.QuantityRequested)
            return BadRequest(new { message = "Quantity supports up to two decimal places." });

        var existing = await _context.EmergencyRequests
            .FindAsync(id);

        if (existing == null)
        {
            return NotFound(new
            {
                message = "Emergency request not found."
            });
        }

        // Only pending requests can be edited.
        if (existing.Status != "Pending")
        {
            return Conflict(new
            {
                message = "Only pending emergency requests can be updated."
            });
        }

        var hasAllocations = await _context.ResourceAllocations
            .AnyAsync(a => a.EmergencyRequestId == id);

        if (hasAllocations || await _context.TriageRecommendations.AnyAsync(row => row.EmergencyRequestId == id))
        {
            return Conflict(new
            {
                message = "Cannot modify a request with allocations or a recorded assessment."
            });
        }

        var crisis = await _context.CrisisReports
            .FindAsync(request.CrisisReportId);

        if (crisis == null)
        {
            return BadRequest(new
            {
                message = "Crisis report does not exist."
            });
        }

        if (request.GNDivisionId.HasValue)
        {
            var gnExists = await _context.GNDivisions
                .AnyAsync(g => g.Id == request.GNDivisionId.Value);

            if (!gnExists)
            {
                return BadRequest(new
                {
                    message = "GN Division does not exist."
                });
            }
        }

        existing.CrisisReportId = request.CrisisReportId;
        existing.RequestType = request.RequestType.Trim();
        existing.Description = request.Description.Trim();
        existing.QuantityRequested = request.QuantityRequested;
        existing.UnitOfMeasure = request.UnitOfMeasure.Trim();
        existing.GNDivisionId = request.GNDivisionId;
        if (request.Latitude.HasValue != request.Longitude.HasValue)
            return BadRequest(new { message = "Provide both latitude and longitude, or neither." });
        existing.LocationDescription = string.IsNullOrWhiteSpace(request.LocationDescription) ? null : request.LocationDescription.Trim();
        existing.Latitude = request.Latitude;
        existing.Longitude = request.Longitude;
        existing.Priority = request.Priority;

        // Status and RequestedAt remain unchanged.
        try
        {
            await _context.SaveChangesAsync();
            return Ok(ToResponse(existing, crisis.Title));
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict(new { message = "This request changed. Refresh before editing it." });
        }
    }

    // DELETE: api/emergency-requests/1
    [HttpDelete("{id:int}")]
    [Authorize(Roles = OperationsAccess.Cases)]
    public async Task<IActionResult> Delete(int id)
    {
        var existing = await _context.EmergencyRequests
            .FindAsync(id);

        if (existing == null)
        {
            return NotFound(new
            {
                message = "Emergency request not found."
            });
        }

        if (existing.Status != "Pending")
        {
            return Conflict(new
            {
                message = "Only pending requests can be deleted."
            });
        }

        var hasAllocations = await _context.ResourceAllocations
            .AnyAsync(a => a.EmergencyRequestId == id);

        if (hasAllocations || await _context.TriageRecommendations.AnyAsync(row => row.EmergencyRequestId == id))
        {
            return Conflict(new
            {
                message = "Cannot delete a request with allocations or a recorded assessment."
            });
        }

        // Every request created through the application has at least its "Submitted" timeline entry, and
        // case history is never deleted, so such requests are cancelled instead of being removed.
        if (await _context.RequestHistory.AnyAsync(row => row.EmergencyRequestId == id)
            || await _context.RequestEvidence.AnyAsync(row => row.EmergencyRequestId == id)
            || await _context.CaseNotifications.AnyAsync(row => row.EmergencyRequestId == id))
        {
            return Conflict(new { message = "This request has a recorded case history, so it is kept. Cancel it with a reason instead." });
        }

        _context.EmergencyRequests.Remove(existing);

        try
        {
            await _context.SaveChangesAsync();
            return NoContent();
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict(new { message = "This request changed. Refresh before deleting it." });
        }
        catch (DbUpdateException ex) when (SqlErrors.IsForeignKeyViolation(ex))
        {
            // The case timeline (and any notices or evidence) reference the request; audit history is never deleted.
            return Conflict(new { message = "This request has a recorded case history, so it is kept. Cancel it with a reason instead." });
        }
    }

    private static EmergencyRequestResponse ToResponse(
        EmergencyRequest request,
        string crisisTitle)
    {
        return new EmergencyRequestResponse
        {
            Id = request.Id,
            CrisisReportId = request.CrisisReportId,
            CrisisReportTitle = crisisTitle,
            RequestType = request.RequestType,
            Description = request.Description,
            QuantityRequested = request.QuantityRequested,
            UnitOfMeasure = request.UnitOfMeasure,
            GNDivisionId = request.GNDivisionId,
            LocationDescription = request.LocationDescription,
            Latitude = request.Latitude,
            Longitude = request.Longitude,
            Priority = request.Priority,
            Status = request.Status,
            RequestedAt = request.RequestedAt,
            IsEscalated = request.IsEscalated,
            EscalationReason = request.EscalationReason,
            MergedIntoRequestId = request.MergedIntoRequestId
        };
    }
}

// Request DTO: client cannot set approval status.
public class SaveEmergencyRequestRequest
{
    [Range(1, int.MaxValue)]
    public int CrisisReportId { get; set; }

    [Required]
    [StringLength(30)]
    [RegularExpression("^(Food|Water|Medicine|Shelter|Rescue|Transport|Accessibility)$")]
    public string RequestType { get; set; } = string.Empty;

    [Required]
    [StringLength(2000)]
    public string Description { get; set; } = string.Empty;

    [Range(typeof(decimal), "0.01", "9999999999999999.99")]
    public decimal QuantityRequested { get; set; }

    [Required]
    [StringLength(30)]
    public string UnitOfMeasure { get; set; } = string.Empty;

    public int? GNDivisionId { get; set; }

    [StringLength(300)]
    public string? LocationDescription { get; set; }

    /// <summary>Optional coordinate; must fall within Sri Lanka.</summary>
    [Range(5.7, 10.1)]
    public double? Latitude { get; set; }

    [Range(79.4, 82.1)]
    public double? Longitude { get; set; }

    [Required]
    [RegularExpression("^(Low|Medium|High|Critical)$")]
    public string Priority { get; set; } = "Medium";

    /// <summary>Optional device-generated identifier that makes an offline resubmission idempotent.</summary>
    public Guid? ClientRequestId { get; set; }
}

// Safe response DTO without circular navigation properties.
public class EmergencyRequestResponse
{
    public int Id { get; set; }
    public int CrisisReportId { get; set; }
    public string CrisisReportTitle { get; set; } = string.Empty;
    public string RequestType { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public decimal QuantityRequested { get; set; }
    public string UnitOfMeasure { get; set; } = string.Empty;
    public int? GNDivisionId { get; set; }
    public string? LocationDescription { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public string Priority { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public DateTime RequestedAt { get; set; }
    public bool IsEscalated { get; set; }
    public string? EscalationReason { get; set; }
    public int? MergedIntoRequestId { get; set; }
}
