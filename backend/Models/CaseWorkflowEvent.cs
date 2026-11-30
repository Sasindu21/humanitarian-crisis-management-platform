using System.ComponentModel.DataAnnotations;

namespace HumanitarianCrisis.Api.Models;

public sealed class CaseWorkflowEvent
{
    public int Id { get; set; }
    public int EmergencyRequestId { get; set; }
    public int? RelatedRequestId { get; set; }
    public EmergencyRequest EmergencyRequest { get; set; } = null!;
    [MaxLength(20)] public string Action { get; set; } = "";
    [MaxLength(500)] public string Note { get; set; } = "";
    [MaxLength(450)] public string ActorId { get; set; } = "";
    [MaxLength(450)] public string? AssignedCaseWorkerId { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
}
