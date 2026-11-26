using System.ComponentModel.DataAnnotations;
using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianCrisis.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/locations")]
public sealed class AdministrativeLocationsController(ApplicationDbContext db) : ControllerBase
{
    // The database default collation (SQL_Latin1_General_CP1_CI_AS) ignores Sinhala vowel signs and the hal kirima,
    // so a Sinhala search for වැල්ලවත්ත also matched වලව්වත්ත. Sinhala/Tamil name searches use a Unicode-aware
    // collation on SQL Server instead.
    private const string UnicodeAwareCollation = "Latin1_General_100_CI_AS";

    private static readonly (string Code, string Name)[] OfficialProvinces =
    [
        ("LK-1", "Western"), ("LK-2", "Central"), ("LK-3", "Southern"),
        ("LK-4", "Northern"), ("LK-5", "Eastern"), ("LK-6", "North Western"),
        ("LK-7", "North Central"), ("LK-8", "Uva"), ("LK-9", "Sabaragamuwa")
    ];

    private static readonly (string Code, string Name, string ProvinceCode)[] OfficialDistricts =
    [
        ("LK-11", "Colombo", "LK-1"), ("LK-12", "Gampaha", "LK-1"), ("LK-13", "Kalutara", "LK-1"),
        ("LK-21", "Kandy", "LK-2"), ("LK-22", "Matale", "LK-2"), ("LK-23", "Nuwara Eliya", "LK-2"),
        ("LK-31", "Galle", "LK-3"), ("LK-32", "Matara", "LK-3"), ("LK-33", "Hambantota", "LK-3"),
        ("LK-41", "Jaffna", "LK-4"), ("LK-42", "Kilinochchi", "LK-4"), ("LK-43", "Mannar", "LK-4"),
        ("LK-44", "Vavuniya", "LK-4"), ("LK-45", "Mullaitivu", "LK-4"),
        ("LK-51", "Batticaloa", "LK-5"), ("LK-52", "Ampara", "LK-5"), ("LK-53", "Trincomalee", "LK-5"),
        ("LK-61", "Kurunegala", "LK-6"), ("LK-62", "Puttalam", "LK-6"),
        ("LK-71", "Anuradhapura", "LK-7"), ("LK-72", "Polonnaruwa", "LK-7"),
        ("LK-81", "Badulla", "LK-8"), ("LK-82", "Monaragala", "LK-8"),
        ("LK-91", "Ratnapura", "LK-9"), ("LK-92", "Kegalle", "LK-9")
    ];

    [HttpGet("provinces")]
    [EndpointSummary("List the imported Sri Lankan provinces")]
    public async Task<ActionResult<IReadOnlyList<ProvinceResponse>>> Provinces(CancellationToken ct) =>
        Ok(await db.Provinces.AsNoTracking().OrderBy(row => row.NameEnglish)
            .Select(row => new ProvinceResponse(row.Id, row.Code, row.NameEnglish, row.NameSinhala, row.NameTamil))
            .ToListAsync(ct));

    [HttpGet("districts")]
    [EndpointSummary("List districts, optionally filtered by province")]
    public async Task<ActionResult<IReadOnlyList<DistrictResponse>>> Districts(
        [FromQuery] int? provinceId, CancellationToken ct)
    {
        var query = db.Districts.AsNoTracking().AsQueryable();
        if (provinceId.HasValue) query = query.Where(row => row.ProvinceId == provinceId.Value);
        return Ok(await query.OrderBy(row => row.NameEnglish)
            .Select(row => new DistrictResponse(row.Id, row.Code, row.NameEnglish, row.NameSinhala,
                row.NameTamil, row.ProvinceId, row.Province.NameEnglish))
            .ToListAsync(ct));
    }

