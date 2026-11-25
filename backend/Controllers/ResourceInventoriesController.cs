
using System.ComponentModel.DataAnnotations;
using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Models;
using HumanitarianCrisis.Api.Operations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianCrisis.Api.Controllers;

[ApiController]
[Authorize(Roles = OperationsAccess.Logistics)]
[Route("api/resource-inventories")]
public class ResourceInventoriesController : ControllerBase
{
    private readonly ApplicationDbContext _db;

    public ResourceInventoriesController(ApplicationDbContext db)
    {
        _db = db;
    }

    // GET: api/resource-inventories
    [HttpGet]
    public async Task<ActionResult<List<ResourceInventoryResponse>>> GetAll()
    {
        var inventories = await _db.ResourceInventories
            .AsNoTracking()
            .OrderBy(i => i.Id)
            .Select(i => new ResourceInventoryResponse
            {
                Id = i.Id,
                ResourceTypeId = i.ResourceTypeId,
                ResourceCode = i.ResourceType.Code,
                ResourceName = i.ResourceType.NameEnglish,
                UnitOfMeasure = i.ResourceType.UnitOfMeasure,
                QuantityAvailable = i.QuantityAvailable,
                StorageLocation = i.StorageLocation,
                Latitude = i.Latitude,
                Longitude = i.Longitude,
                IsPublicLocation = i.IsPublicLocation,
                GNDivisionId = i.GNDivisionId,
                LastUpdatedAt = i.LastUpdatedAt
            })
            .ToListAsync();

        return Ok(inventories);
    }

    // GET: api/resource-inventories/1
    [HttpGet("{id:int}")]
    public async Task<ActionResult<ResourceInventoryResponse>> GetById(int id)
    {
        var inventory = await _db.ResourceInventories
            .AsNoTracking()
            .Where(i => i.Id == id)
            .Select(i => new ResourceInventoryResponse
            {
                Id = i.Id,
                ResourceTypeId = i.ResourceTypeId,
                ResourceCode = i.ResourceType.Code,
                ResourceName = i.ResourceType.NameEnglish,
                UnitOfMeasure = i.ResourceType.UnitOfMeasure,
                QuantityAvailable = i.QuantityAvailable,
                StorageLocation = i.StorageLocation,
                Latitude = i.Latitude,
                Longitude = i.Longitude,
                IsPublicLocation = i.IsPublicLocation,
                GNDivisionId = i.GNDivisionId,
                LastUpdatedAt = i.LastUpdatedAt
            })
            .FirstOrDefaultAsync();

        if (inventory == null)
        {
            return NotFound(new
            {
                message = "Resource inventory not found."
            });
        }

        return Ok(inventory);
    }

    // POST: api/resource-inventories
    [HttpPost]
    public async Task<ActionResult<ResourceInventoryResponse>> Create(
        [FromBody] ResourceInventoryRequest request)
    {
        if (decimal.Round(request.QuantityAvailable, 2) != request.QuantityAvailable)
            return BadRequest(new { message = "Quantity supports up to two decimal places." });

        if (string.IsNullOrWhiteSpace(request.StorageLocation))
        {
            return BadRequest(new
            {
                message = "Storage location is required."
            });
        }
        if (HasInvalidCoordinates(request))
            return BadRequest(new { message = "Enter both valid coordinates; public map locations require coordinates." });

        var resourceType = await _db.ResourceTypes
            .AsNoTracking()
            .FirstOrDefaultAsync(r =>
                r.Id == request.ResourceTypeId && r.IsActive);

        if (resourceType == null)
        {
            return BadRequest(new
            {
                message = "Resource type does not exist or is inactive."
            });
        }

        if (request.GNDivisionId.HasValue)
        {
            var exists = await _db.GNDivisions
                .AnyAsync(g => g.Id == request.GNDivisionId.Value);

            if (!exists)
            {
                return BadRequest(new
                {
                    message = "GN Division does not exist."
                });
            }
        }

        var inventory = new ResourceInventory
        {
            ResourceTypeId = request.ResourceTypeId,
            QuantityAvailable = request.QuantityAvailable,
            StorageLocation = request.StorageLocation.Trim(),
            Latitude = request.Latitude,
            Longitude = request.Longitude,
            IsPublicLocation = request.IsPublicLocation,
            GNDivisionId = request.GNDivisionId,
            LastUpdatedAt = DateTime.UtcNow
        };

        _db.ResourceInventories.Add(inventory);

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (IsForeignKeyViolation(ex))
        {
            return Conflict(new
            {
                message = "A referenced resource type or GN Division is no longer available."
            });
        }

        return CreatedAtAction(
            nameof(GetById),
            new { id = inventory.Id },
            ToResponse(inventory, resourceType));
    }

