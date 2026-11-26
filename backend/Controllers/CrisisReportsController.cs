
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
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class CrisisReportsController : ControllerBase
{
    private readonly ApplicationDbContext _context;

    public CrisisReportsController(ApplicationDbContext context)
    {
        _context = context;
    }

    // GET: api/crisis-reports
    [HttpGet]
    public async Task<ActionResult<IEnumerable<CrisisReportResponse>>> GetAll(CancellationToken cancellationToken)
    {
        var staff = User.InAnyRole(OperationsAccess.CaseReaders);
        var reports = await _context.CrisisReports
            .AsNoTracking()
            .OrderBy(r => r.Id)
            .Select(r => new CrisisReportResponse(
                r.Id, r.Title, staff ? r.Description : null, staff ? r.Location : null,
                r.CrisisType, r.Severity, r.Status, r.AffectedPeople, r.ReportedAt,
                r.ProvinceId, r.Province != null ? r.Province.NameEnglish : null,
                r.DistrictId, r.District != null ? r.District.NameEnglish : null))
            .ToListAsync(cancellationToken);

        return Ok(reports);
    }

    // GET: api/crisis-reports/1
    [HttpGet("{id:int}")]
    public async Task<ActionResult<CrisisReportResponse>> GetById(int id, CancellationToken cancellationToken)
    {
        var staff = User.InAnyRole(OperationsAccess.CaseReaders);
        var report = await _context.CrisisReports
            .AsNoTracking()
            .Where(r => r.Id == id)
            .Select(r => new CrisisReportResponse(
                r.Id, r.Title, staff ? r.Description : null, staff ? r.Location : null,
                r.CrisisType, r.Severity, r.Status, r.AffectedPeople, r.ReportedAt,
                r.ProvinceId, r.Province != null ? r.Province.NameEnglish : null,
                r.DistrictId, r.District != null ? r.District.NameEnglish : null))
            .FirstOrDefaultAsync(cancellationToken);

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
    public async Task<ActionResult<CrisisReportResponse>> Create(
        [FromBody] CreateCrisisReportRequest request,
        CancellationToken cancellationToken)
    {
        if (await AreaErrorAsync(request, cancellationToken) is { } areaError) return BadRequest(new { message = areaError });
        var report = new CrisisReport
        {
            Title = request.Title.Trim(),
            Description = request.Description.Trim(),
            Location = request.Location.Trim(),
            CrisisType = request.CrisisType.Trim(),
            Severity = request.Severity,
            Status = "Pending",
            AffectedPeople = request.AffectedPeople,
            ReportedAt = DateTime.UtcNow,
            ProvinceId = request.ProvinceId,
            DistrictId = request.DistrictId,
        };

        _context.CrisisReports.Add(report);
        await _context.SaveChangesAsync(cancellationToken);
        await LoadAreaAsync(report, cancellationToken);

        return CreatedAtAction(
            nameof(GetById),
            new { id = report.Id },
            ToResponse(report, includePrivateDetails: true)
        );
    }

    // PUT: api/crisis-reports/1
    [HttpPut("{id:int}")]
    [Authorize(Roles = OperationsAccess.Cases)]
    public async Task<ActionResult<CrisisReportResponse>> Update(
        int id,
        [FromBody] CreateCrisisReportRequest request,
        CancellationToken cancellationToken)
    {
        var report = await _context.CrisisReports
            .SingleOrDefaultAsync(r => r.Id == id, cancellationToken);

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
        if (await AreaErrorAsync(request, cancellationToken) is { } areaError) return BadRequest(new { message = areaError });
        report.ProvinceId = request.ProvinceId;
        report.DistrictId = request.DistrictId;

        // Preserve original status and reporting date.
        await _context.SaveChangesAsync(cancellationToken);
        await LoadAreaAsync(report, cancellationToken);

        return Ok(ToResponse(report, includePrivateDetails: true));
    }

    // PUT: api/crisis-reports/1/status
    [HttpPut("{id:int}/status")]
    [Authorize(Roles = OperationsAccess.Cases)]
    [EndpointSummary("Move a crisis event through its lifecycle: Pending, Active, Contained or Closed")]
    public async Task<ActionResult<CrisisReportResponse>> UpdateStatus(
        int id, [FromBody] CrisisStatusRequest request, CancellationToken cancellationToken)
    {
        var report = await _context.CrisisReports.Include(r => r.Province).Include(r => r.District)
            .SingleOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (report == null) return NotFound(new { message = "Crisis report not found." });
        if (request.Status == "Closed")
        {
            var open = await _context.EmergencyRequests.CountAsync(r => r.CrisisReportId == id
                && (r.Status == "Pending" || r.Status == "Approved" || r.Status == "InProgress"), cancellationToken);
            if (open > 0)
                return Conflict(new { message = $"Resolve or cancel the {open} open assistance request(s) before closing this crisis." });
        }
        report.Status = request.Status;
        await _context.SaveChangesAsync(cancellationToken);
        return Ok(ToResponse(report, includePrivateDetails: true));
    }

    private async Task LoadAreaAsync(CrisisReport report, CancellationToken ct)
    {
        await _context.Entry(report).Reference(r => r.Province).LoadAsync(ct);
        await _context.Entry(report).Reference(r => r.District).LoadAsync(ct);
    }

    private async Task<string?> AreaErrorAsync(CreateCrisisReportRequest request, CancellationToken ct)
    {
        if (request.DistrictId is { } districtId)
        {
            var provinceOfDistrict = await _context.Districts.AsNoTracking().Where(d => d.Id == districtId)
                .Select(d => (int?)d.ProvinceId).SingleOrDefaultAsync(ct);
            if (provinceOfDistrict is null) return "District does not exist.";
            if (request.ProvinceId is null) request.ProvinceId = provinceOfDistrict;
            else if (request.ProvinceId != provinceOfDistrict) return "The district is not in the selected province.";
        }
        if (request.ProvinceId is { } provinceId && !await _context.Provinces.AnyAsync(p => p.Id == provinceId, ct))
            return "Province does not exist.";
        return null;
    }

    // DELETE: api/crisis-reports/1
    [HttpDelete("{id:int}")]
    [Authorize(Roles = OperationsAccess.Cases)]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var report = await _context.CrisisReports
            .SingleOrDefaultAsync(r => r.Id == id, cancellationToken);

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
                .AnyAsync(r => r.CrisisReportId == id, cancellationToken);

        if (hasEmergencyRequests)
        {
            return Conflict(new
            {
                message =
                    "Cannot delete a crisis report with linked emergency requests."
            });
        }

        _context.CrisisReports.Remove(report);
        await _context.SaveChangesAsync(cancellationToken);

        return NoContent();
    }

    private static CrisisReportResponse ToResponse(CrisisReport report, bool includePrivateDetails) =>
        new(report.Id, report.Title,
            includePrivateDetails ? report.Description : null,
            includePrivateDetails ? report.Location : null,
            report.CrisisType, report.Severity, report.Status, report.AffectedPeople, report.ReportedAt,
            report.ProvinceId, report.Province?.NameEnglish, report.DistrictId, report.District?.NameEnglish);
}

/// <summary>Represents a crisis report with private description and location withheld from non-staff.</summary>
public sealed record CrisisReportResponse(
    int Id,
    string Title,
    string? Description,
    string? Location,
    string CrisisType,
    string Severity,
    string Status,
    int AffectedPeople,
    DateTime ReportedAt,
    int? ProvinceId = null,
    string? ProvinceName = null,
    int? DistrictId = null,
    string? DistrictName = null);

public sealed class CrisisStatusRequest
{
    [Required]
    [RegularExpression("^(Pending|Active|Contained|Closed)$")]
    public string Status { get; set; } = string.Empty;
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

    /// <summary>Optional operational area. When only a district is given, its province is filled in.</summary>
    [Range(1, int.MaxValue)]
    public int? ProvinceId { get; set; }

    [Range(1, int.MaxValue)]
    public int? DistrictId { get; set; }
}