    [HttpGet("ds-divisions")]
    [EndpointSummary("List verified DS divisions, or all entries for administrators")]
    public async Task<ActionResult<IReadOnlyList<DSDivisionResponse>>> DSDivisions(
        [FromQuery] int? districtId, [FromQuery] string? search, CancellationToken ct)
    {
        var query = db.DSDivisions.AsNoTracking().AsQueryable();
        if (!User.IsInRole("Admin")) query = query.Where(row => row.IsOfficiallyVerified);
        if (districtId.HasValue) query = query.Where(row => row.DistrictId == districtId.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = db.Database.IsSqlServer()
                ? query.Where(row => row.Code.Contains(term) || row.NameEnglish.Contains(term)
                    || EF.Functions.Collate(row.NameSinhala, UnicodeAwareCollation).Contains(term)
                    || EF.Functions.Collate(row.NameTamil, UnicodeAwareCollation).Contains(term))
                : query.Where(row => row.Code.Contains(term) || row.NameEnglish.Contains(term)
                    || row.NameSinhala.Contains(term) || row.NameTamil.Contains(term));
        }

        return Ok(await query.OrderBy(row => row.NameEnglish)
            .Select(row => new DSDivisionResponse(row.Id, row.Code, row.NameEnglish, row.NameSinhala,
                row.NameTamil, row.DistrictId, row.District.Code, row.District.NameEnglish,
                row.IsOfficiallyVerified, row.OfficialSourceUrl, row.VerifiedAt))
            .ToListAsync(ct));
    }

    [HttpGet("ds-divisions/{id:int}")]
    [EndpointSummary("Get a verified DS division or an administrator-visible review record")]
    public async Task<ActionResult<DSDivisionResponse>> GetDSDivision(int id, CancellationToken ct)
    {
        var query = db.DSDivisions.AsNoTracking().Where(row => row.Id == id);
        if (!User.IsInRole("Admin")) query = query.Where(row => row.IsOfficiallyVerified);
        var response = await query.Select(row => new DSDivisionResponse(row.Id, row.Code, row.NameEnglish,
            row.NameSinhala, row.NameTamil, row.DistrictId, row.District.Code, row.District.NameEnglish,
            row.IsOfficiallyVerified, row.OfficialSourceUrl, row.VerifiedAt)).SingleOrDefaultAsync(ct);
        return response is null ? NotFound() : Ok(response);
    }

    [HttpGet("gn-divisions")]
    [EndpointSummary("List verified GN divisions, or all entries for administrators")]
    public async Task<ActionResult<IReadOnlyList<GNDivisionResponse>>> GNDivisions(
        [FromQuery] int? dsDivisionId, [FromQuery] string? search, CancellationToken ct)
    {
        var query = db.GNDivisions.AsNoTracking().AsQueryable();
        if (!User.IsInRole("Admin"))
            query = query.Where(row => row.IsOfficiallyVerified && row.DSDivision.IsOfficiallyVerified);
        if (dsDivisionId.HasValue) query = query.Where(row => row.DSDivisionId == dsDivisionId.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = db.Database.IsSqlServer()
                ? query.Where(row => row.Code.Contains(term) || row.NameEnglish.Contains(term)
                    || (row.NameSinhala != null && EF.Functions.Collate(row.NameSinhala, UnicodeAwareCollation).Contains(term))
                    || (row.NameTamil != null && EF.Functions.Collate(row.NameTamil, UnicodeAwareCollation).Contains(term)))
                : query.Where(row => row.Code.Contains(term) || row.NameEnglish.Contains(term)
                    || (row.NameSinhala != null && row.NameSinhala.Contains(term))
                    || (row.NameTamil != null && row.NameTamil.Contains(term)));
        }

        return Ok(await query.OrderBy(row => row.NameEnglish)
            .Select(row => new GNDivisionResponse(row.Id, row.Code, row.NameEnglish, row.NameSinhala,
                row.NameTamil, row.DSDivisionId, row.DSDivision.Code, row.DSDivision.NameEnglish,
                row.DSDivision.District.Code, row.DSDivision.District.NameEnglish,
                row.IsOfficiallyVerified, row.OfficialSourceUrl, row.VerifiedAt))
            .ToListAsync(ct));
    }

    [HttpGet("gn-divisions/{id:int}")]
    [EndpointSummary("Get a verified GN division or an administrator-visible review record")]
    public async Task<ActionResult<GNDivisionResponse>> GetGNDivision(int id, CancellationToken ct)
    {
        var query = db.GNDivisions.AsNoTracking().Where(row => row.Id == id);
        if (!User.IsInRole("Admin"))
            query = query.Where(row => row.IsOfficiallyVerified && row.DSDivision.IsOfficiallyVerified);
        var response = await query.Select(row => new GNDivisionResponse(row.Id, row.Code, row.NameEnglish,
            row.NameSinhala, row.NameTamil, row.DSDivisionId, row.DSDivision.Code,
            row.DSDivision.NameEnglish, row.DSDivision.District.Code, row.DSDivision.District.NameEnglish,
            row.IsOfficiallyVerified, row.OfficialSourceUrl, row.VerifiedAt)).SingleOrDefaultAsync(ct);
        return response is null ? NotFound() : Ok(response);
    }

