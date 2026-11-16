
using System;
using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianCrisis.Api.Models;

public class ResourceAllocation
{
    public int Id { get; set; }

    // Related Emergency Request
    public int EmergencyRequestId { get; set; }

    public EmergencyRequest EmergencyRequest { get; set; } = null!;

    // Resource Inventory
    public int ResourceInventoryId { get; set; }

    public ResourceInventory ResourceInventory { get; set; } = null!;

    // Quantity Allocated
    [Precision(18, 2)]
    [Range(typeof(decimal), "0.01", "9999999999999999.99")]
    public decimal QuantityAllocated { get; set; }

    // Allocation Status
    [Required]
    [RegularExpression(
        "^(Pending|Approved|Rejected|Dispatched|Delivered|Cancelled)$")]
    public string Status { get; set; } = "Pending";

    // Human Approval Details
    [StringLength(150)]
    public string? ApprovedBy { get; set; }

    public DateTime? ApprovedAt { get; set; }

    [StringLength(1000)]
    public string? ApprovalNotes { get; set; }

    // Allocation Date
    public DateTime AllocatedAt { get; set; } = DateTime.UtcNow;
}
