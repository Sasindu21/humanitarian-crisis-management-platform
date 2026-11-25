using System.Globalization;
using System.Text;
using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Operations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianCrisis.Api.Controllers;

/// <summary>Downloadable CSV reports without personal data.</summary>
[ApiController]
[Route("api/reports")]
public sealed class ReportsController(ApplicationDbContext db, TimeProvider clock) : ControllerBase
{
    [HttpGet("requests.csv")]
    [Authorize(Roles = OperationsAccess.CaseReaders)]
    [EndpointSummary("Assistance requests (no descriptions or requester details)")]
    public async Task<IActionResult> Requests(CancellationToken ct)
    {
        var rows = await db.EmergencyRequests.AsNoTracking().OrderBy(row => row.Id)
            .Select(row => new
            {
                row.Id, row.RequestedAt, row.RequestType, row.Priority, row.Status, row.QuantityRequested, row.UnitOfMeasure,
                District = row.GNDivision == null ? null : row.GNDivision.DSDivision.District.NameEnglish,
                Crisis = row.CrisisReport.Title,
            })
            .ToListAsync(ct);
        return Csv("humanaid-requests",
            ["Request", "Requested (UTC)", "Type", "Priority", "Status", "Quantity", "Unit", "District", "Crisis"],
            rows.Select(row => new object?[] { row.Id, row.RequestedAt, row.RequestType, row.Priority, row.Status,
                row.QuantityRequested, row.UnitOfMeasure, row.District, row.Crisis }));
    }

    [HttpGet("coverage.csv")]
    [Authorize(Roles = OperationsAccess.Staff)]
    [EndpointSummary("Geographical service coverage by district")]
    public async Task<IActionResult> Coverage(CancellationToken ct)
    {
        string[] open = ["Pending", "Approved", "InProgress"];
        var districts = await db.Districts.AsNoTracking().OrderBy(row => row.NameEnglish)
            .Select(row => new { row.Id, row.NameEnglish, Province = row.Province.NameEnglish }).ToListAsync(ct);
        var requests = await db.EmergencyRequests.AsNoTracking()
            .Where(row => open.Contains(row.Status) && row.GNDivisionId != null)
            .GroupBy(row => row.GNDivision!.DSDivision.DistrictId)
            .Select(group => new { DistrictId = group.Key, Open = group.Count(), Critical = group.Count(row => row.Priority == "Critical") })
            .ToDictionaryAsync(row => row.DistrictId, ct);
        var shelters = await db.Shelters.AsNoTracking().ToListAsync(ct);
        var stockSites = await db.ResourceInventories.AsNoTracking()
            .Where(row => row.GNDivisionId != null && row.QuantityAvailable > 0)
            .GroupBy(row => row.GNDivision!.DSDivision.DistrictId)
            .Select(group => new { DistrictId = group.Key, Sites = group.Count() })
            .ToDictionaryAsync(row => row.DistrictId, row => row.Sites, ct);

        var lines = districts.Select(district =>
        {
            var inDistrict = shelters.Where(row => row.District.Equals(district.NameEnglish, StringComparison.OrdinalIgnoreCase)).ToList();
            requests.TryGetValue(district.Id, out var demand);
            return new object?[]
            {
                district.Province, district.NameEnglish, demand?.Open ?? 0, demand?.Critical ?? 0,
                inDistrict.Count, inDistrict.Sum(row => row.Capacity - row.Occupied), stockSites.GetValueOrDefault(district.Id),
                (demand?.Open ?? 0) > 0 && inDistrict.Count == 0 && stockSites.GetValueOrDefault(district.Id) == 0 ? "Gap" : "",
            };
        });
        return Csv("humanaid-coverage",
            ["Province", "District", "Open requests", "Critical open", "Shelters", "Available places", "Stock sites", "Coverage gap"],
            lines);
    }

    private FileContentResult Csv(string name, string[] header, IEnumerable<object?[]> rows)
    {
        var builder = new StringBuilder();
        builder.AppendLine(string.Join(',', header.Select(Escape)));
        foreach (var row in rows) builder.AppendLine(string.Join(',', row.Select(value => Escape(Format(value)))));
        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(builder.ToString())).ToArray();
        return File(bytes, "text/csv; charset=utf-8", $"{name}-{clock.GetUtcNow():yyyyMMdd}.csv");
    }

    private static string Format(object? value) => value switch
    {
        null => "",
        DateTime date => date.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? "",
    };

    /// <summary>Quotes CSV values and neutralises spreadsheet formula injection.</summary>
    public static string Escape(string value)
    {
        if (value.Length > 0 && "=+-@\t\r".Contains(value[0]) && !decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out _))
            value = "'" + value;
        return value.IndexOfAny([',', '"', '\n', '\r']) >= 0 || value.StartsWith('\'')
            ? $"\"{value.Replace("\"", "\"\"")}\""
            : value;
    }
}
