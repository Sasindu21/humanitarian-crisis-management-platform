
using System;
using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianCrisis.Api.Models;

public class ResourceInventory
{
    public int Id { get; set; }

    // Resource Type
    public int ResourceTypeId { get; set; }

    public ResourceType ResourceType { get; set; } = null!;

    // Available Stock Quantity
    [Precision(18, 2)]
    [Range(typeof(decimal), "0", "9999999999999999.99")]
    public decimal QuantityAvailable { get; set; }

    // Storage Location
    [Required]
    [StringLength(200)]
    public string StorageLocation { get; set; } = string.Empty;

    [Range(5.8, 10.1)]
    public double? Latitude { get; set; }

    [Range(79.4, 82)]
    public double? Longitude { get; set; }

    public bool IsPublicLocation { get; set; }

    // Optional GN Division
    public int? GNDivisionId { get; set; }

    public GNDivision? GNDivision { get; set; }

    // Last Inventory Update
    public DateTime LastUpdatedAt { get; set; } = DateTime.UtcNow;
}
