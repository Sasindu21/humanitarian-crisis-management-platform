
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
[Route("api/crisis-reports")]
public class CrisisReportsController : ControllerBase
{
    private readonly ApplicationDbContext _context;

    public CrisisReportsController(ApplicationDbContext context)
    {
        _context = context;
    }

    // GET: api/crisis-reports
    [HttpGet]
    public async Task<ActionResult<IEnumerable<CrisisReport>>> GetAll()
    {
        var reports = await _context.CrisisReports
            .AsNoTracking()
            .OrderBy(r => r.Id)
            .ToListAsync();

        return Ok(reports);
    }

    // GET: api/crisis-reports/1
    [HttpGet("{id:int}")]
    public async Task<ActionResult<CrisisReport>> GetById(int id)
    {
        var report = await _context.CrisisReports
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == id);

        if (report == null)
        {
            return NotFound(new
            {
                message = "Crisis report not found."
            });
        }

        return Ok(report);
    }

    // POST: api/crisis-reports
    [HttpPost]
    public async Task<ActionResult<CrisisReport>> Create(
        [FromBody] CreateCrisisReportRequest request)
    {
        var report = new CrisisReport
        {
            Title = request.Title.Trim(),
            Description = request.Description.Trim(),
            Location = request.Location.Trim(),
            CrisisType = request.CrisisType.Trim(),
            Severity = request.Severity,
            Status = "Pending",
            AffectedPeople = request.AffectedPeople,
            ReportedAt = DateTime.UtcNow
        };

        _context.CrisisReports.Add(report);
        await _context.SaveChangesAsync();

        return CreatedAtAction(
            nameof(GetById),
            new { id = report.Id },
            report
        );
    }

    // PUT: api/crisis-reports/1
    [HttpPut("{id:int}")]
    [Authorize(Roles = OperationsAccess.Staff)]
    public async Task<ActionResult<CrisisReport>> Update(
        int id,
        [FromBody] CreateCrisisReportRequest request)
    {
        var report = await _context.CrisisReports
            .FindAsync(id);

        if (report == null)
        {
            return NotFound(new
            {
                message = "Crisis report not found."
            });
        }

        report.Title = request.Title.Trim();
        report.Description = request.Description.Trim();
        report.Location = request.Location.Trim();
        report.CrisisType = request.CrisisType.Trim();
        report.Severity = request.Severity;
        report.AffectedPeople = request.AffectedPeople;

        // Preserve original status and reporting date.
        await _context.SaveChangesAsync();

        return Ok(report);
    }

    // DELETE: api/crisis-reports/1
    [HttpDelete("{id:int}")]
    [Authorize(Roles = OperationsAccess.Staff)]
    public async Task<IActionResult> Delete(int id)
    {
        var report = await _context.CrisisReports
            .FindAsync(id);

        if (report == null)
        {
            return NotFound(new
            {
                message = "Crisis report not found."
            });
        }

        // Prevent deletion when emergency requests
        // depend on this crisis report.
        var hasEmergencyRequests =
            await _context.EmergencyRequests
                .AnyAsync(r => r.CrisisReportId == id);

        if (hasEmergencyRequests)
        {
            return Conflict(new
            {
                message =
                    "Cannot delete a crisis report with linked emergency requests."
            });
        }

        _context.CrisisReports.Remove(report);
        await _context.SaveChangesAsync();

        return NoContent();
    }
}

// Request DTO for creating and updating crisis reports.
public class CreateCrisisReportRequest
{
    [Required]
    [StringLength(150)]
    public string Title { get; set; } = string.Empty;

    [Required]
    [StringLength(2000)]
    public string Description { get; set; } = string.Empty;

    [Required]
    [StringLength(200)]
    public string Location { get; set; } = string.Empty;

    [Required]
    [StringLength(100)]
    public string CrisisType { get; set; } = string.Empty;

    [Required]
    [RegularExpression("^(Low|Medium|High|Critical)$")]
    public string Severity { get; set; } = "Medium";

    [Range(0, int.MaxValue)]
    public int AffectedPeople { get; set; }
}
