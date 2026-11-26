
using System;
using System.ComponentModel.DataAnnotations;

namespace HumanitarianCrisis.Api.Models;

public class CrisisReport
{
    public int Id { get; set; }

    [Required]
    [StringLength(150)]
    public string Title { get; set; } = string.Empty;

    [Required]
    [StringLength(2000)]
    public string Description { get; set; } = string.Empty;

    [Required]
    [StringLength(200)]
    public string Location { get; set; } = string.Empty;

    [Required]
    public string CrisisType { get; set; } = string.Empty;

    public string Severity { get; set; } = "Medium";

    public string Status { get; set; } = "Pending";

    [Range(0, int.MaxValue)]
    public int AffectedPeople { get; set; }

    public DateTime ReportedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Operational area: the affected province, and district where known.</summary>
    public int? ProvinceId { get; set; }

    public Province? Province { get; set; }

    public int? DistrictId { get; set; }

    public District? District { get; set; }
}