    [HttpPost("import-official-baseline")]
    [Authorize(Roles = "Admin")]
    [EndpointSummary("Import missing official provinces and districts and fill missing Sinhala/Tamil names (DCS Statistical Abstract 2023, Table 1.2) without overwriting recorded names")]
    public async Task<ActionResult<ImportBaselineResponse>> ImportOfficialBaseline(CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var provinces = await db.Provinces.ToDictionaryAsync(row => row.Code, ct);
        foreach (var (code, name) in OfficialProvinces)
        {
            if (!provinces.ContainsKey(code))
            {
                var province = new Province { Code = code, NameEnglish = name };
                db.Provinces.Add(province);
                provinces.Add(code, province);
            }
            // Fill only missing Sinhala/Tamil names from the cited official source; never overwrite a recorded name.
            var (provinceSinhala, provinceTamil) = OfficialAdministrativeNames.ByCode[code];
            if (string.IsNullOrWhiteSpace(provinces[code].NameSinhala)) provinces[code].NameSinhala = provinceSinhala;
            if (string.IsNullOrWhiteSpace(provinces[code].NameTamil)) provinces[code].NameTamil = provinceTamil;
        }

        await db.SaveChangesAsync(ct);
        var existingDistricts = await db.Districts.ToDictionaryAsync(row => row.Code, StringComparer.OrdinalIgnoreCase, ct);
        foreach (var (code, name, provinceCode) in OfficialDistricts)
        {
            var (sinhala, tamil) = OfficialAdministrativeNames.ByCode[code];
            if (existingDistricts.TryGetValue(code, out var existing))
            {
                if (string.IsNullOrWhiteSpace(existing.NameSinhala)) existing.NameSinhala = sinhala;
                if (string.IsNullOrWhiteSpace(existing.NameTamil)) existing.NameTamil = tamil;
                continue;
            }
            db.Districts.Add(new District
            {
                Code = code,
                NameEnglish = name,
                NameSinhala = sinhala,
                NameTamil = tamil,
                ProvinceId = provinces[provinceCode].Id
            });
        }

        await db.SaveChangesAsync(ct);
        var provinceCount = await db.Provinces.CountAsync(ct);
        var districtCount = await db.Districts.CountAsync(ct);
        await transaction.CommitAsync(ct);
        return Ok(new ImportBaselineResponse(OfficialProvinces.Length, OfficialDistricts.Length,
            provinceCount, districtCount));
    }

    [HttpPost("import-ds-gn-reference")]
    [Authorize(Roles = "Admin")]
    [EndpointSummary("Import missing DS and GN divisions from the bundled Survey Department COD-AB v03 dataset")]
    public async Task<IActionResult> ImportDsGnReference(
        [FromServices] AdministrativeReferenceImporter importer, CancellationToken ct)
    {
        var result = await importer.ImportAsync(User.FindFirst("sub")?.Value ?? "unknown", ct: ct);
        if (result.UnmatchedDistricts.Count > 0)
            return Conflict(new
            {
                message = "Import the official provinces and districts first; these districts are missing.",
                result.UnmatchedDistricts,
            });
        return Ok(new
        {
            result.DsInserted, result.GnInserted, result.GnUnverified, result.DsExisting, result.GnExisting, result.GnTamilFilled,
            source = AdministrativeReferenceImporter.SourceUrl,
            tamilSource = GnTamilNameReference.SourceUrl,
            note = "GN Tamil names come from the Ministry of Home Affairs LIFe code register where the code, DS and English or Sinhala name match; other GN divisions show their English name. Divisions with conflicting Sinhala names are unverified until reviewed.",
        });
    }

