using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianCrisis.Api.Models;

public sealed class Shelter
{
    public int Id { get; set; }
    [MaxLength(150)] public string Name { get; set; } = "";
    [MaxLength(150)] public string District { get; set; } = "";
    [MaxLength(300)] public string Address { get; set; } = "";
    [MaxLength(250)] public string Accessibility { get; set; } = "";
    public int Capacity { get; set; }
    public int Occupied { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
}

public sealed class ShelterPlacement
{
    public int Id { get; set; }
    public int ShelterId { get; set; }
    public Shelter Shelter { get; set; } = null!;
    public int EmergencyRequestId { get; set; }
    public EmergencyRequest EmergencyRequest { get; set; } = null!;
    public int People { get; set; }
    [MaxLength(450)] public string ActorId { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? ReleasedAt { get; set; }
    [MaxLength(450)] public string? ReleasedBy { get; set; }
}

public sealed class VolunteerProfile
{
    public int Id { get; set; }
    [MaxLength(450)] public string UserId { get; set; } = "";
    [MaxLength(250)] public string Skills { get; set; } = "";
    [MaxLength(150)] public string District { get; set; } = "";
    [MaxLength(250)] public string? LocationNotes { get; set; }
    public DateTimeOffset? AvailableFrom { get; set; }
    public DateTimeOffset? AvailableUntil { get; set; }
    public bool Available { get; set; }
    public bool Verified { get; set; }
    [MaxLength(450)] public string? VerifiedBy { get; set; }
    public DateTimeOffset? VerifiedAt { get; set; }
}

public sealed class VolunteerAssignment
{
    public int Id { get; set; }
    public int VolunteerProfileId { get; set; }
    public VolunteerProfile VolunteerProfile { get; set; } = null!;
    public int EmergencyRequestId { get; set; }
    public EmergencyRequest EmergencyRequest { get; set; } = null!;
    [MaxLength(250)] public string Task { get; set; } = "";
    [MaxLength(450)] public string AssignedBy { get; set; } = "";
    public DateTimeOffset AssignedAt { get; set; }
    [MaxLength(24)] public string? Status { get; set; }
    public DateTimeOffset? ScheduledStart { get; set; }
    public DateTimeOffset? ScheduledEnd { get; set; }
    public DateTimeOffset? AcceptedAt { get; set; }
    public DateTimeOffset? DeclinedAt { get; set; }
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
}

public sealed class VolunteerAssignmentAudit
{
    public int Id { get; set; }
    public int VolunteerAssignmentId { get; set; }
    public VolunteerAssignment VolunteerAssignment { get; set; } = null!;
    [MaxLength(30)] public string Action { get; set; } = "";
    [MaxLength(500)] public string Note { get; set; } = "";
    [MaxLength(450)] public string ActorId { get; set; } = "";
    public DateTimeOffset OccurredAt { get; set; }
}

public sealed class ReliefOrganization
{
    public int Id { get; set; }
    [MaxLength(150)] public string Name { get; set; } = "";
    [MaxLength(150)] public string District { get; set; } = "";
    [MaxLength(300)] public string? PublicWebsite { get; set; }
}

public sealed class DonationCampaign
{
    public int Id { get; set; }
    [MaxLength(150)] public string Name { get; set; } = "";
    [MaxLength(2000)] public string Description { get; set; } = "";
    [MaxLength(15)] public string Kind { get; set; } = "";
    [Precision(18, 2)] public decimal TargetAmount { get; set; }
    [MaxLength(30)] public string TargetUnit { get; set; } = "";
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset EndsAt { get; set; }
    [MaxLength(24)] public string Status { get; set; } = "PendingApproval";
    [MaxLength(450)] public string CreatedBy { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    [MaxLength(450)] public string? ReviewedBy { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    [MaxLength(500)] public string? ReviewNote { get; set; }
}

public sealed class DonationRecord
{
    public int Id { get; set; }
    public int ReliefOrganizationId { get; set; }
    public ReliefOrganization ReliefOrganization { get; set; } = null!;
    [MaxLength(150)] public string DonorName { get; set; } = "";
    [MaxLength(150)] public string? Campaign { get; set; }
    [MaxLength(15)] public string Kind { get; set; } = "";
    [MaxLength(200)] public string Description { get; set; } = "";
    [Precision(18, 2)] public decimal Quantity { get; set; }
    [MaxLength(30)] public string Unit { get; set; } = "";
    [MaxLength(450)] public string RecordedBy { get; set; } = "";
    public DateTimeOffset RecordedAt { get; set; }
    public int? EmergencyRequestId { get; set; }
    public EmergencyRequest? EmergencyRequest { get; set; }
    public int? CampaignId { get; set; }
    public DonationCampaign? DonationCampaign { get; set; }
    [MaxLength(24)] public string? Status { get; set; }
    public bool? IsFlagged { get; set; }
    [MaxLength(500)] public string? FlagReason { get; set; }
    [MaxLength(450)] public string? ReviewedBy { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    [MaxLength(500)] public string? ReviewNote { get; set; }
    [MaxLength(450)] public string? ReceivedBy { get; set; }
    public DateTimeOffset? ReceivedAt { get; set; }
    public List<DonationMovement> Movements { get; set; } = [];
}

public sealed class DonationMovement
{
    public int Id { get; set; }
    public int DonationRecordId { get; set; }
    public DonationRecord DonationRecord { get; set; } = null!;
    [MaxLength(15)] public string Kind { get; set; } = "";
    [Precision(18, 2)] public decimal Quantity { get; set; }
    public int? EmergencyRequestId { get; set; }
    public EmergencyRequest? EmergencyRequest { get; set; }
    [MaxLength(450)] public string RecordedBy { get; set; } = "";
    public DateTimeOffset RecordedAt { get; set; }
    [MaxLength(500)] public string Note { get; set; } = "";
}

public sealed class DonationExpenditure
{
    public int Id { get; set; }
    public int? CampaignId { get; set; }
    public DonationCampaign? Campaign { get; set; }
    public int? EmergencyRequestId { get; set; }
    public EmergencyRequest? EmergencyRequest { get; set; }
    [Precision(18, 2)] public decimal Amount { get; set; }
    [MaxLength(3)] public string Currency { get; set; } = "";
    [MaxLength(500)] public string Description { get; set; } = "";
    [MaxLength(24)] public string Status { get; set; } = "PendingApproval";
    [MaxLength(450)] public string RecordedBy { get; set; } = "";
    public DateTimeOffset RecordedAt { get; set; }
    [MaxLength(450)] public string? ReviewedBy { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    [MaxLength(500)] public string? ReviewNote { get; set; }
}

public sealed class DonationAuditEvent
{
    public int Id { get; set; }
    [MaxLength(24)] public string EntityType { get; set; } = "";
    public int EntityId { get; set; }
    [MaxLength(40)] public string Action { get; set; } = "";
    [MaxLength(500)] public string Note { get; set; } = "";
    [MaxLength(450)] public string ActorId { get; set; } = "";
    public DateTimeOffset OccurredAt { get; set; }
}

public sealed class TriageRecommendation
{
    public int Id { get; set; }
    public int EmergencyRequestId { get; set; }
    public EmergencyRequest EmergencyRequest { get; set; } = null!;
    [MaxLength(12)] public string Priority { get; set; } = "";
    public int Score { get; set; }
    [MaxLength(40)] public string Confidence { get; set; } = "";
    public string ReasonsJson { get; set; } = "";
    [MaxLength(40)] public string Method { get; set; } = "";
    [MaxLength(450)] public string GeneratedBy { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    [MaxLength(12)] public string State { get; set; } = "Pending";
    [Timestamp] public byte[] Version { get; set; } = [];
    public List<TriageReview> Reviews { get; set; } = [];
}

public sealed class TriageReview
{
    public int Id { get; set; }
    public int TriageRecommendationId { get; set; }
    [MaxLength(12)] public string Action { get; set; } = "";
    [MaxLength(12)] public string? Priority { get; set; }
    [MaxLength(500)] public string Note { get; set; } = "";
    [MaxLength(450)] public string ActorId { get; set; } = "";
    public DateTimeOffset ReviewedAt { get; set; }
}

public sealed class CaseNotification
{
    public int Id { get; set; }
    [MaxLength(450)] public string UserId { get; set; } = "";
    public int EmergencyRequestId { get; set; }
    [MaxLength(220)] public string Message { get; set; } = "";
    /// <summary>Outbox event that produced this notice. Unique, so a re-processed event cannot notify twice.</summary>
    [MaxLength(120)] public string? EventKey { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? ReadAt { get; set; }
}
