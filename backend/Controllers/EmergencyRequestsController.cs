
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;
using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianCrisis.Api.Controllers;

[ApiController]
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
    {
        var query = _context.EmergencyRequests.AsNoTracking();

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
                Priority = r.Priority,
                Status = r.Status,
                RequestedAt = r.RequestedAt
            })
            .ToListAsync();

        return Ok(requests);
    }

    // GET: api/emergency-requests/1
    [HttpGet("{id:int}")]
    public async Task<ActionResult<EmergencyRequestResponse>> GetById(int id)
    {
        var request = await _context.EmergencyRequests
            .AsNoTracking()
            .Where(r => r.Id == id)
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
                Priority = r.Priority,
                Status = r.Status,
                RequestedAt = r.RequestedAt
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

        var emergencyRequest = new EmergencyRequest
        {
            CrisisReportId = request.CrisisReportId,
            RequestType = request.RequestType.Trim(),
            Description = request.Description.Trim(),
            QuantityRequested = request.QuantityRequested,
            UnitOfMeasure = request.UnitOfMeasure.Trim(),
            GNDivisionId = request.GNDivisionId,
            Priority = request.Priority,
            Status = "Pending",
            RequestedAt = DateTime.UtcNow
        };

        _context.EmergencyRequests.Add(emergencyRequest);

        await _context.SaveChangesAsync();

        var response = ToResponse(emergencyRequest, crisis.Title);

        return CreatedAtAction(
            nameof(GetById),
            new { id = emergencyRequest.Id },
            response
        );
    }

    // PUT: api/emergency-requests/1
    [HttpPut("{id:int}")]
    public async Task<ActionResult<EmergencyRequestResponse>> Update(
        int id,
        [FromBody] SaveEmergencyRequestRequest request)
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

        if (hasAllocations)
        {
            return Conflict(new
            {
                message = "Cannot modify a request with linked allocations."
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
        existing.Priority = request.Priority;

        // Status and RequestedAt remain unchanged.
        await _context.SaveChangesAsync();

        return Ok(ToResponse(existing, crisis.Title));
    }

    // DELETE: api/emergency-requests/1
    [HttpDelete("{id:int}")]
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

        if (hasAllocations)
        {
            return Conflict(new
            {
                message = "Cannot delete a request with linked allocations."
            });
        }

        _context.EmergencyRequests.Remove(existing);

        await _context.SaveChangesAsync();

        return NoContent();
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
            Priority = request.Priority,
            Status = request.Status,
            RequestedAt = request.RequestedAt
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
    [RegularExpression("^(Food|Water|Medicine|Shelter|Rescue)$")]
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

    [Required]
    [RegularExpression("^(Low|Medium|High|Critical)$")]
    public string Priority { get; set; } = "Medium";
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
    public string Priority { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public DateTime RequestedAt { get; set; }
}
