using System.Security.Claims;

namespace HumanitarianCrisis.Api.Operations;

internal static class OperationsAccess
{
    public const string Staff = "Admin,Coordinator";

    public static bool IsStaff(this ClaimsPrincipal user) =>
        user.IsInRole("Admin") || user.IsInRole("Coordinator");

    public static string ActorId(this ClaimsPrincipal user) =>
        user.FindFirstValue("sub") ?? throw new InvalidOperationException("Authenticated user has no subject.");
}
