using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Models;
using HumanitarianCrisis.Api.Operations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianCrisis.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/emergency-requests/{requestId:int}/evidence")]
public sealed class RequestEvidenceController(ApplicationDbContext db) : ControllerBase
{
    public const int MaximumBytes = 5 * 1024 * 1024;
    public const int MaximumFiles = 5;

    private IQueryable<EmergencyRequest> Accessible(int requestId, bool writing = false)
    {
        var staff = User.InAnyRole(writing ? OperationsAccess.Cases : OperationsAccess.CaseReaders);
        var actor = User.ActorId();
        return db.EmergencyRequests.Where(row => row.Id == requestId && (staff || row.RequesterUserId == actor));
    }

    [HttpGet]
    public async Task<IActionResult> List(int requestId, CancellationToken ct)
    {
        if (!await Accessible(requestId).AnyAsync(ct)) return NotFound();
        return Ok(await db.RequestEvidence.AsNoTracking().Where(row => row.EmergencyRequestId == requestId)
            .OrderBy(row => row.Id).Select(row => new
            { row.Id, row.FileName, row.ContentType, row.Size, row.Caption, row.UploadedAt }).ToArrayAsync(ct));
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Download(int requestId, int id, CancellationToken ct)
    {
        if (!await Accessible(requestId).AnyAsync(ct)) return NotFound();
        var evidence = await db.RequestEvidence.AsNoTracking()
            .SingleOrDefaultAsync(row => row.Id == id && row.EmergencyRequestId == requestId, ct);
        if (evidence is null) return NotFound();
        Response.Headers.CacheControl = "no-store";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        // Authenticated attachment download only: never execute or embed uploaded content in the website.
        return File(evidence.Data, "application/octet-stream", evidence.FileName);
    }

    [HttpPost]
    [RequestSizeLimit(MaximumBytes + 64 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaximumBytes + 64 * 1024)]
    public async Task<IActionResult> Upload(int requestId, [FromForm] EvidenceInput input, CancellationToken ct)
    {
        var request = await Accessible(requestId, writing: true).SingleOrDefaultAsync(ct);
        if (request is null) return NotFound();
        if (request.Status is "Fulfilled" or "Cancelled")
            return Conflict(new { message = "Evidence cannot be added to a closed request." });
        var file = input.File;
        if (file.Length is <= 0 or > MaximumBytes)
            return BadRequest(new { message = "Choose a non-empty JPG, PNG or PDF file up to 5 MB." });
        if (await db.RequestEvidence.CountAsync(row => row.EmergencyRequestId == requestId, ct) >= MaximumFiles)
            return Conflict(new { message = "A request can contain up to five evidence files." });

        await using var buffer = new MemoryStream();
        await file.CopyToAsync(buffer, ct);
        var data = buffer.ToArray();
        if (data.Length != file.Length || data.Length > MaximumBytes)
            return BadRequest(new { message = "The file could not be read completely." });
        var name = Path.GetFileName(file.FileName.Replace('\\', '/'));
        name = new string(name.Where(character => !char.IsControl(character)).ToArray()).Trim();
        if (name.Length is < 1 or > 150)
            return BadRequest(new { message = "Use a file name between 1 and 150 characters." });
        var extension = Path.GetExtension(name).ToLowerInvariant();
        var contentType = DetectContentType(data, extension);
        if (contentType is null)
            return BadRequest(new { message = "The file content must match a JPG, PNG or PDF file extension." });
        var hash = Convert.ToHexString(SHA256.HashData(data));
        if (await db.RequestEvidence.AnyAsync(row => row.EmergencyRequestId == requestId && row.Sha256 == hash, ct))
            return Conflict(new { message = "This file has already been attached to the request." });
        var now = DateTimeOffset.UtcNow;
        var evidence = new RequestEvidence
        {
            EmergencyRequestId = requestId, FileName = name, ContentType = contentType,
            Size = data.Length, Data = data, Sha256 = hash, Caption = input.Caption?.Trim() ?? "",
            UploadedBy = User.ActorId(), UploadedAt = now
        };
        db.RequestEvidence.Add(evidence);
        request.EvidenceUpdatedAt = now;
        // Updating the parent row makes concurrent uploads obey the five-file limit atomically.
        if (db.Database.ProviderName == "Microsoft.EntityFrameworkCore.Sqlite")
            request.Version = RandomNumberGenerator.GetBytes(8);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException)
        { return Conflict(new { message = "The request changed during upload. Refresh the evidence list before retrying." }); }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 2601 or 2627 })
        { return Conflict(new { message = "This file has already been attached to the request." }); }
        return CreatedAtAction(nameof(Download), new { requestId, id = evidence.Id }, new
        { evidence.Id, evidence.FileName, evidence.ContentType, evidence.Size, evidence.Caption, evidence.UploadedAt });
    }

    internal static string? DetectContentType(byte[] data, string extension)
    {
        if (extension is ".jpg" or ".jpeg" && data.Length >= 4 &&
            data[0] == 0xff && data[1] == 0xd8 && data[2] == 0xff) return "image/jpeg";
        if (extension == ".png" && data.AsSpan().StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }))
            return "image/png";
        if (extension == ".pdf" && data.AsSpan().StartsWith("%PDF-"u8)) return "application/pdf";
        return null;
    }

    public sealed class EvidenceInput
    {
        [Required] public IFormFile File { get; set; } = null!;
        [StringLength(300)] public string? Caption { get; set; }
    }
}
