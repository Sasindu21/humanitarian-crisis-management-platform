using HumanitarianCrisis.Api.Analytics;
using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Operations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianCrisis.Api.Controllers;

/// <summary>Provides aggregate, role-protected analytics for operational dashboards.</summary>
[ApiController]
[Authorize(Roles = OperationsAccess.Staff)]
[Route("api/operations-analytics")]
public sealed class OperationsAnalyticsController(
    ApplicationDbContext db,
    IOperationsAnalyticsService analytics,
    TimeProvider clock) : ControllerBase
{
    /// <summary>Returns database-backed crisis, resource, shelter, volunteer, donation and triage metrics.</summary>
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [EndpointSummary("Get aggregate operational analytics")]
    [EndpointDescription("Returns aggregate data only. Date and location filters apply to records with corresponding timestamps or recorded administrative locations; shelter, inventory and volunteer availability are current snapshots.")]
    [ProducesResponseType(typeof(OperationsAnalyticsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<OperationsAnalyticsResponse>> Get(
        [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to,
        [FromQuery] int? provinceId,
        [FromQuery] int? districtId,
        [FromQuery] string? reportStatus,
        CancellationToken cancellationToken)
    {
        var utcToday = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var start = from ?? utcToday.AddDays(-29);
        var end = to ?? utcToday;
        if (start > end)
            return BadRequest(new { message = "The start date must be on or before the end date." });
        if (end.DayNumber - start.DayNumber > 365)
            return BadRequest(new { message = "Choose a reporting period of 366 days or less." });
        if (end == DateOnly.MaxValue)
            return BadRequest(new { message = "The end date must be before 9999-12-31." });
        if (provinceId is <= 0 || districtId is <= 0)
            return BadRequest(new { message = "Province and district IDs must be positive." });
        if (reportStatus is { } status && status.Trim().Length > 40)
            return BadRequest(new { message = "Crisis report status must be 40 characters or fewer." });

        if (provinceId is int selectedProvince
            && !await db.Provinces.AsNoTracking().AnyAsync(row => row.Id == selectedProvince, cancellationToken))
            return BadRequest(new { message = "The selected province does not exist." });

        if (districtId is int selectedDistrict)
        {
            var districtProvince = await db.Districts.AsNoTracking()
                .Where(row => row.Id == selectedDistrict)
                .Select(row => (int?)row.ProvinceId)
                .SingleOrDefaultAsync(cancellationToken);
            if (districtProvince is null)
                return BadRequest(new { message = "The selected district does not exist." });
            if (provinceId is int parentProvince && districtProvince != parentProvince)
                return BadRequest(new { message = "The selected district does not belong to the selected province." });
        }

        var normalizedStatus = string.IsNullOrWhiteSpace(reportStatus)
            || string.Equals(reportStatus.Trim(), "All", StringComparison.OrdinalIgnoreCase)
            ? null
            : reportStatus.Trim();
        var filters = new OperationsAnalyticsFilter(start, end, provinceId, districtId, normalizedStatus);
        return Ok(await analytics.GetAsync(filters, cancellationToken));
    }
}
