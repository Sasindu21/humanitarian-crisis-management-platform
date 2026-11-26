using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace HumanitarianCrisis.Api.Tests;

public sealed class RequestTimelineTests
{
    [Fact]
    public async Task Timeline_is_owner_scoped_and_hides_staff_notes_and_identifiers()
    {
        using var app = new RecoveryApplication();
        using var client = app.Client();
        await app.RegisterAsync(client);
        var id = await SeedAsync(app);

        using var anonymous = await client.GetAsync($"/api/emergency-requests/{id}/timeline");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        await SignInAsync(client, RecoveryApplication.ExistingEmail);
        using var response = await client.GetAsync($"/api/emergency-requests/{id}/timeline");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var events = body.GetProperty("events").EnumerateArray().ToArray();
        Assert.Equal(new[] { "Submitted", "Assessed", "ReviewOverride" },
            events.Select(row => row.GetProperty("kind").GetString()).ToArray());
        Assert.All(events, row => Assert.Equal(JsonValueKind.Null, row.GetProperty("actorId").ValueKind));
        Assert.DoesNotContain("Staff-only review note", await response.Content.ReadAsStringAsync());
        var timestamps = events.Select(row => row.GetProperty("occurredAt").GetDateTimeOffset()).ToArray();
        Assert.Equal(timestamps.OrderBy(value => value), timestamps);

        await app.RegisterAsync(client, "other-citizen@example.invalid");
        await SignInAsync(client, "other-citizen@example.invalid");
        using var other = await client.GetAsync($"/api/emergency-requests/{id}/timeline");
        Assert.Equal(HttpStatusCode.NotFound, other.StatusCode);
    }

    [Fact]
    public async Task Case_staff_can_read_history_with_original_review_note()
    {
        using var app = new RecoveryApplication();
        using var client = app.Client();
        await app.RegisterAsync(client);
        var id = await SeedAsync(app);
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = await users.FindByEmailAsync(RecoveryApplication.ExistingEmail);
            Assert.True((await users.AddToRoleAsync(user!, "Coordinator")).Succeeded);
        }
        await SignInAsync(client, RecoveryApplication.ExistingEmail);
        using var response = await client.GetAsync($"/api/emergency-requests/{id}/timeline");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Staff-only review note", await response.Content.ReadAsStringAsync());
    }

    internal static async Task SignInAsync(HttpClient client, string email)
    {
        using var response = await client.PostAsJsonAsync("/api/auth/login",
            new { email, password = RecoveryApplication.OriginalPassword });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", body.GetProperty("accessToken").GetString());
    }

    internal static async Task<int> SeedAsync(RecoveryApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var owner = await users.FindByEmailAsync(RecoveryApplication.ExistingEmail);
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var time = DateTimeOffset.UtcNow.AddHours(-2);
        var request = new EmergencyRequest
        {
            RequesterUserId = owner!.Id, Version = new byte[8], RequestType = "Water",
            Description = "Synthetic water request", QuantityRequested = 5,
            UnitOfMeasure = "litres", RequestedAt = time.UtcDateTime,
            CrisisReport = new CrisisReport
            {
                Title = "Synthetic flood", Description = "Test incident",
                Location = "Galle", CrisisType = "Flood"
            }
        };
        db.EmergencyRequests.Add(request);
        db.TriageRecommendations.Add(new TriageRecommendation
        {
            EmergencyRequest = request, Priority = "High", Score = 50, Confidence = "Some signals",
            Method = "rules-test", ReasonsJson = "[]", Version = new byte[8],
            GeneratedBy = owner.Id, CreatedAt = time.AddMinutes(5), State = "Approved",
            Reviews = [new TriageReview
            {
                Action = "Override", Priority = "Medium", Note = "Staff-only review note",
                ActorId = owner.Id, ReviewedAt = time.AddMinutes(10)
            }]
        });
        await db.SaveChangesAsync();
        return request.Id;
    }
}
