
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
[Route("api/resource-types")]
public class ResourceTypesController : ControllerBase
{
    private readonly ApplicationDbContext _db;

    public ResourceTypesController(ApplicationDbContext db)
    {
        _db = db;
    }

    // GET: api/resource-types
    // Use ?includeInactive=true to include inactive types.
    [HttpGet]
    public async Task<ActionResult<IEnumerable<ResourceType>>> GetAll(
        [FromQuery] bool includeInactive = false)
    {
        var query = _db.ResourceTypes.AsNoTracking();

        if (!includeInactive)
        {
            query = query.Where(r => r.IsActive);
        }

        var resources = await query
            .OrderBy(r => r.NameEnglish)
            .ToListAsync();

        return Ok(resources);
    }

    // GET: api/resource-types/1
    [HttpGet("{id:int}")]
    public async Task<ActionResult<ResourceType>> GetById(int id)
    {
        var resource = await _db.ResourceTypes
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == id);

        if (resource == null)
        {
            return NotFound(new
            {
                message = "Resource type not found."
            });
        }

        return Ok(resource);
    }

    // POST: api/resource-types
    [HttpPost]
    public async Task<ActionResult<ResourceType>> Create(
        [FromBody] ResourceTypeRequest request)
    {
        if (HasBlankFields(request))
        {
            return BadRequest(new
            {
                message = "All resource type text fields are required."
            });
        }

        var code = request.Code.Trim().ToUpperInvariant();

        var duplicate = await _db.ResourceTypes
            .AnyAsync(r => r.Code == code);

        if (duplicate)
        {
            return Conflict(new
            {
                message = "Resource code already exists."
            });
        }

        var resource = new ResourceType
        {
            Code = code,
            NameEnglish = request.NameEnglish.Trim(),
            NameSinhala = request.NameSinhala.Trim(),
            NameTamil = request.NameTamil.Trim(),
            UnitOfMeasure = request.UnitOfMeasure.Trim(),
            IsActive = request.IsActive
        };

        _db.ResourceTypes.Add(resource);

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
            when (IsUniqueViolation(ex))
        {
            return Conflict(new
            {
                message = "Resource code already exists."
            });
        }

        return CreatedAtAction(
            nameof(GetById),
            new { id = resource.Id },
            resource);
    }

    // PUT: api/resource-types/1
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(
        int id,
        [FromBody] ResourceTypeRequest request)
    {
        if (HasBlankFields(request))
        {
            return BadRequest(new
            {
                message = "All resource type text fields are required."
            });
        }

        var resource = await _db.ResourceTypes
            .FirstOrDefaultAsync(r => r.Id == id);

        if (resource == null)
        {
            return NotFound(new
            {
                message = "Resource type not found."
            });
        }

        var code = request.Code.Trim().ToUpperInvariant();

        var duplicate = await _db.ResourceTypes
            .AnyAsync(r => r.Code == code && r.Id != id);

        if (duplicate)
        {
            return Conflict(new
            {
                message = "Resource code already exists."
            });
        }

        resource.Code = code;
        resource.NameEnglish = request.NameEnglish.Trim();
        resource.NameSinhala = request.NameSinhala.Trim();
        resource.NameTamil = request.NameTamil.Trim();
        resource.UnitOfMeasure = request.UnitOfMeasure.Trim();
        resource.IsActive = request.IsActive;

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
            when (IsUniqueViolation(ex))
        {
            return Conflict(new
            {
                message = "Resource code already exists."
            });
        }

        return Ok(resource);
    }

    // DELETE: api/resource-types/1
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var resource = await _db.ResourceTypes
            .FirstOrDefaultAsync(r => r.Id == id);

        if (resource == null)
        {
            return NotFound(new
            {
                message = "Resource type not found."
            });
        }

        var hasInventory = await _db.ResourceInventories
            .AnyAsync(r => r.ResourceTypeId == id);

        if (hasInventory)
        {
            return Conflict(new
            {
                message = "Cannot delete a resource type " +
                          "that has inventory records. " +
                          "Set IsActive to false instead."
            });
        }

        _db.ResourceTypes.Remove(resource);

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
            when (IsForeignKeyViolation(ex))
        {
            return Conflict(new
            {
                message = "Resource type is referenced " +
                          "by other records."
            });
        }

        return NoContent();
    }

    private static bool HasBlankFields(ResourceTypeRequest request)
    {
        return string.IsNullOrWhiteSpace(request.Code)
            || string.IsNullOrWhiteSpace(request.NameEnglish)
            || string.IsNullOrWhiteSpace(request.NameSinhala)
            || string.IsNullOrWhiteSpace(request.NameTamil)
            || string.IsNullOrWhiteSpace(request.UnitOfMeasure);
    }

    private static bool IsUniqueViolation(DbUpdateException ex)
    {
        return ex.InnerException is SqlException sql
            && (sql.Number == 2601 || sql.Number == 2627);
    }

    private static bool IsForeignKeyViolation(DbUpdateException ex)
    {
        return ex.InnerException is SqlException sql
            && sql.Number == 547;
    }
}

// Request DTO with server-side validation
public class ResourceTypeRequest
{
    [Required]
    [StringLength(30)]
    public string Code { get; set; } = string.Empty;

    [Required]
    [StringLength(150)]
    public string NameEnglish { get; set; } = string.Empty;

    [Required]
    [StringLength(150)]
    public string NameSinhala { get; set; } = string.Empty;

    [Required]
    [StringLength(150)]
    public string NameTamil { get; set; } = string.Empty;

    [Required]
    [StringLength(30)]
    public string UnitOfMeasure { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;
}
