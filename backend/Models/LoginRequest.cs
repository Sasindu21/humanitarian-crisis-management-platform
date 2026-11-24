
using System.ComponentModel.DataAnnotations;

namespace HumanitarianCrisis.Api.Models;

public class LoginRequest
{
    [Required]
    [EmailAddress]
    [StringLength(256)]
    public string Email { get; set; } = string.Empty;

    [Required]
    [StringLength(4096)]
    public string Password { get; set; } = string.Empty;
}
