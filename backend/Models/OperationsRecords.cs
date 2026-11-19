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
    public DateTimeOffset? CompletedAt { get; set; }
}

public sealed class ReliefOrganization
{
    public int Id { get; set; }
    [MaxLength(150)] public string Name { get; set; } = "";
    [MaxLength(150)] public string District { get; set; } = "";
    [MaxLength(300)] public string? PublicWebsite { get; set; }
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
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? ReadAt { get; set; }
}