    [HttpPost("ds-divisions")]
    [Authorize(Roles = "Admin")]
    [EndpointSummary("Add a source-cited DS division for administrator verification")]
    public async Task<ActionResult<DSDivisionResponse>> CreateDSDivision(
        CreateDSDivisionRequest input, CancellationToken ct)
    {
        if (!IsOfficialSource(input.OfficialSourceUrl))
            return BadRequest(new { message = "Use an HTTPS source hosted on an official .gov.lk domain." });
        if (!await db.Districts.AnyAsync(row => row.Id == input.DistrictId, ct))
            return BadRequest(new { message = "Choose a district from the imported directory." });
        if (await db.DSDivisions.AnyAsync(row => row.DistrictId == input.DistrictId && row.Code == input.Code.Trim(), ct))
            return Conflict(new { message = "That DS division code already exists in this district." });

        var division = new DSDivision
        {
            DistrictId = input.DistrictId,
            Code = input.Code.Trim(),
            NameEnglish = input.NameEnglish.Trim(),
            NameSinhala = input.NameSinhala.Trim(),
            NameTamil = input.NameTamil.Trim(),
            OfficialSourceUrl = input.OfficialSourceUrl.Trim()
        };
        db.DSDivisions.Add(division);
        await db.SaveChangesAsync(ct);
        return CreatedAtAction(nameof(GetDSDivision), new { id = division.Id },
            await GetDSResponse(division.Id, ct));
    }

    [HttpPut("ds-divisions/{id:int}")]
    [Authorize(Roles = "Admin")]
    [EndpointSummary("Edit a DS division and return it to the unverified review queue")]
    public async Task<ActionResult<DSDivisionResponse>> UpdateDSDivision(
        int id, UpdateDSDivisionRequest input, CancellationToken ct)
    {
        if (!IsOfficialSource(input.OfficialSourceUrl))
            return BadRequest(new { message = "Use an HTTPS source hosted on an official .gov.lk domain." });
        if (!await db.Districts.AnyAsync(row => row.Id == input.DistrictId, ct))
            return BadRequest(new { message = "Choose a district from the imported directory." });
        var division = await db.DSDivisions.SingleOrDefaultAsync(row => row.Id == id, ct);
        if (division is null) return NotFound();
        if (await db.DSDivisions.AnyAsync(row => row.Id != id && row.DistrictId == input.DistrictId
                && row.Code == input.Code.Trim(), ct))
            return Conflict(new { message = "That DS division code already exists in this district." });

        division.DistrictId = input.DistrictId;
        division.Code = input.Code.Trim();
        division.NameEnglish = input.NameEnglish.Trim();
        division.NameSinhala = input.NameSinhala.Trim();
        division.NameTamil = input.NameTamil.Trim();
        division.OfficialSourceUrl = input.OfficialSourceUrl.Trim();
        division.IsOfficiallyVerified = false;
        division.VerifiedBy = null;
        division.VerifiedAt = null;
        await db.SaveChangesAsync(ct);
        return Ok(await GetDSResponse(division.Id, ct));
    }

    [HttpPut("ds-divisions/{id:int}/verify")]
    [Authorize(Roles = "Admin")]
    [EndpointSummary("Verify a DS division against its official source")]
    public async Task<ActionResult<DSDivisionResponse>> VerifyDSDivision(int id, CancellationToken ct)
    {
        var division = await db.DSDivisions.SingleOrDefaultAsync(row => row.Id == id, ct);
        if (division is null) return NotFound();
        if (!IsOfficialSource(division.OfficialSourceUrl))
            return Conflict(new { message = "The record has no acceptable official source URL." });
        division.IsOfficiallyVerified = true;
        division.VerifiedAt = DateTimeOffset.UtcNow;
        division.VerifiedBy = User.FindFirst("sub")?.Value;
        await db.SaveChangesAsync(ct);
        return Ok(await GetDSResponse(id, ct));
    }

    [HttpPost("gn-divisions")]
    [Authorize(Roles = "Admin")]
    [EndpointSummary("Add a source-cited GN division for administrator verification")]
    public async Task<ActionResult<GNDivisionResponse>> CreateGNDivision(
        CreateGNDivisionRequest input, CancellationToken ct)
    {
        if (!IsOfficialSource(input.OfficialSourceUrl))
            return BadRequest(new { message = "Use an HTTPS source hosted on an official .gov.lk domain." });
        var dsDivision = await db.DSDivisions.SingleOrDefaultAsync(row => row.Id == input.DSDivisionId, ct);
        if (dsDivision is null) return BadRequest(new { message = "Choose a DS division from the directory." });
        if (await db.GNDivisions.AnyAsync(row => row.DSDivisionId == input.DSDivisionId
                && row.Code == input.Code.Trim(), ct))
            return Conflict(new { message = "That GN division code already exists in this DS division." });

        var division = new GNDivision
        {
            DSDivisionId = input.DSDivisionId,
            Code = input.Code.Trim(),
            NameEnglish = input.NameEnglish.Trim(),
            NameSinhala = input.NameSinhala.Trim(),
            NameTamil = string.IsNullOrWhiteSpace(input.NameTamil) ? null : input.NameTamil.Trim(),
            OfficialSourceUrl = input.OfficialSourceUrl.Trim()
        };
        db.GNDivisions.Add(division);
        await db.SaveChangesAsync(ct);
        return CreatedAtAction(nameof(GetGNDivision), new { id = division.Id },
            await GetGNResponse(division.Id, ct));
    }

