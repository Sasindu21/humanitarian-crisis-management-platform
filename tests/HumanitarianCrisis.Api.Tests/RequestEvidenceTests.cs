using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace HumanitarianCrisis.Api.Tests;

public sealed class RequestEvidenceTests
{
    [Fact]
    public async Task Evidence_round_trip_is_private_and_recorded_in_timeline()
    {
        using var app = new RecoveryApplication();
        using var client = app.Client();
        await app.RegisterAsync(client);
        var requestId = await RequestTimelineTests.SeedAsync(app);
        await RequestTimelineTests.SignInAsync(client, RecoveryApplication.ExistingEmail);
        var bytes = Encoding.ASCII.GetBytes("%PDF-1.4\nSynthetic coursework evidence\n%%EOF");
        using var upload = await Upload(client, requestId, "report.pdf", bytes);
        Assert.Equal(HttpStatusCode.Created, upload.StatusCode);
        var file = await upload.Content.ReadFromJsonAsync<JsonElement>();
        var id = file.GetProperty("id").GetInt32();
        using var download = await client.GetAsync($"/api/emergency-requests/{requestId}/evidence/{id}");
        Assert.Equal(bytes, await download.Content.ReadAsByteArrayAsync());
        Assert.Equal("attachment", download.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal("application/octet-stream", download.Content.Headers.ContentType?.MediaType);
        Assert.True(download.Headers.CacheControl?.NoStore);
        var list = await client.GetStringAsync($"/api/emergency-requests/{requestId}/evidence");
        Assert.DoesNotContain("uploadedBy", list);
        Assert.DoesNotContain("sha256", list);
        Assert.DoesNotContain("\"data\"", list);
        Assert.Contains("EvidenceUploaded", await client.GetStringAsync($"/api/emergency-requests/{requestId}/timeline"));

        await app.RegisterAsync(client, "another-evidence-user@example.invalid");
        await RequestTimelineTests.SignInAsync(client, "another-evidence-user@example.invalid");
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/emergency-requests/{requestId}/evidence")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/emergency-requests/{requestId}/evidence/{id}")).StatusCode);
        using var forbidden = await Upload(client, requestId, "report.pdf", bytes);
        Assert.Equal(HttpStatusCode.NotFound, forbidden.StatusCode);
    }

    [Fact]
    public async Task Invalid_content_empty_large_duplicate_and_excess_files_are_rejected()
    {
        using var app = new RecoveryApplication();
        using var client = app.Client();
        await app.RegisterAsync(client);
        var requestId = await RequestTimelineTests.SeedAsync(app);
        await RequestTimelineTests.SignInAsync(client, RecoveryApplication.ExistingEmail);
        using var invalid = await Upload(client, requestId, "fake.png", Encoding.UTF8.GetBytes("<html>not an image</html>"));
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using var empty = await Upload(client, requestId, "empty.pdf", []);
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        using var large = await Upload(client, requestId, "large.pdf", new byte[5 * 1024 * 1024 + 1]);
        Assert.Equal(HttpStatusCode.BadRequest, large.StatusCode);
        var bytes = Encoding.ASCII.GetBytes("%PDF-1.4\nFirst file");
        using var accepted = await Upload(client, requestId, "first.pdf", bytes);
        Assert.Equal(HttpStatusCode.Created, accepted.StatusCode);
        using var duplicate = await Upload(client, requestId, "renamed.pdf", bytes);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        for (var index = 1; index < 5; index++)
        {
            using var response = await Upload(client, requestId, $"file-{index}.pdf", Encoding.ASCII.GetBytes($"%PDF-1.4\nFile {index}"));
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        }
        using var excess = await Upload(client, requestId, "sixth.pdf", Encoding.ASCII.GetBytes("%PDF-1.4\nExtra"));
        Assert.Equal(HttpStatusCode.Conflict, excess.StatusCode);
        using var scope = app.Services.CreateScope();
        Assert.Equal(5, await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().RequestEvidence.CountAsync());
    }

    [Fact]
    public async Task Staff_can_read_evidence_but_closed_requests_reject_new_uploads()
    {
        using var app = new RecoveryApplication();
        using var client = app.Client();
        await app.RegisterAsync(client);
        var requestId = await RequestTimelineTests.SeedAsync(app);
        await app.RegisterAsync(client, "case-evidence-staff@example.invalid");
        using (var scope = app.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var staff = await users.FindByEmailAsync("case-evidence-staff@example.invalid");
            Assert.True((await users.AddToRoleAsync(staff!, "Coordinator")).Succeeded);
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var request = await db.EmergencyRequests.SingleAsync(row => row.Id == requestId);
            request.Status = "Fulfilled";
            await db.SaveChangesAsync();
        }
        await RequestTimelineTests.SignInAsync(client, "case-evidence-staff@example.invalid");
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/emergency-requests/{requestId}/evidence")).StatusCode);
        using var response = await Upload(client, requestId, "closed.pdf", Encoding.ASCII.GetBytes("%PDF-1.4\nClosed"));
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    private static async Task<HttpResponseMessage> Upload(HttpClient client, int requestId, string name, byte[] bytes)
    {
        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(bytes), "file", name);
        form.Add(new StringContent("Synthetic evidence"), "caption");
        return await client.PostAsync($"/api/emergency-requests/{requestId}/evidence", form);
    }
}
