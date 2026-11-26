using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace HumanitarianCrisis.Api.Tests;

public sealed class OfficialAdministrativeNamesTests
{
    private static JsonElement Reference()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "backend", "Data", "Reference", "lka-province-district-names-dcs-2023.json")))
            directory = directory.Parent;
        Assert.NotNull(directory);
        var path = Path.Combine(directory!.FullName, "backend", "Data", "Reference", "lka-province-district-names-dcs-2023.json");
        return JsonDocument.Parse(File.ReadAllText(path)).RootElement.Clone();
    }

    [Fact]
    public void Code_names_match_the_cited_reference_file_for_all_9_provinces_and_25_districts()
    {
        var reference = Reference();
        Assert.Equal(OfficialAdministrativeNames.SourceUrl, reference.GetProperty("source").GetProperty("url").GetString());
        var rows = reference.GetProperty("provinces").EnumerateArray().Concat(reference.GetProperty("districts").EnumerateArray()).ToList();
        Assert.Equal(9, reference.GetProperty("provinces").GetArrayLength());
        Assert.Equal(25, reference.GetProperty("districts").GetArrayLength());
        Assert.Equal(34, OfficialAdministrativeNames.ByCode.Count);
        foreach (var row in rows)
        {
            var code = row.GetProperty("code").GetString()!;
            var (sinhala, tamil) = OfficialAdministrativeNames.ByCode[code];
            Assert.Equal(row.GetProperty("nameSinhala").GetString(), sinhala);
            Assert.Equal(row.GetProperty("nameTamil").GetString(), tamil);
            Assert.Matches("^[඀-෿‍ ]+$", sinhala);
            Assert.Matches("^[஀-௿ ]+$", tamil);
        }
    }

    [Fact]
    public async Task Import_fills_missing_Sinhala_and_Tamil_names_without_overwriting_recorded_values()
    {
        using var app = new RecoveryApplication();
        using var client = app.Client();
        await app.RegisterAsync(client);
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.Provinces.Add(new Province { Code = "LK-1", NameEnglish = "Western", NameSinhala = "Recorded value" });
            await db.SaveChangesAsync();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = await users.FindByEmailAsync(RecoveryApplication.ExistingEmail);
            Assert.True((await users.AddToRoleAsync(user!, "Admin")).Succeeded);
        }
        using var login = await client.PostAsJsonAsync("/api/auth/login",
            new { email = RecoveryApplication.ExistingEmail, password = RecoveryApplication.OriginalPassword });
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString());

        for (var run = 0; run < 2; run++)
        {
            using var import = await client.PostAsJsonAsync("/api/locations/import-official-baseline", new { });
            Assert.Equal(HttpStatusCode.OK, import.StatusCode);
        }

        var provinces = await client.GetFromJsonAsync<JsonElement>("/api/locations/provinces");
        var western = provinces.EnumerateArray().Single(row => row.GetProperty("code").GetString() == "LK-1");
        Assert.Equal("Recorded value", western.GetProperty("nameSinhala").GetString());
        Assert.Equal("மேல்", western.GetProperty("nameTamil").GetString());
        Assert.All(provinces.EnumerateArray().Where(row => row.GetProperty("code").GetString() != "LK-1"),
            row => Assert.Equal(OfficialAdministrativeNames.ByCode[row.GetProperty("code").GetString()!].Sinhala, row.GetProperty("nameSinhala").GetString()));

        var districts = await client.GetFromJsonAsync<JsonElement>("/api/locations/districts");
        Assert.Equal(25, districts.GetArrayLength());
        var colombo = districts.EnumerateArray().Single(row => row.GetProperty("code").GetString() == "LK-11");
        Assert.Equal("Colombo", colombo.GetProperty("nameEnglish").GetString());
        Assert.Equal("කොළඹ", colombo.GetProperty("nameSinhala").GetString());
        Assert.Equal("கொழும்பு", colombo.GetProperty("nameTamil").GetString());
        Assert.All(districts.EnumerateArray(), row =>
        {
            Assert.False(string.IsNullOrWhiteSpace(row.GetProperty("nameSinhala").GetString()));
            Assert.False(string.IsNullOrWhiteSpace(row.GetProperty("nameTamil").GetString()));
        });
    }
}
