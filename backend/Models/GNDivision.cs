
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

    [Required]
    [StringLength(150)]
    public string NameSinhala { get; set; } = string.Empty;

    [Required]
    [StringLength(150)]
    public string NameTamil { get; set; } = string.Empty;

    // Foreign Key - DS Division
    public int DSDivisionId { get; set; }

    // Navigation Property
    public DSDivision DSDivision { get; set; } = null!;
}
