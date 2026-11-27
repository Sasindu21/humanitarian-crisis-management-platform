using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Models;
using HumanitarianCrisis.Api.Operations;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace HumanitarianCrisis.Api.Tests;

public sealed class AdministrativeReferenceImportTests
{
    [Fact]
    public void Bundled_reference_file_matches_the_documented_source_counts()
    {
        var rows = AdministrativeReferenceImporter.Read(AdministrativeReferenceImporter.DefaultPath).ToList();
        Assert.Equal(339, rows.Count(row => row.Level == "DS"));
        Assert.Equal(13978, rows.Count(row => row.Level == "GN"));
        Assert.Equal(530, rows.Count(row => row.Flag == "SinhalaNameConflict"));
        Assert.All(rows.Where(row => row.Level == "DS"), row =>
        {
            Assert.False(string.IsNullOrWhiteSpace(row.NameSinhala));
            Assert.False(string.IsNullOrWhiteSpace(row.NameTamil));
        });
        Assert.All(rows.Where(row => row.Level == "GN"), row => Assert.Null(row.NameTamil));
        Assert.Equal(rows.Count, rows.Select(row => row.PCode).Distinct().Count());
    }

    [Fact]
    public async Task Admin_imports_ds_and_gn_divisions_idempotently_with_conflicts_left_unverified()
    {
        using var app = new RecoveryApplication();
        using var client = app.Client();
        var admin = await LoginAdminAsync(app, client);

        using (var beforeDistricts = await PostAsync(client, "/api/locations/import-ds-gn-reference", admin))
            Assert.Equal(HttpStatusCode.Conflict, beforeDistricts.StatusCode);
        using (var baseline = await PostAsync(client, "/api/locations/import-official-baseline", admin))
            Assert.Equal(HttpStatusCode.OK, baseline.StatusCode);

        using (var first = await PostAsync(client, "/api/locations/import-ds-gn-reference", admin))
        {
            Assert.Equal(HttpStatusCode.OK, first.StatusCode);
            using var body = JsonDocument.Parse(await first.Content.ReadAsStringAsync());
            Assert.Equal(339, body.RootElement.GetProperty("dsInserted").GetInt32());
            Assert.Equal(13978, body.RootElement.GetProperty("gnInserted").GetInt32());
            Assert.Equal(530, body.RootElement.GetProperty("gnUnverified").GetInt32());
            Assert.Equal(11917, body.RootElement.GetProperty("gnTamilFilled").GetInt32());
        }
        using (var second = await PostAsync(client, "/api/locations/import-ds-gn-reference", admin))
        {
            using var body = JsonDocument.Parse(await second.Content.ReadAsStringAsync());
            Assert.Equal(0, body.RootElement.GetProperty("dsInserted").GetInt32());
            Assert.Equal(0, body.RootElement.GetProperty("gnInserted").GetInt32());
            Assert.Equal(0, body.RootElement.GetProperty("gnTamilFilled").GetInt32());
        }

        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Equal(339, await db.DSDivisions.CountAsync());
        Assert.Equal(13978, await db.GNDivisions.CountAsync());
        // Northern Province codes differ between systems; matching by name keeps Mannar's DS divisions under Mannar.
        var mannarDs = await db.DSDivisions.Include(row => row.District).FirstAsync(row => row.Code.StartsWith("LK42"));
        Assert.Equal("Mannar", mannarDs.District.NameEnglish);
        // COD-AB has no Tamil GN names; only MOHA-matched names are filled, the rest fall back to English.
        Assert.Equal(11917, await db.GNDivisions.CountAsync(row => row.NameTamil != null));
        var wellawattaNorth = await db.GNDivisions.SingleAsync(row => row.Code == "LK1127085");
        Assert.Equal("Wellawatta North", wellawattaNorth.NameEnglish);
        Assert.Equal("வெல்லவத்தை வடக்கு", wellawattaNorth.NameTamil);
        Assert.Equal("වැල්ලවත්ත උතුර", wellawattaNorth.NameSinhala);
        Assert.Equal(530, await db.GNDivisions.CountAsync(row => !row.IsOfficiallyVerified));
        Assert.Equal(AdministrativeReferenceImporter.SourceUrl, (await db.GNDivisions.FirstAsync()).OfficialSourceUrl);
    }

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string path, string token)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await client.SendAsync(request);
    }

    private static async Task<string> LoginAdminAsync(RecoveryApplication app, HttpClient client)
    {
        const string email = "reference-admin@example.invalid", password = "Reference9!Admin";
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = new ApplicationUser { UserName = email, Email = email, FullName = "Synthetic admin" };
            Assert.True((await users.CreateAsync(user, password)).Succeeded);
            Assert.True((await users.AddToRoleAsync(user, AppRoles.Admin)).Succeeded);
        }
        using var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password });
        using var body = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        return body.RootElement.GetProperty("accessToken").GetString()!;
    }
}
