using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianCrisis.Api.Models;

/// <summary>
/// Supporting evidence (photo or document) attached to an assistance request. Content is stored in
/// the database, never under the web root, and is only returned as a download to the requester and
/// case staff. Type is verified from the file's leading bytes, not from the client-supplied name.
/// </summary>
public class RequestEvidence
{
    public int Id { get; set; }

    public int EmergencyRequestId { get; set; }

    [Required, StringLength(450)]
    public string UploadedByUserId { get; set; } = string.Empty;

    /// <summary>Sanitised display name; never used as a path.</summary>
    [Required, StringLength(120)]
    public string FileName { get; set; } = string.Empty;

    [Required, StringLength(40)]
    public string ContentType { get; set; } = string.Empty;

    public long SizeBytes { get; set; }

    [Required, StringLength(64)]
    public string Sha256 { get; set; } = string.Empty;

    public byte[] Content { get; set; } = [];

    public DateTimeOffset UploadedAt { get; set; }
}

/// <summary>
/// One entry in an assistance request's timeline. Written automatically whenever a request's status,
/// priority, escalation or merge changes (see <c>RequestHistoryInterceptor</c>), so the history is
/// complete regardless of which workflow made the change.
/// </summary>
public class RequestHistoryEntry
{
    public long Id { get; set; }

    public int EmergencyRequestId { get; set; }

    /// <summary>Lets an entry be recorded in the same save that creates the request.</summary>
    public EmergencyRequest? EmergencyRequest { get; set; }

    [Required, StringLength(40)]
    public string Action { get; set; } = string.Empty;

    [StringLength(30)]
    public string? FromValue { get; set; }

    [StringLength(30)]
    public string? ToValue { get; set; }

    [StringLength(500)]
    public string? Note { get; set; }

    [StringLength(450)]
    public string? ActorUserId { get; set; }

    public DateTimeOffset OccurredAt { get; set; }
}

/// <summary>
/// A request for additional supplies or support: from logistics when stock is short, or from a
/// shelter when capacity or supplies are insufficient. It can be addressed to one partner
/// organisation or left open to all partners. Recording a pledge never moves stock by itself.
/// </summary>
public class ResourceRequest
{
    public int Id { get; set; }

    [Timestamp]
    public byte[] Version { get; set; } = [];

    [Required, StringLength(200)]
    public string ItemDescription { get; set; } = string.Empty;

    public int? ResourceTypeId { get; set; }

    [Precision(18, 2)]
    [Range(typeof(decimal), "0.01", "9999999999999999.99")]
    public decimal Quantity { get; set; }

    [Required, StringLength(30)]
    public string Unit { get; set; } = string.Empty;

    [Required, StringLength(500)]
    public string Reason { get; set; } = string.Empty;

    [RegularExpression("^(Low|Medium|High|Critical)$")]
    [StringLength(10)]
    public string Urgency { get; set; } = "High";

    public int? ShelterId { get; set; }

    public int? EmergencyRequestId { get; set; }

    /// <summary>Partner organisation asked to help; null means any partner may respond.</summary>
    public int? ReliefOrganizationId { get; set; }

    [Required, RegularExpression("^(Open|Pledged|Fulfilled|Cancelled)$")]
    [StringLength(10)]
    public string Status { get; set; } = "Open";

    [Required, StringLength(450)]
    public string RequestedByUserId { get; set; } = string.Empty;

    [StringLength(450)]
    public string? RespondedByUserId { get; set; }

    [StringLength(500)]
    public string? ResponseNote { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? UpdatedAt { get; set; }
}