    // PUT: api/resource-inventories/1
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(
        int id,
        [FromBody] ResourceInventoryRequest request)
    {
        if (decimal.Round(request.QuantityAvailable, 2) != request.QuantityAvailable)
            return BadRequest(new { message = "Quantity supports up to two decimal places." });

        if (string.IsNullOrWhiteSpace(request.StorageLocation))
        {
            return BadRequest(new
            {
                message = "Storage location is required."
            });
        }
        if (HasInvalidCoordinates(request))
            return BadRequest(new { message = "Enter both valid coordinates; public map locations require coordinates." });

        var inventory = await _db.ResourceInventories
            .FirstOrDefaultAsync(i => i.Id == id);

        if (inventory == null)
        {
            return NotFound(new
            {
                message = "Resource inventory not found."
            });
        }

        var resourceType = await _db.ResourceTypes
            .AsNoTracking()
            .FirstOrDefaultAsync(r =>
                r.Id == request.ResourceTypeId && r.IsActive);

        if (resourceType == null)
        {
            return BadRequest(new
            {
                message = "Resource type does not exist or is inactive."
            });
        }

        if (request.GNDivisionId.HasValue)
        {
            var exists = await _db.GNDivisions
                .AnyAsync(g => g.Id == request.GNDivisionId.Value);

            if (!exists)
            {
                return BadRequest(new
                {
                    message = "GN Division does not exist."
                });
            }
        }

        if (request.ExpectedLastUpdatedAt is DateTime expected && expected != inventory.LastUpdatedAt)
            return Conflict(new { message = "Inventory changed. Reload the record before editing it." });
        if (inventory.ResourceTypeId != request.ResourceTypeId &&
            await _db.ResourceAllocations.AnyAsync(row => row.ResourceInventoryId == id))
            return Conflict(new { message = "The resource type cannot change after an allocation is recorded." });

        inventory.ResourceTypeId = request.ResourceTypeId;
        inventory.QuantityAvailable = request.QuantityAvailable;
        inventory.StorageLocation = request.StorageLocation.Trim();
        inventory.Latitude = request.Latitude;
        inventory.Longitude = request.Longitude;
        inventory.IsPublicLocation = request.IsPublicLocation;
        inventory.GNDivisionId = request.GNDivisionId;
        inventory.LastUpdatedAt = DateTime.UtcNow;

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict(new { message = "Inventory changed. Reload the record before editing it." });
        }
        catch (DbUpdateException ex) when (IsForeignKeyViolation(ex))
        {
            return Conflict(new
            {
                message = "A referenced resource type or GN Division is no longer available."
            });
        }

        return Ok(ToResponse(inventory, resourceType));
    }

    // DELETE: api/resource-inventories/1
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var inventory = await _db.ResourceInventories
            .FirstOrDefaultAsync(i => i.Id == id);

        if (inventory == null)
        {
            return NotFound(new
            {
                message = "Resource inventory not found."
            });
        }

        var hasAllocations = await _db.ResourceAllocations
            .AnyAsync(a => a.ResourceInventoryId == id);

        if (hasAllocations)
        {
            return Conflict(new
            {
                message = "Cannot delete inventory referenced by resource allocations."
            });
        }

        _db.ResourceInventories.Remove(inventory);

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (IsForeignKeyViolation(ex))
        {
            return Conflict(new
            {
                message = "Inventory is referenced by another record."
            });
        }

        return NoContent();
    }

    private static ResourceInventoryResponse ToResponse(
        ResourceInventory inventory,
        ResourceType resourceType)
    {
        return new ResourceInventoryResponse
        {
            Id = inventory.Id,
            ResourceTypeId = inventory.ResourceTypeId,
            ResourceCode = resourceType.Code,
            ResourceName = resourceType.NameEnglish,
            UnitOfMeasure = resourceType.UnitOfMeasure,
            QuantityAvailable = inventory.QuantityAvailable,
            StorageLocation = inventory.StorageLocation,
            Latitude = inventory.Latitude,
            Longitude = inventory.Longitude,
            IsPublicLocation = inventory.IsPublicLocation,
            GNDivisionId = inventory.GNDivisionId,
            LastUpdatedAt = inventory.LastUpdatedAt
        };
    }

    private static bool IsForeignKeyViolation(DbUpdateException ex)
    {
        return ex.InnerException is SqlException sql
            && sql.Number == 547;
    }

    private static bool HasInvalidCoordinates(ResourceInventoryRequest request)
    {
        var paired = request.Latitude.HasValue == request.Longitude.HasValue;
        return !paired || (request.IsPublicLocation && !request.Latitude.HasValue);
    }
}

// Request DTO
public class ResourceInventoryRequest
{
    public DateTime? ExpectedLastUpdatedAt { get; set; }

    [Range(1, int.MaxValue)]
    public int ResourceTypeId { get; set; }

    [Range(typeof(decimal), "0", "9999999999999999.99")]
    public decimal QuantityAvailable { get; set; }

    [Required]
    [StringLength(200)]
    public string StorageLocation { get; set; } = string.Empty;

    [Range(5.8, 10.1)]
    public double? Latitude { get; set; }

    [Range(79.4, 82)]
    public double? Longitude { get; set; }

    public bool IsPublicLocation { get; set; }

    [Range(1, int.MaxValue)]
    public int? GNDivisionId { get; set; }
}

// Response DTO
public class ResourceInventoryResponse
{
    public int Id { get; set; }

    public int ResourceTypeId { get; set; }

    public string ResourceCode { get; set; } = string.Empty;

    public string ResourceName { get; set; } = string.Empty;

    public string UnitOfMeasure { get; set; } = string.Empty;

    public decimal QuantityAvailable { get; set; }

    public string StorageLocation { get; set; } = string.Empty;

    public double? Latitude { get; set; }

    public double? Longitude { get; set; }

    public bool IsPublicLocation { get; set; }

    public int? GNDivisionId { get; set; }

    public DateTime LastUpdatedAt { get; set; }
}
