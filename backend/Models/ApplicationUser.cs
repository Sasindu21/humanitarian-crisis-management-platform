
using System;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace HumanitarianCrisis.Api.Models;

public class ApplicationUser : IdentityUser
{
    [Required]
    [StringLength(150)]
    public string FullName { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Preferred language for notifications: en, si or ta.</summary>
    [Required, RegularExpression("^(en|si|ta)$"), StringLength(2)]
    public string PreferredLanguage { get; set; } = "en";

    /// <summary>Explicit opt-in for case notifications by email.</summary>
    public bool EmailNotifications { get; set; }

    /// <summary>Explicit opt-in for case notifications by SMS to the stored phone number.</summary>
    public bool SmsNotifications { get; set; }

    [Range(1, 50)]
    public int? HouseholdSize { get; set; }

    [StringLength(300)]
    public string? AccessibilityNeeds { get; set; }

    /// <summary>
    /// Set by an administrator to suspend the account without deleting it. Sign-in and existing
    /// sessions are refused while set; clearing it restores access with the same password.
    /// </summary>
    public DateTimeOffset? DeactivatedAt { get; set; }
}

/// <summary>
/// Durable audit record of an administrative account action (role grant or revocation,
/// deactivation or reactivation). Rows are append-only.
/// </summary>
public class AdministrativeAuditEvent
{
    public long Id { get; set; }

    [Required, StringLength(40)]
    public string Action { get; set; } = string.Empty;

    [Required, StringLength(450)]
    public string ActorUserId { get; set; } = string.Empty;

    [Required, StringLength(450)]
    public string SubjectUserId { get; set; } = string.Empty;

    [StringLength(300)]
    public string? Detail { get; set; }

    public DateTimeOffset OccurredAt { get; set; }
}