    [HttpPut("gn-divisions/{id:int}")]
    [Authorize(Roles = "Admin")]
    [EndpointSummary("Edit a GN division and return it to the unverified review queue")]
    public async Task<ActionResult<GNDivisionResponse>> UpdateGNDivision(
        int id, UpdateGNDivisionRequest input, CancellationToken ct)
    {
        if (!IsOfficialSource(input.OfficialSourceUrl))
            return BadRequest(new { message = "Use an HTTPS source hosted on an official .gov.lk domain." });
        if (!await db.DSDivisions.AnyAsync(row => row.Id == input.DSDivisionId, ct))
            return BadRequest(new { message = "Choose a DS division from the directory." });
        var division = await db.GNDivisions.SingleOrDefaultAsync(row => row.Id == id, ct);
        if (division is null) return NotFound();
        if (await db.GNDivisions.AnyAsync(row => row.Id != id && row.DSDivisionId == input.DSDivisionId
                && row.Code == input.Code.Trim(), ct))
            return Conflict(new { message = "That GN division code already exists in this DS division." });

        division.DSDivisionId = input.DSDivisionId;
        division.Code = input.Code.Trim();
        division.NameEnglish = input.NameEnglish.Trim();
        division.NameSinhala = input.NameSinhala.Trim();
        division.NameTamil = string.IsNullOrWhiteSpace(input.NameTamil) ? null : input.NameTamil.Trim();
        division.OfficialSourceUrl = input.OfficialSourceUrl.Trim();
        division.IsOfficiallyVerified = false;
        division.VerifiedBy = null;
        division.VerifiedAt = null;
        await db.SaveChangesAsync(ct);
        return Ok(await GetGNResponse(division.Id, ct));
    }

    [HttpPut("gn-divisions/{id:int}/verify")]
    [Authorize(Roles = "Admin")]
    [EndpointSummary("Verify a GN division against its official source")]
    public async Task<ActionResult<GNDivisionResponse>> VerifyGNDivision(int id, CancellationToken ct)
    {
        var division = await db.GNDivisions.SingleOrDefaultAsync(row => row.Id == id, ct);
        if (division is null) return NotFound();
        if (!await db.DSDivisions.AnyAsync(row => row.Id == division.DSDivisionId && row.IsOfficiallyVerified, ct))
            return Conflict(new { message = "Verify the parent DS division before verifying its GN divisions." });
        if (!IsOfficialSource(division.OfficialSourceUrl))
            return Conflict(new { message = "The record has no acceptable official source URL." });
        division.IsOfficiallyVerified = true;
        division.VerifiedAt = DateTimeOffset.UtcNow;
        division.VerifiedBy = User.FindFirst("sub")?.Value;
        await db.SaveChangesAsync(ct);
        return Ok(await GetGNResponse(id, ct));
    }

    private Task<DSDivisionResponse> GetDSResponse(int id, CancellationToken ct) =>
        db.DSDivisions.AsNoTracking().Where(row => row.Id == id)
            .Select(row => new DSDivisionResponse(row.Id, row.Code, row.NameEnglish, row.NameSinhala,
                row.NameTamil, row.DistrictId, row.District.Code, row.District.NameEnglish,
                row.IsOfficiallyVerified, row.OfficialSourceUrl, row.VerifiedAt))
            .SingleAsync(ct);

    private Task<GNDivisionResponse> GetGNResponse(int id, CancellationToken ct) =>
        db.GNDivisions.AsNoTracking().Where(row => row.Id == id)
            .Select(row => new GNDivisionResponse(row.Id, row.Code, row.NameEnglish, row.NameSinhala,
                row.NameTamil, row.DSDivisionId, row.DSDivision.Code, row.DSDivision.NameEnglish,
                row.DSDivision.District.Code, row.DSDivision.District.NameEnglish,
                row.IsOfficiallyVerified, row.OfficialSourceUrl, row.VerifiedAt))
            .SingleAsync(ct);

