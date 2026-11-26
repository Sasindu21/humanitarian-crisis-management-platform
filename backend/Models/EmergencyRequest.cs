
using System;
using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianCrisis.Api.Models;

public class EmergencyRequest
{
    public int Id { get; set; }

    [StringLength(450)]
    public string? RequesterUserId { get; set; }

    [Timestamp]
    public byte[] Version { get; set; } = [];

    // Related Crisis Report
    public int CrisisReportId { get; set; }

    public CrisisReport CrisisReport { get; set; } = null!;

    // Emergency Request Type
    // Food, Water, Medicine, Shelter, Rescue, Transport, Accessibility
    [Required]
    [StringLength(30)]
    public string RequestType { get; set; } = string.Empty;

    // Request Description
    [Required]
    [StringLength(2000)]
    public string Description { get; set; } = string.Empty;

    // Quantity Requested
    [Precision(18, 2)]
    [Range(typeof(decimal), "0.01", "9999999999999999.99")]
    public decimal QuantityRequested { get; set; }

    // Requested Unit
    [Required]
    [StringLength(30)]
    public string UnitOfMeasure { get; set; } = string.Empty;

    // Optional GN Division
    public int? GNDivisionId { get; set; }

    public GNDivision? GNDivision { get; set; }

    // Priority
    [Required]
    [RegularExpression("^(Low|Medium|High|Critical)$")]
    public string Priority { get; set; } = "Medium";

    // Request Status
    [Required]
    [RegularExpression("^(Pending|Approved|InProgress|Fulfilled|Cancelled)$")]
    public string Status { get; set; } = "Pending";

    // Request Date and Time
    public DateTime RequestedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Optional location captured with the request (visible to the requester and case staff only).</summary>
    [StringLength(300)]
    public string? LocationDescription { get; set; }

    [Range(5.7, 10.1)]
    public double? Latitude { get; set; }

    [Range(79.4, 82.1)]
    public double? Longitude { get; set; }

    /// <summary>Raised by case staff for urgent attention; cleared when the case is resolved.</summary>
    public bool IsEscalated { get; set; }

    public DateTimeOffset? EscalatedAt { get; set; }

    [StringLength(500)]
    public string? EscalationReason { get; set; }

    /// <summary>
    /// Set when case staff combine this request with a matching one. The request is kept (never
    /// deleted) and cancelled so work continues on the surviving request.
    /// </summary>
    public int? MergedIntoRequestId { get; set; }
}
