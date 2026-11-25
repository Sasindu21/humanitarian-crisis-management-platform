using System.ComponentModel.DataAnnotations;

namespace HumanitarianCrisis.Api.Models;

/// <summary>Verified public emergency announcement published by authorised staff.</summary>
public class EmergencyAnnouncement
{
    public int Id { get; set; }

    [Required, StringLength(150, MinimumLength = 3)]
    public string Title { get; set; } = string.Empty;

    [Required, StringLength(1000, MinimumLength = 3)]
    public string Message { get; set; } = string.Empty;

    [Required, RegularExpression("^(Information|Advisory|Warning|Emergency)$")]
    [StringLength(20)]
    public string Severity { get; set; } = "Advisory";

    /// <summary>Language of the published text: en, si or ta.</summary>
    [Required, RegularExpression("^(en|si|ta)$")]
    [StringLength(2)]
    public string Language { get; set; } = "en";

    /// <summary>Optional district the announcement applies to; null means nationwide.</summary>
    public int? DistrictId { get; set; }
    public District? District { get; set; }

    [Required, StringLength(450)]
    public string CreatedByUserId { get; set; } = string.Empty;

    public DateTimeOffset PublishedAt { get; set; }
    public DateTimeOffset? ExpiresAt { get; set; }
    public DateTimeOffset? WithdrawnAt { get; set; }
}
