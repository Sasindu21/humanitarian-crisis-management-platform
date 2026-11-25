using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Operations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianCrisis.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/map")]
public sealed class MapDataController(ApplicationDbContext db) : ControllerBase
{
    [HttpGet("incidents")]
    [EndpointSummary("Return district-level active incident summaries without citizen locations or descriptions")]
    public async Task<ActionResult<IReadOnlyList<IncidentMapEntry>>> Incidents(
        [FromQuery] string? districtCode, [FromQuery] string? crisisType, CancellationToken ct)
    {
        var query = db.EmergencyRequests.AsNoTracking()
            .Where(row => row.GNDivisionId.HasValue && row.GNDivision!.IsOfficiallyVerified
                && row.GNDivision.DSDivision.IsOfficiallyVerified
                && row.CrisisReport.Status == "Active");
        if (!string.IsNullOrWhiteSpace(districtCode))
            query = query.Where(row => row.GNDivision!.DSDivision.District.Code == districtCode);
        if (!string.IsNullOrWhiteSpace(crisisType))
            query = query.Where(row => row.CrisisReport.CrisisType == crisisType);

        var incidents = await query.Select(row => new IncidentDistrictRow(
                row.CrisisReportId, row.CrisisReport.CrisisType, row.CrisisReport.Severity,
                row.GNDivision!.DSDivision.District.Code, row.GNDivision.DSDivision.District.NameEnglish))
            .Distinct()
            .ToListAsync(ct);

        var result = incidents.GroupBy(row => new { row.DistrictCode, row.DistrictName })
            .Select(group => new IncidentMapEntry(
                group.Key.DistrictCode,
                group.Key.DistrictName,
                group.Select(row => row.CrisisReportId).Distinct().Count(),
                group.OrderByDescending(row => SeverityRank(row.Severity)).First().Severity,
                group.Select(row => row.CrisisType).Distinct().Order().ToArray()))
            .OrderBy(row => row.DistrictName)
            .ToArray();
        return Ok(result);
    }

    [HttpGet("shelters")]
    [EndpointSummary("Return public-coordinate shelters and remaining capacity")]
    public async Task<ActionResult<IReadOnlyList<ShelterMapEntry>>> Shelters(CancellationToken ct) =>
        Ok(await db.Shelters.AsNoTracking()
            .Where(row => row.Latitude.HasValue && row.Longitude.HasValue)
            .OrderBy(row => row.District).ThenBy(row => row.Name)
            .Select(row => new ShelterMapEntry(row.Id, row.Name, row.District, row.Latitude!.Value,
                row.Longitude!.Value, row.Capacity - row.Occupied, row.Accessibility))
            .ToListAsync(ct));

    [HttpGet("resources")]
    [EndpointSummary("Return public collection points or staff-only mapped stock details")]
    public async Task<ActionResult<IReadOnlyList<ResourceMapEntry>>> Resources(CancellationToken ct)
    {
        var staff = User.InAnyRole(OperationsAccess.Logistics);
        var query = db.ResourceInventories.AsNoTracking()
            .Where(row => row.Latitude.HasValue && row.Longitude.HasValue);
        if (!staff) query = query.Where(row => row.IsPublicLocation);
        var resources = await query.OrderBy(row => row.StorageLocation)
            .Select(row => new ResourceMapEntry(
                row.Id,
                staff ? row.StorageLocation : "Public collection point",
                row.GNDivision == null || !row.GNDivision.IsOfficiallyVerified
                    || !row.GNDivision.DSDivision.IsOfficiallyVerified
                    ? null : row.GNDivision.DSDivision.District.NameEnglish,
                row.GNDivision == null || !row.GNDivision.IsOfficiallyVerified
                    || !row.GNDivision.DSDivision.IsOfficiallyVerified
                    ? null : row.GNDivision.DSDivision.District.Code,
                row.Latitude!.Value,
                row.Longitude!.Value,
                staff ? row.ResourceType.NameEnglish : null,
                staff ? row.QuantityAvailable : null,
                staff ? row.ResourceType.UnitOfMeasure : null))
            .ToListAsync(ct);
        return Ok(resources);
    }

    private static int SeverityRank(string severity) => severity switch
    {
        "Critical" => 4,
        "High" => 3,
        "Medium" => 2,
        "Low" => 1,
        _ => 0
    };

    private sealed record IncidentDistrictRow(
        int CrisisReportId, string CrisisType, string Severity, string DistrictCode, string DistrictName);

    /// <summary>An anonymized, district-level active incident summary for the map.</summary>
    public sealed record IncidentMapEntry(
        string DistrictCode, string DistrictName, int IncidentCount, string Severity, IReadOnlyList<string> CrisisTypes);

    /// <summary>A shelter map entry containing public coordinates and remaining capacity only.</summary>
    public sealed record ShelterMapEntry(
        int Id, string Name, string District, double Latitude, double Longitude,
        int AvailableCapacity, string Suitability);

    /// <summary>A collection-point entry; stock values are returned to staff only.</summary>
    public sealed record ResourceMapEntry(
        int Id, string Name, string? District, string? DistrictCode, double Latitude, double Longitude,
        string? ResourceName, decimal? QuantityAvailable, string? UnitOfMeasure);
}
