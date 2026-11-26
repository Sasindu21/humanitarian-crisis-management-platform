using System.Security.Claims;

namespace HumanitarianCrisis.Api.Operations;

/// <summary>
/// Application roles mapped to the nine SE205.3 principal actors. Existing role names are kept
/// so current accounts and tokens continue to work.
/// </summary>
public static class AppRoles
{
    public const string Admin = "Admin";                               // System Administrator
    public const string Coordinator = "Coordinator";                   // Emergency Coordinator
    public const string CaseManager = "CaseManager";                   // Incident / Case Manager
    public const string LogisticsManager = "LogisticsManager";         // Resource and Logistics Manager
    public const string ShelterAdministrator = "ShelterAdministrator"; // Shelter Administrator
    public const string VolunteerCoordinator = "VolunteerCoordinator"; // Volunteer Coordinator
    public const string FundingOfficer = "FundingOfficer";             // Donor / Funding Officer
    public const string PartnerOfficer = "PartnerOfficer";             // Partner Organisation Officer
    public const string Volunteer = "Volunteer";                       // Registered volunteer
    public const string Viewer = "Viewer";                             // Affected Person / Citizen

    public static readonly string[] All =
    [
        Admin, Coordinator, CaseManager, LogisticsManager, ShelterAdministrator,
        VolunteerCoordinator, FundingOfficer, PartnerOfficer, Volunteer, Viewer,
    ];

    /// <summary>Roles an administrator may grant through the API. Admin itself is never grantable.</summary>
    public static readonly string[] Grantable =
    [
        Coordinator, CaseManager, LogisticsManager, ShelterAdministrator,
        VolunteerCoordinator, FundingOfficer, PartnerOfficer, Volunteer,
    ];
}

/// <summary>
/// Permission groups used by [Authorize(Roles = ...)] and business-logic checks.
/// Admin and Coordinator keep every permission they had before the nine-role matrix;
/// each specialist role is added only to its own functional area.
/// </summary>
public static class OperationsAccess
{
    /// <summary>Operational staff: cross-cutting dashboards, summaries and analytics.</summary>
    public const string Staff = "Admin,Coordinator,CaseManager,LogisticsManager,ShelterAdministrator,VolunteerCoordinator,FundingOfficer,PartnerOfficer";

    /// <summary>Crisis events, assistance requests, case transitions and AI triage review.</summary>
    public const string Cases = "Admin,Coordinator,CaseManager";

    /// <summary>Staff who must see all assistance requests to match resources, shelters or volunteers.</summary>
    public const string CaseReaders = "Admin,Coordinator,CaseManager,LogisticsManager,ShelterAdministrator,VolunteerCoordinator";

    /// <summary>Resource types, inventory, allocations, dispatch and demand forecasting.</summary>
    public const string Logistics = "Admin,Coordinator,LogisticsManager";

    /// <summary>Shelter registration, capacity and placements.</summary>
    public const string Shelters = "Admin,Coordinator,ShelterAdministrator";

    /// <summary>Volunteer verification, matching and task assignment.</summary>
    public const string Volunteers = "Admin,Coordinator,VolunteerCoordinator";

    /// <summary>Campaigns, donation records, collections, distributions and expenditure recording.</summary>
    public const string Funding = "Admin,Coordinator,FundingOfficer";

    /// <summary>Read-only donation audit trail for transparency reporting.</summary>
    public const string FundingAudit = "Admin,FundingOfficer";

    /// <summary>Partner organisation registration and partner contributions.</summary>
    public const string Partners = "Admin,Coordinator,PartnerOfficer";

    /// <summary>Partner contribution records, readable by partner and funding staff.</summary>
    public const string PartnerContributions = "Admin,Coordinator,PartnerOfficer,FundingOfficer";

    /// <summary>Raise requests for additional supplies (logistics shortages, shelter needs).</summary>
    public const string SupplyRequesters = "Admin,Coordinator,LogisticsManager,ShelterAdministrator";

    /// <summary>See and answer supply requests: requesters plus partner organisation officers.</summary>
    public const string SupplyParticipants = "Admin,Coordinator,LogisticsManager,ShelterAdministrator,PartnerOfficer";

    public static bool InAnyRole(this ClaimsPrincipal user, string roles) =>
        roles.Split(',').Any(user.IsInRole);

    public static bool IsStaff(this ClaimsPrincipal user) => user.InAnyRole(Staff);

    public static string ActorId(this ClaimsPrincipal user) =>
        user.FindFirstValue("sub") ?? throw new InvalidOperationException("Authenticated user has no subject.");
}
