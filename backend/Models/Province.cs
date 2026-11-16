
using System.ComponentModel.DataAnnotations;

namespace HumanitarianCrisis.Api.Models;

public class Province
{
    public int Id { get; set; }

    [Required]
    [StringLength(10)]
    public string Code { get; set; } = string.Empty;

    [Required]
    [StringLength(100)]
    public string NameEnglish { get; set; } = string.Empty;

    [Required]
    [StringLength(100)]
    public string NameSinhala { get; set; } = string.Empty;

    [Required]
    [StringLength(100)]
    public string NameTamil { get; set; } = string.Empty;
}
