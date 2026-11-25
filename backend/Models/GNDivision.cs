
using System.ComponentModel.DataAnnotations;

namespace HumanitarianCrisis.Api.Models;

public class GNDivision
{
    public int Id { get; set; }

    [Required]
    [StringLength(20)]
    public string Code { get; set; } = string.Empty;

    [Required]
    [StringLength(150)]
    public string NameEnglish { get; set; } = string.Empty;

    /// <summary>Null when the authoritative source does not provide this language.</summary>
    [StringLength(150)]
    public string? NameSinhala { get; set; }

    /// <summary>Null when the authoritative source does not provide this language.</summary>
    [StringLength(150)]
    public string? NameTamil { get; set; }

    // Foreign Key - DS Division
    public int DSDivisionId { get; set; }

    // Navigation Property
    public DSDivision DSDivision { get; set; } = null!;

    [StringLength(500)]
    public string? OfficialSourceUrl { get; set; }

    public bool IsOfficiallyVerified { get; set; }

    [StringLength(450)]
    public string? VerifiedBy { get; set; }

    public DateTimeOffset? VerifiedAt { get; set; }
}
