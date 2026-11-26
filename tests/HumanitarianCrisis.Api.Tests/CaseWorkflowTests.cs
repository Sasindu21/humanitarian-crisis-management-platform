using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace HumanitarianCrisis.Api.Tests;

public sealed class CaseWorkflowTests
{
    [Fact]
    public async Task Citizen_cannot_read_staff_directory_or_modify_workflow()
    {
        using var app = new RecoveryApplication();
        using var client = app.Client();
        await app.RegisterAsync(client);
        var id = await RequestTimelineTests.SeedAsync(app);
        await RequestTimelineTests.SignInAsync(client, RecoveryApplication.ExistingEmail);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/case-workflow/staff")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/case-workflow")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/case-workflow/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Post(client, id, "Escalate", new byte[8])).StatusCode);
    }

    [Fact]
    public async Task Assignment_escalation_resolution_are_audited_and_stale_updates_are_rejected()
    {
        using var app = new RecoveryApplication();
        using var client = app.Client();
        await app.RegisterAsync(client);
        var id = await RequestTimelineTests.SeedAsync(app);
        var actor = await Grant(app, "Coordinator");
        await RequestTimelineTests.SignInAsync(client, RecoveryApplication.ExistingEmail);
        var staff = await client.GetFromJsonAsync<JsonElement>("/api/case-workflow/staff");
        Assert.Contains(staff.EnumerateArray(), row => row.GetProperty("id").GetString() == actor);
        using var assign = await Post(client, id, "Assign", new byte[8], actor);
        Assert.Equal(HttpStatusCode.OK, assign.StatusCode);
        var body = await assign.Content.ReadFromJsonAsync<JsonElement>();
        var version = body.GetProperty("version").GetBytesFromBase64();
        using var stale = await Post(client, id, "Escalate", new byte[8]);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        using var escalate = await Post(client, id, "Escalate", version);
        Assert.Equal(HttpStatusCode.OK, escalate.StatusCode);
        body = await escalate.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(body.GetProperty("isEscalated").GetBoolean());
        var overview = await client.GetFromJsonAsync<JsonElement>("/api/case-workflow");
        Assert.Contains(overview.EnumerateArray(), row => row.GetProperty("id").GetInt32() == id
            && row.GetProperty("isEscalated").GetBoolean());
        using var resolve = await Post(client, id, "ResolveEscalation", body.GetProperty("version").GetBytesFromBase64());
        Assert.Equal(HttpStatusCode.OK, resolve.StatusCode);
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Equal(3, await db.CaseWorkflowEvents.CountAsync());
        Assert.Equal(3, await db.OutboxEvents.CountAsync(row => row.EmergencyRequestId == id));
        Assert.False((await db.EmergencyRequests.SingleAsync(row => row.Id == id)).IsEscalated);
    }

    [Fact]
    public async Task Case_manager_cannot_resolve_escalation_and_citizen_history_redacts_reason()
    {
        using var app = new RecoveryApplication();
        using var client = app.Client();
        await app.RegisterAsync(client);
        var id = await RequestTimelineTests.SeedAsync(app);
        await Grant(app, "CaseManager");
        await RequestTimelineTests.SignInAsync(client, RecoveryApplication.ExistingEmail);
        using var escalate = await Post(client, id, "Escalate", new byte[8]);
        Assert.Equal(HttpStatusCode.OK, escalate.StatusCode);
        var body = await escalate.Content.ReadFromJsonAsync<JsonElement>();
        using var resolve = await Post(client, id, "ResolveEscalation", body.GetProperty("version").GetBytesFromBase64());
        Assert.Equal(HttpStatusCode.Forbidden, resolve.StatusCode);
        using (var scope = app.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = await users.FindByEmailAsync(RecoveryApplication.ExistingEmail);
            Assert.True((await users.RemoveFromRoleAsync(user!, "CaseManager")).Succeeded);
        }
        await RequestTimelineTests.SignInAsync(client, RecoveryApplication.ExistingEmail);
        var history = await client.GetStringAsync($"/api/emergency-requests/{id}/timeline");
        Assert.Contains("Escalate", history);
        Assert.DoesNotContain("Internal escalation reason", history);
    }

    [Fact]
    public async Task Invalid_assignee_and_closed_request_are_rejected_without_audit_events()
    {
        using var app = new RecoveryApplication();
        using var client = app.Client();
        await app.RegisterAsync(client);
        var id = await RequestTimelineTests.SeedAsync(app);
        var actor = await Grant(app, "Coordinator");
        await RequestTimelineTests.SignInAsync(client, RecoveryApplication.ExistingEmail);
        using var invalid = await Post(client, id, "Assign", new byte[8], "not-a-staff-account");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var request = await db.EmergencyRequests.SingleAsync(row => row.Id == id);
            request.Status = "Fulfilled";
            await db.SaveChangesAsync();
        }
        using var closed = await Post(client, id, "Assign", new byte[8], actor);
        Assert.Equal(HttpStatusCode.Conflict, closed.StatusCode);
        using var check = app.Services.CreateScope();
        Assert.Equal(0, await check.ServiceProvider.GetRequiredService<ApplicationDbContext>().CaseWorkflowEvents.CountAsync());
    }

    private static Task<HttpResponseMessage> Post(HttpClient client, int id, string action, byte[] version, string? actor = null) =>
        client.PostAsJsonAsync($"/api/case-workflow/{id}", new
        { action, version, assignedCaseWorkerId = actor, note = "Internal escalation reason" });

    private static async Task<string> Grant(RecoveryApplication app, string role)
    {
        using var scope = app.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await users.FindByEmailAsync(RecoveryApplication.ExistingEmail);
        Assert.True((await users.AddToRoleAsync(user!, role)).Succeeded);
        return user!.Id;
    }
}
