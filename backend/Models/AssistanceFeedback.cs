using System.ComponentModel.DataAnnotations;

namespace HumanitarianCrisis.Api.Models;

/// <summary>Feedback from the requester after assistance was delivered (one per request).</summary>
public class AssistanceFeedback
{
    public int Id { get; set; }

    public int EmergencyRequestId { get; set; }
    public EmergencyRequest EmergencyRequest { get; set; } = null!;

    [Required, StringLength(450)]
    public string UserId { get; set; } = string.Empty;

    [Range(1, 5)]
    public int Rating { get; set; }

    [StringLength(500)]
    public string? Comment { get; set; }

    public DateTimeOffset SubmittedAt { get; set; }
}