    private static bool IsOfficialSource(string? source)
    {
        if (!Uri.TryCreate(source, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps
            || uri.Port != 443 || uri.UserInfo.Length > 0) return false;
        return uri.Host.Equals("gov.lk", StringComparison.OrdinalIgnoreCase)
            || uri.Host.EndsWith(".gov.lk", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>A province returned by the administrative directory.</summary>
    public sealed record ProvinceResponse(int Id, string Code, string NameEnglish, string? NameSinhala, string? NameTamil);

    /// <summary>A district returned by the administrative directory.</summary>
    public sealed record DistrictResponse(
        int Id, string Code, string NameEnglish, string? NameSinhala, string? NameTamil,
        int ProvinceId, string ProvinceName);

    /// <summary>A Divisional Secretariat Division with its verified source metadata.</summary>
    public sealed record DSDivisionResponse(
        int Id, string Code, string NameEnglish, string NameSinhala, string NameTamil,
        int DistrictId, string DistrictCode, string DistrictName, bool IsOfficiallyVerified,
        string? OfficialSourceUrl, DateTimeOffset? VerifiedAt);

    /// <summary>A Grama Niladhari Division with its verified source metadata.</summary>
    public sealed record GNDivisionResponse(
        int Id, string Code, string NameEnglish, string? NameSinhala, string? NameTamil,
        int DSDivisionId, string DSDivisionCode, string DSDivisionName, string DistrictCode,
        string DistrictName, bool IsOfficiallyVerified, string? OfficialSourceUrl,
        DateTimeOffset? VerifiedAt);

    /// <summary>Summary returned after importing missing province and district reference rows.</summary>
    public sealed record ImportBaselineResponse(
        int OfficialProvinceCount, int OfficialDistrictCount, int TotalProvinceCount, int TotalDistrictCount);

    /// <summary>Payload for creating a source-cited DS division.</summary>
    public sealed record CreateDSDivisionRequest
    {
        [Range(1, int.MaxValue)] public required int DistrictId { get; init; }
        [Required, StringLength(20)] public required string Code { get; init; }
        [Required, StringLength(150)] public required string NameEnglish { get; init; }
        [Required, StringLength(150)] public required string NameSinhala { get; init; }
        [Required, StringLength(150)] public required string NameTamil { get; init; }
        [Required, Url, StringLength(500)] public required string OfficialSourceUrl { get; init; }
    }

    /// <summary>Payload for updating a source-cited DS division.</summary>
    public sealed record UpdateDSDivisionRequest
    {
        [Range(1, int.MaxValue)] public required int DistrictId { get; init; }
        [Required, StringLength(20)] public required string Code { get; init; }
        [Required, StringLength(150)] public required string NameEnglish { get; init; }
        [Required, StringLength(150)] public required string NameSinhala { get; init; }
        [Required, StringLength(150)] public required string NameTamil { get; init; }
        [Required, Url, StringLength(500)] public required string OfficialSourceUrl { get; init; }
    }

    /// <summary>Payload for creating a source-cited GN division.</summary>
    public sealed record CreateGNDivisionRequest
    {
        [Range(1, int.MaxValue)] public required int DSDivisionId { get; init; }
        [Required, StringLength(20)] public required string Code { get; init; }
        [Required, StringLength(150)] public required string NameEnglish { get; init; }
        [Required, StringLength(150)] public required string NameSinhala { get; init; }
        /// <summary>Optional: the Survey Department dataset has no Tamil GN names; enter one only from an official source.</summary>
        [StringLength(150)] public string? NameTamil { get; init; }
        [Required, Url, StringLength(500)] public required string OfficialSourceUrl { get; init; }
    }

    /// <summary>Payload for updating a source-cited GN division.</summary>
    public sealed record UpdateGNDivisionRequest
    {
        [Range(1, int.MaxValue)] public required int DSDivisionId { get; init; }
        [Required, StringLength(20)] public required string Code { get; init; }
        [Required, StringLength(150)] public required string NameEnglish { get; init; }
        [Required, StringLength(150)] public required string NameSinhala { get; init; }
        /// <summary>Optional: the Survey Department dataset has no Tamil GN names; enter one only from an official source.</summary>
        [StringLength(150)] public string? NameTamil { get; init; }
        [Required, Url, StringLength(500)] public required string OfficialSourceUrl { get; init; }
    }
}
