using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using HumanitarianCrisis.Api.Models;
using HumanitarianCrisis.Api.Operations;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace HumanitarianCrisis.Api.Tests;

/// <summary>
/// Exercises the nine-role permission matrix through the real pipeline (JWT, role claims, [Authorize]).
/// A protected area counts as allowed when the response is anything other than 401/403.
/// </summary>
public sealed class RolePermissionMatrixTests
{
    private const string Password = "MatrixRole9!";

    // Area -> probe endpoint. Probes for missing ids return 404 when authorized and 403 when not.
    private static readonly (string Area, string Path)[] Areas =
    [
        ("Staff", "/api/operations-summary"),
        ("Cases", "/api/triage"),
        ("Logistics", "/api/resource-inventories"),
        ("Shelters", "/api/shelters/987654/placements"),
        ("Volunteers", "/api/volunteers"),
        ("Funding", "/api/donations"),
        ("FundingAudit", "/api/donations/audit"),
        ("PartnerContributions", "/api/organizations/987654/donations"),
        ("Admin", "/api/staff-roles"),
    ];

    public static TheoryData<string, string[]> Matrix => new()
    {
        { AppRoles.Viewer, [] },
        { AppRoles.Volunteer, [] },
        { AppRoles.Coordinator, ["Staff", "Cases", "Logistics", "Shelters", "Volunteers", "Funding", "PartnerContributions"] },
        { AppRoles.CaseManager, ["Staff", "Cases"] },
        { AppRoles.LogisticsManager, ["Staff", "Logistics"] },
        { AppRoles.ShelterAdministrator, ["Staff", "Shelters"] },
        { AppRoles.VolunteerCoordinator, ["Staff", "Volunteers"] },
        { AppRoles.FundingOfficer, ["Staff", "Funding", "FundingAudit", "PartnerContributions"] },
        { AppRoles.PartnerOfficer, ["Staff", "PartnerContributions"] },
        { AppRoles.Admin, ["Staff", "Cases", "Logistics", "Shelters", "Volunteers", "Funding", "FundingAudit", "PartnerContributions", "Admin"] },
    };

    [Theory]
    [MemberData(nameof(Matrix))]
    public async Task Each_role_reaches_only_its_permitted_areas(string role, string[] allowed)
    {
        using var app = new RecoveryApplication();
        using var client = app.Client();
        var token = await CreateAndLoginAsync(app, client, $"{role.ToLowerInvariant()}@example.invalid", role);

        foreach (var (area, path) in Areas)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var response = await client.SendAsync(request);
            var permitted = response.StatusCode is not (HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized);
            Assert.True(permitted == allowed.Contains(area),
                $"{role} on {area} ({path}) returned {(int)response.StatusCode}; expected {(allowed.Contains(area) ? "access" : "403")}.");
        }
    }

    [Fact]
    public async Task Admin_grants_and_revokes_specialist_roles_and_revocation_ends_sessions()
    {
        using var app = new RecoveryApplication();
        using var client = app.Client();
        var admin = await CreateAndLoginAsync(app, client, "matrix-admin@example.invalid", AppRoles.Admin);
        var staffToken = await CreateAndLoginAsync(app, client, "matrix-staff@example.invalid", AppRoles.LogisticsManager);
        var bearer = new AuthenticationHeaderValue("Bearer", admin);

        using (var roles = await SendAsync(client, HttpMethod.Get, "/api/staff-roles/roles", bearer))
        {
            Assert.Equal(HttpStatusCode.OK, roles.StatusCode);
            using var body = JsonDocument.Parse(await roles.Content.ReadAsStringAsync());
            Assert.Equal(10, body.RootElement.GetProperty("roles").GetArrayLength());
            Assert.DoesNotContain(body.RootElement.GetProperty("grantable").EnumerateArray(), item => item.GetString() == AppRoles.Admin);
        }

        foreach (var forbiddenRole in new[] { AppRoles.Admin, AppRoles.Viewer, "Superuser" })
        {
            using var rejected = await SendAsync(client, HttpMethod.Post, "/api/staff-roles", bearer,
                new { email = "matrix-staff@example.invalid", role = forbiddenRole });
            Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        }

        using (var grant = await SendAsync(client, HttpMethod.Post, "/api/staff-roles", bearer,
                   new { email = "matrix-staff@example.invalid", role = AppRoles.ShelterAdministrator }))
            Assert.Equal(HttpStatusCode.NoContent, grant.StatusCode);

        using (var list = await SendAsync(client, HttpMethod.Get, "/api/staff-roles?search=matrix-staff", bearer))
        {
            var text = await list.Content.ReadAsStringAsync();
            Assert.Contains(AppRoles.ShelterAdministrator, text);
            Assert.Contains(AppRoles.LogisticsManager, text);
            Assert.DoesNotContain("PasswordHash", text, StringComparison.OrdinalIgnoreCase);
        }

        // The staff token works before revocation and is rejected afterwards.
        using (var before = await SendAsync(client, HttpMethod.Get, "/api/resource-inventories", new AuthenticationHeaderValue("Bearer", staffToken)))
            Assert.Equal(HttpStatusCode.OK, before.StatusCode);
        using (var revoke = await SendAsync(client, HttpMethod.Delete, "/api/staff-roles", bearer,
                   new { email = "matrix-staff@example.invalid", role = AppRoles.LogisticsManager }))
            Assert.Equal(HttpStatusCode.NoContent, revoke.StatusCode);
        using (var after = await SendAsync(client, HttpMethod.Get, "/api/resource-inventories", new AuthenticationHeaderValue("Bearer", staffToken)))
            Assert.Equal(HttpStatusCode.Unauthorized, after.StatusCode);

        using (var nonAdmin = await SendAsync(client, HttpMethod.Get, "/api/staff-roles", new AuthenticationHeaderValue("Bearer", staffToken)))
            Assert.Equal(HttpStatusCode.Unauthorized, nonAdmin.StatusCode);
    }

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string path,
        AuthenticationHeaderValue bearer, object? body = null)
    {
        var request = new HttpRequestMessage(method, path) { Content = body is null ? null : JsonContent.Create(body) };
        request.Headers.Authorization = bearer;
        return await client.SendAsync(request);
    }

    private static async Task<string> CreateAndLoginAsync(RecoveryApplication app, HttpClient client, string email, string role)
    {
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = new ApplicationUser { UserName = email, Email = email, FullName = $"Synthetic {role}" };
            var created = await users.CreateAsync(user, Password);
            Assert.True(created.Succeeded, string.Join("; ", created.Errors.Select(error => error.Description)));
            var assigned = await users.AddToRoleAsync(user, role);
            Assert.True(assigned.Succeeded, string.Join("; ", assigned.Errors.Select(error => error.Description)));
        }
        using var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var body = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        return body.RootElement.GetProperty("accessToken").GetString()!;
    }
}
