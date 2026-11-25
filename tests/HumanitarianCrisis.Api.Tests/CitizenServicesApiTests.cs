using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Models;
using HumanitarianCrisis.Api.Operations;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace HumanitarianCrisis.Api.Tests;

public sealed class CitizenServicesApiTests
{
    private const string Password = "Citizen9!Service";

    [Fact]
    public async Task Announcements_are_published_by_case_staff_and_read_by_everyone()
    {
        using var app = new RecoveryApplication();
        using var client = app.Client();
        var citizen = await LoginAsync(app, client, "citizen@example.invalid", AppRoles.Viewer);
        var manager = await LoginAsync(app, client, "manager@example.invalid", AppRoles.CaseManager);
        var announcement = new { title = "Flood warning", message = "Move to higher ground.", severity = "Warning", language = "en", expiresInHours = 12 };

        using (var denied = await SendAsync(client, HttpMethod.Post, "/api/announcements", citizen, announcement))
            Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        using (var invalid = await SendAsync(client, HttpMethod.Post, "/api/announcements", manager, announcement with { }))
            Assert.Equal(HttpStatusCode.Created, invalid.StatusCode);
        using (var badSeverity = await SendAsync(client, HttpMethod.Post, "/api/announcements", manager,
                   new { title = "x title", message = "message", severity = "Panic", language = "en" }))
            Assert.Equal(HttpStatusCode.BadRequest, badSeverity.StatusCode);

        using var list = await SendAsync(client, HttpMethod.Get, "/api/announcements", citizen);
        using var body = JsonDocument.Parse(await list.Content.ReadAsStringAsync());
        var item = Assert.Single(body.RootElement.EnumerateArray());
        Assert.Equal("Flood warning", item.GetProperty("title").GetString());

        using (var withdraw = await SendAsync(client, HttpMethod.Put, $"/api/announcements/{item.GetProperty("id").GetInt32()}/withdraw", manager))
            Assert.Equal(HttpStatusCode.NoContent, withdraw.StatusCode);
        using var after = await SendAsync(client, HttpMethod.Get, "/api/announcements", citizen);
        Assert.Equal("[]", await after.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Feedback_is_accepted_once_from_the_requester_after_fulfilment()
    {
        using var app = new RecoveryApplication();
        using var client = app.Client();
        var citizen = await LoginAsync(app, client, "requester@example.invalid", AppRoles.Viewer);
        var other = await LoginAsync(app, client, "other@example.invalid", AppRoles.Viewer);
        var (requestId, ownerId) = await SeedRequestAsync(app, "requester@example.invalid", "Approved");
        var feedback = new { rating = 5, comment = "Delivered quickly." };

        using (var early = await SendAsync(client, HttpMethod.Post, $"/api/emergency-requests/{requestId}/feedback", citizen, feedback))
            Assert.Equal(HttpStatusCode.Conflict, early.StatusCode);
        await SetStatusAsync(app, requestId, "Fulfilled");
        using (var stranger = await SendAsync(client, HttpMethod.Post, $"/api/emergency-requests/{requestId}/feedback", other, feedback))
            Assert.Equal(HttpStatusCode.NotFound, stranger.StatusCode);
        using (var badRating = await SendAsync(client, HttpMethod.Post, $"/api/emergency-requests/{requestId}/feedback", citizen, new { rating = 9 }))
            Assert.Equal(HttpStatusCode.BadRequest, badRating.StatusCode);
        using (var accepted = await SendAsync(client, HttpMethod.Post, $"/api/emergency-requests/{requestId}/feedback", citizen, feedback))
            Assert.Equal(HttpStatusCode.Created, accepted.StatusCode);
        using (var repeat = await SendAsync(client, HttpMethod.Post, $"/api/emergency-requests/{requestId}/feedback", citizen, feedback))
            Assert.Equal(HttpStatusCode.Conflict, repeat.StatusCode);
        Assert.NotEmpty(ownerId);
    }

    [Fact]
    public async Task Profile_requires_an_international_phone_number_before_sms_opt_in()
    {
        using var app = new RecoveryApplication();
        using var client = app.Client();
        var citizen = await LoginAsync(app, client, "profile@example.invalid", AppRoles.Viewer);
        var profile = new { fullName = "Profile Person", preferredLanguage = "ta", phoneNumber = (string?)null,
            emailNotifications = true, smsNotifications = true, householdSize = 4, accessibilityNeeds = "Wheelchair" };

        using (var missingPhone = await SendAsync(client, HttpMethod.Put, "/api/account/profile", citizen, profile))
            Assert.Equal(HttpStatusCode.BadRequest, missingPhone.StatusCode);
        using (var localFormat = await SendAsync(client, HttpMethod.Put, "/api/account/profile", citizen, profile with { phoneNumber = "0771234567" }))
            Assert.Equal(HttpStatusCode.BadRequest, localFormat.StatusCode);
        using (var saved = await SendAsync(client, HttpMethod.Put, "/api/account/profile", citizen, profile with { phoneNumber = "+94771234567" }))
            Assert.Equal(HttpStatusCode.OK, saved.StatusCode);

        using var read = await SendAsync(client, HttpMethod.Get, "/api/account/profile", citizen);
        using var body = JsonDocument.Parse(await read.Content.ReadAsStringAsync());
        Assert.Equal("ta", body.RootElement.GetProperty("preferredLanguage").GetString());
        Assert.True(body.RootElement.GetProperty("smsNotifications").GetBoolean());
        Assert.Equal(4, body.RootElement.GetProperty("householdSize").GetInt32());
    }

    [Fact]
    public async Task Geocoding_rejects_points_outside_sri_lanka_and_reports_need_staff_access()
    {
        using var app = new RecoveryApplication();
        using var client = app.Client();
        var citizen = await LoginAsync(app, client, "geo@example.invalid", AppRoles.Viewer);
        var logistics = await LoginAsync(app, client, "logistics@example.invalid", AppRoles.LogisticsManager);

        using (var outside = await SendAsync(client, HttpMethod.Get, "/api/geocoding/reverse?lat=51.5&lon=-0.12", citizen))
            Assert.Equal(HttpStatusCode.BadRequest, outside.StatusCode);
        using (var shortQuery = await SendAsync(client, HttpMethod.Get, "/api/geocoding/search?q=a", citizen))
            Assert.Equal(HttpStatusCode.BadRequest, shortQuery.StatusCode);
        using (var anonymous = await client.GetAsync("/api/geocoding/search?q=Colombo"))
            Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        using (var denied = await SendAsync(client, HttpMethod.Get, "/api/reports/requests.csv", citizen))
            Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        using (var csv = await SendAsync(client, HttpMethod.Get, "/api/reports/coverage.csv", logistics))
        {
            Assert.Equal(HttpStatusCode.OK, csv.StatusCode);
            Assert.Equal("text/csv", csv.Content.Headers.ContentType?.MediaType);
            Assert.StartsWith("Province,District", (await csv.Content.ReadAsStringAsync()).TrimStart('﻿'));
        }
        using (var shortages = await SendAsync(client, HttpMethod.Get, "/api/shortages", logistics))
            Assert.Equal(HttpStatusCode.OK, shortages.StatusCode);
        using (var shortagesDenied = await SendAsync(client, HttpMethod.Get, "/api/shortages", citizen))
            Assert.Equal(HttpStatusCode.Forbidden, shortagesDenied.StatusCode);
    }

    private static async Task<(int RequestId, string OwnerId)> SeedRequestAsync(RecoveryApplication app, string ownerEmail, string status)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var owner = await scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>().FindByEmailAsync(ownerEmail);
        var report = new CrisisReport { Title = "Synthetic flood", Description = "Synthetic test record", Location = "Test",
            CrisisType = "Flood", Severity = "High", Status = "Active", AffectedPeople = 10 };
        db.CrisisReports.Add(report);
        await db.SaveChangesAsync();
        var request = new EmergencyRequest { CrisisReportId = report.Id, RequesterUserId = owner!.Id, RequestType = "Food",
            Description = "Synthetic test request", QuantityRequested = 5, UnitOfMeasure = "packs", Status = status };
        db.EmergencyRequests.Add(request);
        await db.SaveChangesAsync();
        return (request.Id, owner.Id);
    }

    private static async Task SetStatusAsync(RecoveryApplication app, int requestId, string status)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var request = await db.EmergencyRequests.FindAsync(requestId);
        request!.Status = status;
        await db.SaveChangesAsync();
    }

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string path, string token, object? body = null)
    {
        var request = new HttpRequestMessage(method, path) { Content = body is null ? null : JsonContent.Create(body) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await client.SendAsync(request);
    }

    private static async Task<string> LoginAsync(RecoveryApplication app, HttpClient client, string email, string role)
    {
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = new ApplicationUser { UserName = email, Email = email, FullName = $"Synthetic {role}" };
            Assert.True((await users.CreateAsync(user, Password)).Succeeded);
            Assert.True((await users.AddToRoleAsync(user, role)).Succeeded);
        }
        using var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var body = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        return body.RootElement.GetProperty("accessToken").GetString()!;
    }
}
