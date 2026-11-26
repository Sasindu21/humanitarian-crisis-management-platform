using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using HumanitarianCrisis.Api.Controllers;
using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Models;
using HumanitarianCrisis.Api.Operations;
using HumanitarianCrisis.Api.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace HumanitarianCrisis.Api.Tests;

/// <summary>Escalation, merge, timeline, evidence upload, supply requests, briefings, assistant and routing.</summary>
public sealed class CaseCoordinationTests
{
    private const string Password = "CaseFlow7!";
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, 0x49, 0x48, 0x44, 0x52];

    private sealed class Scenario : IDisposable
    {
        public RecoveryApplication App { get; } = new();
        public HttpClient Client { get; }
        public Dictionary<string, AuthenticationHeaderValue> Tokens { get; } = [];
        public int CrisisId { get; private set; }

        public Scenario() => Client = App.Client();

        public async Task<AuthenticationHeaderValue> UserAsync(string key, string? role)
        {
            var email = $"{key}@example.invalid";
            await using (var scope = App.Services.CreateAsyncScope())
            {
                var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
                var user = new ApplicationUser { UserName = email, Email = email, FullName = $"Synthetic {key}" };
                Assert.True((await users.CreateAsync(user, Password)).Succeeded);
                if (role is not null) Assert.True((await users.AddToRoleAsync(user, role)).Succeeded);
            }
            using var login = await Client.PostAsJsonAsync("/api/auth/login", new { email, password = Password });
            using var body = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
            return Tokens[key] = new AuthenticationHeaderValue("Bearer", body.RootElement.GetProperty("accessToken").GetString());
        }

        public async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string key, object? body = null, HttpContent? content = null)
        {
            var request = new HttpRequestMessage(method, path) { Content = content ?? (body is null ? null : JsonContent.Create(body)) };
            request.Headers.Authorization = key == "anonymous" ? null : Tokens[key];
            return await Client.SendAsync(request);
        }

        public async Task<JsonElement> JsonAsync(HttpMethod method, string path, string key, object? body = null, HttpStatusCode expected = HttpStatusCode.OK)
        {
            using var response = await SendAsync(method, path, key, body);
            var text = await response.Content.ReadAsStringAsync();
            Assert.True(response.StatusCode == expected, $"{method} {path} as {key}: {(int)response.StatusCode} {text}");
            return text.Length == 0 ? default : JsonDocument.Parse(text).RootElement.Clone();
        }

        public async Task SetUpAsync()
        {
            await UserAsync("case", AppRoles.CaseManager);
            await UserAsync("citizen", null);
            await UserAsync("other", null);
            CrisisId = (await JsonAsync(HttpMethod.Post, "/api/crisis-reports", "case", new
            {
                title = "Synthetic flood", description = "Coordination test scenario", location = "Colombo",
                crisisType = "Flood", severity = "High", affectedPeople = 50,
            }, HttpStatusCode.Created)).GetProperty("id").GetInt32();
        }

        public async Task<int> RequestAsync(string key, string type = "Food", string priority = "Medium") =>
            (await JsonAsync(HttpMethod.Post, "/api/emergency-requests", key, new
            {
                crisisReportId = CrisisId, requestType = type, description = $"Synthetic {type} need for coordination tests",
                quantityRequested = 3, unitOfMeasure = "packs", priority,
            }, HttpStatusCode.Created)).GetProperty("id").GetInt32();

        public void Dispose()
        {
            Client.Dispose();
            App.Dispose();
        }
    }

    [Fact]
    public async Task Case_staff_escalate_requests_and_the_timeline_records_who_and_why()
    {
        using var s = new Scenario();
        await s.SetUpAsync();
        var id = await s.RequestAsync("citizen", priority: "Low");

        using (var citizenTry = await s.SendAsync(HttpMethod.Post, $"/api/emergency-requests/{id}/escalate", "citizen", new { reason = "Please hurry" }))
            Assert.Equal(HttpStatusCode.Forbidden, citizenTry.StatusCode);
        var escalated = await s.JsonAsync(HttpMethod.Post, $"/api/emergency-requests/{id}/escalate", "case", new { reason = "Elderly person without medication" });
        Assert.True(escalated.GetProperty("isEscalated").GetBoolean());
        Assert.Equal("High", escalated.GetProperty("priority").GetString());
        using (var twice = await s.SendAsync(HttpMethod.Post, $"/api/emergency-requests/{id}/escalate", "case", new { reason = "Again please" }))
            Assert.Equal(HttpStatusCode.Conflict, twice.StatusCode);

        var summary = await s.JsonAsync(HttpMethod.Get, "/api/operations-summary", "case");
        Assert.Equal(1, summary.GetProperty("escalatedRequests").GetInt32());

        var staffView = (await s.JsonAsync(HttpMethod.Get, $"/api/emergency-requests/{id}/history", "case")).EnumerateArray().ToList();
        Assert.Equal(["Submitted", "PriorityChanged", "Escalated"], staffView.Select(row => row.GetProperty("action").GetString()));
        var escalation = staffView.Single(row => row.GetProperty("action").GetString() == "Escalated");
        Assert.Equal("Elderly person without medication", escalation.GetProperty("note").GetString());
        Assert.False(string.IsNullOrEmpty(escalation.GetProperty("actorUserId").GetString()));

        // The requester sees the same timeline without staff identities; other people see nothing.
        var ownerView = (await s.JsonAsync(HttpMethod.Get, $"/api/emergency-requests/{id}/history", "citizen")).EnumerateArray().ToList();
        Assert.Equal(3, ownerView.Count);
        Assert.All(ownerView, row => Assert.Equal(JsonValueKind.Null, row.GetProperty("actorUserId").ValueKind));
        using (var foreign = await s.SendAsync(HttpMethod.Get, $"/api/emergency-requests/{id}/history", "other"))
            Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);

        await using var scope = s.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Contains(await db.OutboxEvents.Select(row => row.PayloadJson).ToListAsync(), payload => payload.Contains("escalated your assistance request"));

        await s.JsonAsync(HttpMethod.Delete, $"/api/emergency-requests/{id}/escalation", "case", expected: HttpStatusCode.NoContent);
        Assert.Equal(0, (await s.JsonAsync(HttpMethod.Get, "/api/operations-summary", "case")).GetProperty("escalatedRequests").GetInt32());
    }

    [Fact]
    public async Task Duplicates_are_merged_without_deleting_them_and_only_for_the_same_need()
    {
        using var s = new Scenario();
        await s.SetUpAsync();
        var original = await s.RequestAsync("citizen", priority: "Medium");
        var duplicate = await s.RequestAsync("other", priority: "Critical");
        var differentNeed = await s.RequestAsync("other", type: "Water");

        using (var self = await s.SendAsync(HttpMethod.Post, $"/api/emergency-requests/{duplicate}/merge", "case", new { intoRequestId = duplicate }))
            Assert.Equal(HttpStatusCode.BadRequest, self.StatusCode);
        using (var mismatch = await s.SendAsync(HttpMethod.Post, $"/api/emergency-requests/{differentNeed}/merge", "case", new { intoRequestId = original }))
            Assert.Equal(HttpStatusCode.Conflict, mismatch.StatusCode);
        using (var citizenTry = await s.SendAsync(HttpMethod.Post, $"/api/emergency-requests/{duplicate}/merge", "citizen", new { intoRequestId = original }))
            Assert.Equal(HttpStatusCode.Forbidden, citizenTry.StatusCode);

        var merged = await s.JsonAsync(HttpMethod.Post, $"/api/emergency-requests/{duplicate}/merge", "case", new { intoRequestId = original, note = "Same household" });
        Assert.Equal("Cancelled", merged.GetProperty("merged").GetProperty("status").GetString());
        Assert.Equal(original, merged.GetProperty("merged").GetProperty("mergedIntoRequestId").GetInt32());
        Assert.Equal("Critical", merged.GetProperty("into").GetProperty("priority").GetString());

        // The duplicate still exists for its requester and the audit trail.
        var kept = await s.JsonAsync(HttpMethod.Get, $"/api/emergency-requests/{duplicate}", "other");
        Assert.Equal("Cancelled", kept.GetProperty("status").GetString());
        var sourceHistory = (await s.JsonAsync(HttpMethod.Get, $"/api/emergency-requests/{duplicate}/history", "case")).EnumerateArray().Select(row => row.GetProperty("action").GetString());
        Assert.Contains("Merged", sourceHistory);
        Assert.Contains("StatusChanged", sourceHistory);
        var targetHistory = (await s.JsonAsync(HttpMethod.Get, $"/api/emergency-requests/{original}/history", "case")).EnumerateArray().ToList();
        Assert.Contains(targetHistory, row => row.GetProperty("action").GetString() == "MergedFrom" && row.GetProperty("toValue").GetString() == $"#{duplicate}");

        using (var again = await s.SendAsync(HttpMethod.Post, $"/api/emergency-requests/{duplicate}/merge", "case", new { intoRequestId = original }))
            Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    [Fact]
    public async Task Open_requests_are_cancelled_with_a_reason_instead_of_deleted_so_the_crisis_can_close()
    {
        using var s = new Scenario();
        await s.SetUpAsync();
        var id = await s.RequestAsync("citizen");
        await s.JsonAsync(HttpMethod.Put, $"/api/crisis-reports/{s.CrisisId}/status", "case", new { status = "Active" });

        // An open request blocks closure; deleting it is refused because its case history is kept.
        await s.JsonAsync(HttpMethod.Put, $"/api/crisis-reports/{s.CrisisId}/status", "case", new { status = "Closed" }, HttpStatusCode.Conflict);
        var deletion = await s.JsonAsync(HttpMethod.Delete, $"/api/emergency-requests/{id}", "case", expected: HttpStatusCode.Conflict);
        Assert.Contains("Cancel it with a reason", deletion.GetProperty("message").GetString());

        using (var citizenTry = await s.SendAsync(HttpMethod.Post, $"/api/emergency-requests/{id}/cancel", "citizen", new { reason = "Changed my mind" }))
            Assert.Equal(HttpStatusCode.Forbidden, citizenTry.StatusCode);
        using (var noReason = await s.SendAsync(HttpMethod.Post, $"/api/emergency-requests/{id}/cancel", "case", new { reason = "" }))
            Assert.Equal(HttpStatusCode.BadRequest, noReason.StatusCode);
        var cancelled = await s.JsonAsync(HttpMethod.Post, $"/api/emergency-requests/{id}/cancel", "case", new { reason = "Requester confirmed help is no longer needed" });
        Assert.Equal("Cancelled", cancelled.GetProperty("status").GetString());
        await s.JsonAsync(HttpMethod.Post, $"/api/emergency-requests/{id}/cancel", "case", new { reason = "Second attempt" }, HttpStatusCode.Conflict);

        var history = (await s.JsonAsync(HttpMethod.Get, $"/api/emergency-requests/{id}/history", "case")).EnumerateArray().ToList();
        var entry = Assert.Single(history, row => row.GetProperty("action").GetString() == "Cancelled");
        Assert.Equal("Requester confirmed help is no longer needed", entry.GetProperty("note").GetString());
        Assert.Contains(history, row => row.GetProperty("action").GetString() == "Submitted");
        Assert.Equal("Cancelled", (await s.JsonAsync(HttpMethod.Get, $"/api/emergency-requests/{id}", "citizen")).GetProperty("status").GetString());

        var closed = await s.JsonAsync(HttpMethod.Put, $"/api/crisis-reports/{s.CrisisId}/status", "case", new { status = "Closed" });
        Assert.Equal("Closed", closed.GetProperty("status").GetString());
        await s.JsonAsync(HttpMethod.Post, "/api/emergency-requests", "citizen", new
        {
            crisisReportId = s.CrisisId, requestType = "Food", description = "A request after the crisis closed",
            quantityRequested = 1, unitOfMeasure = "packs", priority = "Low",
        }, HttpStatusCode.BadRequest);

        await using var scope = s.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Contains(await db.OutboxEvents.Select(row => row.PayloadJson).ToListAsync(), payload => payload.Contains("closed your assistance request without further action"));
    }

    private static MultipartFormDataContent File(byte[] bytes, string name, string contentType = "image/png")
    {
        var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        return new MultipartFormDataContent { { content, "file", name } };
    }

    [Fact]
    public async Task Evidence_uploads_are_type_checked_size_limited_private_and_downloaded_as_attachments()
    {
        using var s = new Scenario();
        await s.SetUpAsync();
        var id = await s.RequestAsync("citizen");

        using (var upload = await s.SendAsync(HttpMethod.Post, $"/api/emergency-requests/{id}/evidence", "citizen", content: File(Png, "../../etc/flood photo<script>.png")))
        {
            Assert.Equal(HttpStatusCode.Created, upload.StatusCode);
            using var body = JsonDocument.Parse(await upload.Content.ReadAsStringAsync());
            Assert.Equal("flood photoscript.png", body.RootElement.GetProperty("fileName").GetString());
            Assert.Equal("image/png", body.RootElement.GetProperty("contentType").GetString());
        }
        using (var disguised = await s.SendAsync(HttpMethod.Post, $"/api/emergency-requests/{id}/evidence", "citizen",
                   content: File(Encoding.UTF8.GetBytes("<html><script>alert(1)</script></html>"), "photo.png")))
            Assert.Equal(HttpStatusCode.UnsupportedMediaType, disguised.StatusCode);
        using (var duplicate = await s.SendAsync(HttpMethod.Post, $"/api/emergency-requests/{id}/evidence", "citizen", content: File(Png, "again.png")))
            Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        var tooLarge = new byte[CaseCoordinationController.MaxEvidenceBytes + 1];
        Png.CopyTo(tooLarge, 0);
        using (var large = await s.SendAsync(HttpMethod.Post, $"/api/emergency-requests/{id}/evidence", "citizen", content: File(tooLarge, "large.png")))
            Assert.True(large.StatusCode is HttpStatusCode.RequestEntityTooLarge or HttpStatusCode.BadRequest, $"{(int)large.StatusCode}");
        using (var foreignUpload = await s.SendAsync(HttpMethod.Post, $"/api/emergency-requests/{id}/evidence", "other", content: File([.. Png, 1], "x.png")))
            Assert.Equal(HttpStatusCode.NotFound, foreignUpload.StatusCode);

        var list = (await s.JsonAsync(HttpMethod.Get, $"/api/emergency-requests/{id}/evidence", "case")).EnumerateArray().ToList();
        var evidenceId = Assert.Single(list).GetProperty("id").GetInt32();
        using (var download = await s.SendAsync(HttpMethod.Get, $"/api/emergency-requests/{id}/evidence/{evidenceId}", "case"))
        {
            Assert.Equal(HttpStatusCode.OK, download.StatusCode);
            Assert.Equal("attachment", download.Content.Headers.ContentDisposition?.DispositionType);
            Assert.Contains("sandbox", download.Headers.GetValues("Content-Security-Policy").Single());
            Assert.Equal(Png, await download.Content.ReadAsByteArrayAsync());
        }
        using (var foreign = await s.SendAsync(HttpMethod.Get, $"/api/emergency-requests/{id}/evidence/{evidenceId}", "other"))
            Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);

        for (var extra = 1; extra < CaseCoordinationController.MaxEvidencePerRequest; extra++)
            using (var more = await s.SendAsync(HttpMethod.Post, $"/api/emergency-requests/{id}/evidence", "citizen", content: File([.. Png, (byte)extra], $"p{extra}.png")))
                Assert.Equal(HttpStatusCode.Created, more.StatusCode);
        using (var sixth = await s.SendAsync(HttpMethod.Post, $"/api/emergency-requests/{id}/evidence", "citizen", content: File([.. Png, 99], "p6.png")))
            Assert.Equal(HttpStatusCode.Conflict, sixth.StatusCode);
        Assert.Contains((await s.JsonAsync(HttpMethod.Get, $"/api/emergency-requests/{id}/history", "citizen")).EnumerateArray(),
            row => row.GetProperty("action").GetString() == "EvidenceAdded");
    }

    [Fact]
    public async Task Case_staff_page_filter_search_and_sort_requests_on_the_server()
    {
        using var s = new Scenario();
        await s.SetUpAsync();
        for (var index = 0; index < 7; index++) await s.RequestAsync("citizen", type: index % 2 == 0 ? "Food" : "Water", priority: index == 3 ? "Critical" : "Low");
        var escalatedId = await s.RequestAsync("other", type: "Rescue");
        await s.JsonAsync(HttpMethod.Post, $"/api/emergency-requests/{escalatedId}/escalate", "case", new { reason = "Needs immediate rescue" });

        var first = await s.JsonAsync(HttpMethod.Get, "/api/emergency-requests/search?page=1&pageSize=3", "case");
        Assert.Equal((8, 3, 3), (first.GetProperty("total").GetInt32(), first.GetProperty("items").GetArrayLength(), first.GetProperty("totalPages").GetInt32()));
        Assert.Equal(escalatedId, first.GetProperty("items")[0].GetProperty("id").GetInt32()); // newest first
        var last = await s.JsonAsync(HttpMethod.Get, "/api/emergency-requests/search?page=3&pageSize=3", "case");
        Assert.Equal(2, last.GetProperty("items").GetArrayLength());

        Assert.Equal(4, (await s.JsonAsync(HttpMethod.Get, "/api/emergency-requests/search?type=Food", "case")).GetProperty("total").GetInt32());
        Assert.Equal(1, (await s.JsonAsync(HttpMethod.Get, "/api/emergency-requests/search?escalated=true", "case")).GetProperty("total").GetInt32());
        var byPriority = await s.JsonAsync(HttpMethod.Get, "/api/emergency-requests/search?sort=priority&pageSize=1", "case");
        Assert.Equal("Critical", byPriority.GetProperty("items")[0].GetProperty("priority").GetString());
        var byNumber = await s.JsonAsync(HttpMethod.Get, $"/api/emergency-requests/search?search=%23{escalatedId}", "case");
        Assert.Equal(escalatedId, Assert.Single(byNumber.GetProperty("items").EnumerateArray()).GetProperty("id").GetInt32());
        Assert.Equal(8, (await s.JsonAsync(HttpMethod.Get, "/api/emergency-requests/search?search=Synthetic", "case")).GetProperty("total").GetInt32());

        using (var invalid = await s.SendAsync(HttpMethod.Get, "/api/emergency-requests/search?pageSize=1000&sort=random", "case"))
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using (var citizen = await s.SendAsync(HttpMethod.Get, "/api/emergency-requests/search", "citizen"))
            Assert.Equal(HttpStatusCode.Forbidden, citizen.StatusCode);
    }

    [Theory]
    [InlineData("Family trapped on the roof, water rising", "Rescue")]
    [InlineData("My mother needs insulin, she is diabetic and sick", "Medicine")]
    [InlineData("අපට පානීය වතුර නැත", "Water")]
    [InlineData("எங்களுக்கு உணவு இல்லை, பசி", "Food")]
    [InlineData("Need a wheelchair accessible place", "Accessibility")]
    [InlineData("Please help", null)]
    public void Requests_are_classified_from_their_description(string description, string? expected) =>
        Assert.Equal(expected, RequestClassifier.Suggest(description));

    [Fact]
    public async Task Triage_flags_a_category_that_does_not_match_the_description()
    {
        using var s = new Scenario();
        await s.SetUpAsync();
        var id = (await s.JsonAsync(HttpMethod.Post, "/api/emergency-requests", "citizen", new
        {
            crisisReportId = s.CrisisId, requestType = "Food", description = "Grandfather needs his insulin medication, he is sick",
            quantityRequested = 1, unitOfMeasure = "packs", priority = "High",
        }, HttpStatusCode.Created)).GetProperty("id").GetInt32();
        var recommendation = await s.JsonAsync(HttpMethod.Post, $"/api/triage/{id}", "case", expected: HttpStatusCode.Created);
        Assert.Contains(recommendation.GetProperty("reasons").EnumerateArray(),
            reason => reason.GetString()!.Contains("suggests Medicine, but the requester selected Food"));
        // Advisory only: the requester's category is unchanged.
        Assert.Equal("Food", (await s.JsonAsync(HttpMethod.Get, $"/api/emergency-requests/{id}", "case")).GetProperty("requestType").GetString());
    }

    [Fact]
    public async Task Citizens_can_request_transportation_and_accessibility_assistance()
    {
        using var s = new Scenario();
        await s.SetUpAsync();
        var transport = await s.RequestAsync("citizen", type: "Transport");
        var accessibility = await s.RequestAsync("citizen", type: "Accessibility");
        Assert.Equal("Transport", (await s.JsonAsync(HttpMethod.Get, $"/api/emergency-requests/{transport}", "citizen")).GetProperty("requestType").GetString());
        var recommendation = await s.JsonAsync(HttpMethod.Post, $"/api/triage/{accessibility}", "case", expected: HttpStatusCode.Created);
        Assert.Contains("Accessibility", string.Join(" ", recommendation.GetProperty("reasons").EnumerateArray().Select(reason => reason.GetString())));
        using var invalid = await s.SendAsync(HttpMethod.Post, "/api/emergency-requests", "citizen", new
        {
            crisisReportId = s.CrisisId, requestType = "Helicopter", description = "Unsupported request type for validation", quantityRequested = 1, unitOfMeasure = "trip", priority = "Low",
        });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Theory]
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 }, "image/jpeg")]
    [InlineData(new byte[] { 0x25, 0x50, 0x44, 0x46, 0x2D, 0x31 }, "application/pdf")]
    [InlineData(new byte[] { 0x52, 0x49, 0x46, 0x46, 0, 0, 0, 0, 0x57, 0x45, 0x42, 0x50 }, "image/webp")]
    [InlineData(new byte[] { 0x4D, 0x5A, 0x90, 0x00 }, null)]
    [InlineData(new byte[] { 0x3C, 0x73, 0x76, 0x67 }, null)]
    public void File_types_are_detected_from_content_not_names(byte[] bytes, string? expected) =>
        Assert.Equal(expected, CaseCoordinationController.DetectType(bytes)?.ContentType);

    [Fact]
    public async Task Shelters_and_logistics_request_supplies_that_partners_pledge_and_requesters_confirm()
    {
        using var s = new Scenario();
        await s.SetUpAsync();
        await s.UserAsync("shelter", AppRoles.ShelterAdministrator);
        await s.UserAsync("partner", AppRoles.PartnerOfficer);
        await s.UserAsync("logistics", AppRoles.LogisticsManager);
        var shelterId = (await s.JsonAsync(HttpMethod.Post, "/api/shelters", "shelter", new
        {
            name = "Synthetic hall", district = "Colombo", address = "Main road", accessibility = "Ramp", capacity = 20,
        }, HttpStatusCode.Created)).GetProperty("id").GetInt32();

        using (var noShelter = await s.SendAsync(HttpMethod.Post, "/api/resource-requests", "shelter", new
               { itemDescription = "Sleeping mats", quantity = 20, unit = "mats", reason = "New arrivals tonight", urgency = "High" }))
            Assert.Equal(HttpStatusCode.BadRequest, noShelter.StatusCode);
        using (var partnerCreate = await s.SendAsync(HttpMethod.Post, "/api/resource-requests", "partner", new
               { itemDescription = "Mats", quantity = 1, unit = "mats", reason = "Not allowed here", urgency = "Low", shelterId }))
            Assert.Equal(HttpStatusCode.Forbidden, partnerCreate.StatusCode);
        var created = await s.JsonAsync(HttpMethod.Post, "/api/resource-requests", "shelter", new
        {
            itemDescription = "Sleeping mats", quantity = 20, unit = "mats", reason = "Capacity raised for new arrivals", urgency = "High", shelterId,
        }, HttpStatusCode.Created);
        var requestId = created.GetProperty("id").GetInt32();
        await s.JsonAsync(HttpMethod.Post, "/api/resource-requests", "logistics", new
        {
            itemDescription = "Dry rations", quantity = 100, unit = "packs", reason = "Stock below open demand", urgency = "Critical",
        }, HttpStatusCode.Created);

        using (var citizen = await s.SendAsync(HttpMethod.Get, "/api/resource-requests", "citizen"))
            Assert.Equal(HttpStatusCode.Forbidden, citizen.StatusCode);
        var list = (await s.JsonAsync(HttpMethod.Get, "/api/resource-requests?openOnly=true", "partner")).EnumerateArray().ToList();
        Assert.Equal(2, list.Count);
        Assert.Contains(list, row => row.GetProperty("shelterName").GetString() == "Synthetic hall");

        Assert.Equal("Pledged", (await s.JsonAsync(HttpMethod.Put, $"/api/resource-requests/{requestId}/pledge", "partner", new { note = "Delivering tomorrow" })).GetProperty("status").GetString());
        using (var partnerFulfil = await s.SendAsync(HttpMethod.Put, $"/api/resource-requests/{requestId}/fulfil", "partner", new { }))
            Assert.Equal(HttpStatusCode.Forbidden, partnerFulfil.StatusCode);
        Assert.Equal("Fulfilled", (await s.JsonAsync(HttpMethod.Put, $"/api/resource-requests/{requestId}/fulfil", "shelter", new { note = "Received" })).GetProperty("status").GetString());
        using (var cancelClosed = await s.SendAsync(HttpMethod.Put, $"/api/resource-requests/{requestId}/cancel", "shelter", new { }))
            Assert.Equal(HttpStatusCode.Conflict, cancelClosed.StatusCode);
    }

    [Fact]
    public async Task Crisis_briefings_are_generated_in_three_languages_for_staff_only()
    {
        using var s = new Scenario();
        await s.SetUpAsync();
        var id = await s.RequestAsync("citizen", priority: "Critical");
        await s.JsonAsync(HttpMethod.Post, $"/api/emergency-requests/{id}/escalate", "case", new { reason = "Life-threatening situation" });

        var english = await s.JsonAsync(HttpMethod.Get, $"/api/crisis-reports/{s.CrisisId}/briefing?language=en", "case");
        var lines = string.Join(" ", english.GetProperty("lines").EnumerateArray().Select(line => line.GetString()));
        Assert.Contains("1 open requests (1 critical, 1 escalated", lines);
        Assert.Contains("verify before sharing", lines);
        Assert.Matches("[඀-෿]", string.Join(" ", (await s.JsonAsync(HttpMethod.Get, $"/api/crisis-reports/{s.CrisisId}/briefing?language=si", "case")).GetProperty("lines").EnumerateArray()));
        Assert.Matches("[஀-௿]", string.Join(" ", (await s.JsonAsync(HttpMethod.Get, $"/api/crisis-reports/{s.CrisisId}/briefing?language=ta", "case")).GetProperty("lines").EnumerateArray()));
        using (var invalid = await s.SendAsync(HttpMethod.Get, $"/api/crisis-reports/{s.CrisisId}/briefing?language=fr", "case"))
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using (var citizen = await s.SendAsync(HttpMethod.Get, $"/api/crisis-reports/{s.CrisisId}/briefing", "citizen"))
            Assert.Equal(HttpStatusCode.Forbidden, citizen.StatusCode);
    }

    [Theory]
    [InlineData("My father is trapped and injured", "en", "emergency", "119")]
    [InlineData("ගින්නක් ඇති වී ඇත", "si", "emergency", "119")]
    [InlineData("வீட்டில் தண்ணீர் இல்லை", "ta", "supplies", "உதவிக் கோரிக்கை")]
    [InlineData("where can we stay tonight", "en", "shelter", "Shelters page")]
    [InlineData("මගේ ඉල්ලීමේ තත්ත්වය", "si", "status", "සහාය ඉල්ලීම්")]
    [InlineData("hello", "ta", "unknown", "119")]
    public void Support_assistant_answers_in_the_chosen_language_and_prioritises_danger(string message, string language, string intent, string expected)
    {
        var reply = SupportAssistant.Answer(message, language);
        Assert.Equal(intent, reply.Intent);
        Assert.Contains(expected, reply.Reply);
        Assert.Equal(intent == "emergency", reply.Emergency);
    }

    [Fact]
    public async Task Support_assistant_requires_sign_in_and_validates_input()
    {
        using var s = new Scenario();
        await s.SetUpAsync();
        using (var anonymous = await s.SendAsync(HttpMethod.Post, "/api/assistant/messages", "anonymous", new { message = "help", language = "en" }))
            Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        using (var badLanguage = await s.SendAsync(HttpMethod.Post, "/api/assistant/messages", "citizen", new { message = "help", language = "fr" }))
            Assert.Equal(HttpStatusCode.BadRequest, badLanguage.StatusCode);
        var reply = await s.JsonAsync(HttpMethod.Post, "/api/assistant/messages", "citizen", new { message = "I want to donate", language = "en" });
        Assert.Equal("organizations", reply.GetProperty("page").GetString());
    }

    private sealed class StubHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public int Calls { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
        }
    }

    private sealed class Factory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    [Fact]
    public async Task Routing_uses_the_external_service_caches_results_and_degrades_to_straight_line()
    {
        var ok = new StubHandler(HttpStatusCode.OK, """{"code":"Ok","routes":[{"distance":12345.6,"duration":1500}]}""");
        var service = new OsrmRoutingService(new Factory(ok), new MemoryCache(new MemoryCacheOptions()), Options.Create(new RoutingOptions()),
            NullLogger<OsrmRoutingService>.Instance);
        var road = await service.RouteAsync(6.9271, 79.8612, 7.2906, 80.6337, CancellationToken.None);
        Assert.Equal((12.3, 25d, "OSRM"), (road.DistanceKm, road.DurationMinutes, road.Source));
        await service.RouteAsync(6.9271, 79.8612, 7.2906, 80.6337, CancellationToken.None);
        Assert.Equal(1, ok.Calls);

        var down = new OsrmRoutingService(new Factory(new StubHandler(HttpStatusCode.ServiceUnavailable, "")), new MemoryCache(new MemoryCacheOptions()),
            Options.Create(new RoutingOptions()), NullLogger<OsrmRoutingService>.Instance);
        var fallback = await down.RouteAsync(6.9271, 79.8612, 7.2906, 80.6337, CancellationToken.None);
        Assert.Equal("StraightLine", fallback.Source);
        Assert.Null(fallback.DurationMinutes);
        Assert.InRange(fallback.DistanceKm, 90, 100); // Colombo–Kandy is about 94 km in a straight line
    }

    [Fact]
    public async Task Routing_endpoint_rejects_points_outside_sri_lanka()
    {
        using var s = new Scenario();
        await s.SetUpAsync();
        using var outside = await s.SendAsync(HttpMethod.Get, "/api/routing/route?fromLat=51.5&fromLon=-0.1&toLat=7.29&toLon=80.63", "citizen");
        Assert.Equal(HttpStatusCode.BadRequest, outside.StatusCode);
    }
}
