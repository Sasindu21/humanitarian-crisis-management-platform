
using System.ComponentModel.DataAnnotations;

namespace HumanitarianCrisis.Api.Models;

public class ResourceType
{
    public int Id { get; set; }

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
