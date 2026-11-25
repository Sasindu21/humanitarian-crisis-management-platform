using System.ComponentModel.DataAnnotations;
using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Models;
using HumanitarianCrisis.Api.Operations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianCrisis.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/shelters")]
public sealed class SheltersController(ApplicationDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) =>
        Ok(await db.Shelters.AsNoTracking().OrderBy(row => row.District).ThenBy(row => row.Name).ToListAsync(ct));

    [HttpPost]
    [Authorize(Roles = OperationsAccess.Shelters)]
    public async Task<IActionResult> Create(ShelterInput input, CancellationToken ct)
    {
        if (HasUnpairedCoordinates(input)) return BadRequest(new { message = "Enter both coordinates or leave both blank." });
        var shelter = new Shelter();
        SetDetails(shelter, input);
        db.Shelters.Add(shelter);
        await db.SaveChangesAsync(ct);
        return StatusCode(StatusCodes.Status201Created, shelter);
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = OperationsAccess.Shelters)]
    public async Task<IActionResult> Update(int id, ShelterInput input, CancellationToken ct)
    {
        if (HasUnpairedCoordinates(input)) return BadRequest(new { message = "Enter both coordinates or leave both blank." });
        var affected = await db.Shelters.Where(row => row.Id == id && row.Occupied <= input.Capacity)
            .ExecuteUpdateAsync(update => update
                .SetProperty(row => row.Name, input.Name.Trim())
                .SetProperty(row => row.District, input.District.Trim())
                .SetProperty(row => row.Address, input.Address.Trim())
                .SetProperty(row => row.Accessibility, input.Accessibility.Trim())
                .SetProperty(row => row.Latitude, input.Latitude)
                .SetProperty(row => row.Longitude, input.Longitude)
                .SetProperty(row => row.Capacity, input.Capacity), ct);
        if (affected > 0) return NoContent();
        if (!await db.Shelters.AnyAsync(row => row.Id == id, ct)) return NotFound();
        return Conflict(new { message = "Capacity cannot be set below current occupancy." });
    }

    [HttpGet("{id:int}/placements")]
    [Authorize(Roles = OperationsAccess.Shelters)]
    public async Task<IActionResult> Placements(int id, CancellationToken ct) =>
        Ok(await db.ShelterPlacements.AsNoTracking().Where(row => row.ShelterId == id)
            .OrderByDescending(row => row.CreatedAt)
            .Select(row => new { row.Id, row.EmergencyRequestId, row.People, row.CreatedAt, row.ReleasedAt })
            .ToListAsync(ct));

    [HttpPost("{id:int}/placements")]
    [Authorize(Roles = OperationsAccess.Shelters)]
    public async Task<IActionResult> Place(int id, PlacementInput input, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // Serialize placements for this request, including placements in different shelters.
        var request = await db.EmergencyRequests
            .FromSql($"SELECT * FROM [EmergencyRequests] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {input.EmergencyRequestId}")
            .AsNoTracking().SingleOrDefaultAsync(ct);
        if (request is null) return NotFound(new { message = "Assistance request not found." });
        if (request.RequestType != "Shelter" || request.Status is not ("Approved" or "InProgress"))
            return Conflict(new { message = "Choose an approved shelter assistance request." });

        var activePeople = await db.ShelterPlacements
            .Where(row => row.EmergencyRequestId == request.Id && row.ReleasedAt == null)
            .SumAsync(row => (long)row.People, ct);
        if (input.People > request.QuantityRequested - activePeople)
            return Conflict(new { message = "This placement exceeds the quantity still required by the assistance request." });

        var affected = await db.Shelters.Where(row => row.Id == id && row.Capacity - row.Occupied >= input.People)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.Occupied, row => row.Occupied + input.People), ct);
        if (affected == 0)
            return Conflict(new { message = "The shelter is unavailable or lacks space for this group." });

        var placement = new ShelterPlacement
        {
            ShelterId = id,
            EmergencyRequestId = request.Id,
            People = input.People,
            CreatedAt = DateTimeOffset.UtcNow,
            ActorId = User.ActorId()
        };
        db.ShelterPlacements.Add(placement);
        CaseNotices.Add(db, request, $"A coordinator recorded a shelter placement for {input.People} people on your request.");
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return StatusCode(StatusCodes.Status201Created, new { placement.Id, placement.People });
    }

    [HttpPut("{id:int}/placements/{placementId:int}/release")]
    [Authorize(Roles = OperationsAccess.Shelters)]
    public async Task<IActionResult> Release(int id, int placementId, CancellationToken ct)
    {
        var placement = await db.ShelterPlacements.AsNoTracking().Include(row => row.EmergencyRequest)
            .SingleOrDefaultAsync(row => row.Id == placementId && row.ShelterId == id, ct);
        if (placement is null) return NotFound();
        if (placement.ReleasedAt is not null) return NoContent();

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // Lock/update the shelter first, the same order as placement creation.
        var occupancyUpdated = await db.Shelters.Where(row => row.Id == id && row.Occupied >= placement.People)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.Occupied, row => row.Occupied - placement.People), ct);
        var now = DateTimeOffset.UtcNow;
        var actor = User.ActorId();
        var released = await db.ShelterPlacements.Where(row => row.Id == placementId && row.ReleasedAt == null)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.ReleasedAt, now)
                .SetProperty(row => row.ReleasedBy, actor), ct);
        if (released == 0) return NoContent();
        if (occupancyUpdated == 0)
            return Conflict(new { message = "Occupancy no longer matches this placement. Refresh the shelter record." });

        CaseNotices.Add(db, placement.EmergencyRequest, "A coordinator released the shelter placement on your request.",
            $"shelter-release:{placement.Id}");
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return NoContent();
    }

    private static void SetDetails(Shelter shelter, ShelterInput input)
    {
        shelter.Name = input.Name.Trim();
        shelter.District = input.District.Trim();
        shelter.Address = input.Address.Trim();
        shelter.Accessibility = input.Accessibility.Trim();
        shelter.Capacity = input.Capacity;
        shelter.Latitude = input.Latitude;
        shelter.Longitude = input.Longitude;
    }

    private static bool HasUnpairedCoordinates(ShelterInput input) =>
        input.Latitude.HasValue != input.Longitude.HasValue;

    public sealed record ShelterInput(
        [Required, StringLength(150)] string Name,
        [Required, StringLength(150)] string District,
        [Required, StringLength(300)] string Address,
        [Required, StringLength(250)] string Accessibility,
        [Range(1, 100_000)] int Capacity,
        [Range(5.8, 10.1)] double? Latitude,
        [Range(79.4, 82)] double? Longitude);

    public sealed record PlacementInput([Range(1, int.MaxValue)] int EmergencyRequestId, [Range(1, 100_000)] int People);
}
