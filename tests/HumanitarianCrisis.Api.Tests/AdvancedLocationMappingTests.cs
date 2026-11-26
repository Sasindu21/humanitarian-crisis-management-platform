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

public sealed class AdvancedLocationMappingTests
{
    [Fact]
    public async Task Official_baseline_import_is_idempotent_and_division_records_require_admin_verification()
    {
        using var app = new RecoveryApplication();
        using var client = app.Client();
        await app.RegisterAsync(client);
        using var viewer = app.Client();
        await app.RegisterAsync(viewer, "viewer@example.invalid");
        viewer.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            await LoginTokenAsync(viewer, "viewer@example.invalid"));
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.Provinces.Add(new Province { Code = "LK-1", NameEnglish = "Preserve this existing value" });
            await db.SaveChangesAsync();
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            await LoginTokenAsync(client, RecoveryApplication.ExistingEmail));
        using var deniedImport = await client.PostAsJsonAsync("/api/locations/import-official-baseline", new { });
        Assert.Equal(HttpStatusCode.Forbidden, deniedImport.StatusCode);

        await AddRoleAsync(app, RecoveryApplication.ExistingEmail, "Admin");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            await LoginTokenAsync(client, RecoveryApplication.ExistingEmail));
        using var firstImport = await client.PostAsJsonAsync("/api/locations/import-official-baseline", new { });
        Assert.Equal(HttpStatusCode.OK, firstImport.StatusCode);
        using var firstImportJson = JsonDocument.Parse(await firstImport.Content.ReadAsStringAsync());
        Assert.Equal(9, firstImportJson.RootElement.GetProperty("officialProvinceCount").GetInt32());
        Assert.Equal(25, firstImportJson.RootElement.GetProperty("officialDistrictCount").GetInt32());
        Assert.Equal(9, firstImportJson.RootElement.GetProperty("totalProvinceCount").GetInt32());
        Assert.Equal(25, firstImportJson.RootElement.GetProperty("totalDistrictCount").GetInt32());

        using var secondImport = await client.PostAsJsonAsync("/api/locations/import-official-baseline", new { });
        Assert.Equal(HttpStatusCode.OK, secondImport.StatusCode);
        using var provinces = await client.GetAsync("/api/locations/provinces");
        var provinceRows = await provinces.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(9, provinceRows.GetArrayLength());
        Assert.Contains(provinceRows.EnumerateArray(),
            row => row.GetProperty("nameEnglish").GetString() == "Preserve this existing value");
        using var districts = await client.GetAsync("/api/locations/districts");
        Assert.Equal(25, (await districts.Content.ReadFromJsonAsync<JsonElement>()).GetArrayLength());

        var colomboId = await GetDistrictIdAsync(app, "LK-11");
        using var invalidSource = await client.PostAsJsonAsync("/api/locations/ds-divisions", new
        {
            districtId = colomboId,
            code = "COLOMBO-TEST",
            nameEnglish = "Synthetic administrative test",
            nameSinhala = "පරීක්ෂණය",
            nameTamil = "சோதனை",
            officialSourceUrl = "https://example.com/record"
        });
        Assert.Equal(HttpStatusCode.BadRequest, invalidSource.StatusCode);

        var payload = new
        {
            districtId = colomboId,
            code = "TEST-DS-001",
            nameEnglish = "Synthetic test DS division",
            nameSinhala = "පරීක්ෂණ DS",
            nameTamil = "சோதனை DS",
            officialSourceUrl = "https://www.statistics.gov.lk/"
        };
        using var createDS = await client.PostAsJsonAsync("/api/locations/ds-divisions", payload);
        Assert.Equal(HttpStatusCode.Created, createDS.StatusCode);
        using var createdDSJson = JsonDocument.Parse(await createDS.Content.ReadAsStringAsync());
        var dsId = createdDSJson.RootElement.GetProperty("id").GetInt32();
        Assert.False(createdDSJson.RootElement.GetProperty("isOfficiallyVerified").GetBoolean());
        using var hiddenDS = await viewer.GetAsync($"/api/locations/ds-divisions?districtId={colomboId}");
        Assert.Empty((await hiddenDS.Content.ReadFromJsonAsync<JsonElement>()).EnumerateArray());

        using var createGN = await client.PostAsJsonAsync("/api/locations/gn-divisions", new
        {
            dsDivisionId = dsId,
            code = "TEST-GN-001",
            nameEnglish = "Synthetic test GN division",
            nameSinhala = "පරීක්ෂණ GN",
            nameTamil = "சோதனை GN",
            officialSourceUrl = "https://www.statistics.gov.lk/"
        });
        Assert.Equal(HttpStatusCode.Created, createGN.StatusCode);
        using var createdGNJson = JsonDocument.Parse(await createGN.Content.ReadAsStringAsync());
        var gnId = createdGNJson.RootElement.GetProperty("id").GetInt32();
        using var hiddenGN = await viewer.GetAsync($"/api/locations/gn-divisions?dsDivisionId={dsId}");
        Assert.Empty((await hiddenGN.Content.ReadFromJsonAsync<JsonElement>()).EnumerateArray());
        using var prematureVerifyGN = await client.PutAsync($"/api/locations/gn-divisions/{gnId}/verify", null);
        Assert.Equal(HttpStatusCode.Conflict, prematureVerifyGN.StatusCode);
        using var verifyDS = await client.PutAsync($"/api/locations/ds-divisions/{dsId}/verify", null);
        Assert.Equal(HttpStatusCode.OK, verifyDS.StatusCode);
        using var visibleDS = await viewer.GetAsync($"/api/locations/ds-divisions?districtId={colomboId}");
        Assert.Single((await visibleDS.Content.ReadFromJsonAsync<JsonElement>()).EnumerateArray());
        using var verifyGN = await client.PutAsync($"/api/locations/gn-divisions/{gnId}/verify", null);
        Assert.Equal(HttpStatusCode.OK, verifyGN.StatusCode);
        using var visibleGN = await viewer.GetAsync($"/api/locations/gn-divisions?dsDivisionId={dsId}");
        Assert.Single((await visibleGN.Content.ReadFromJsonAsync<JsonElement>()).EnumerateArray());

        using var editGN = await client.PutAsJsonAsync($"/api/locations/gn-divisions/{gnId}", new
        {
            dsDivisionId = dsId,
            code = "TEST-GN-001",
            nameEnglish = "Edited synthetic test GN division",
            nameSinhala = "සංස්කරණය",
            nameTamil = "திருத்தம்",
            officialSourceUrl = "https://www.statistics.gov.lk/"
        });
        Assert.Equal(HttpStatusCode.OK, editGN.StatusCode);
        using var pendingGN = JsonDocument.Parse(await editGN.Content.ReadAsStringAsync());
        Assert.False(pendingGN.RootElement.GetProperty("isOfficiallyVerified").GetBoolean());
        using var hiddenEditedGN = await viewer.GetAsync($"/api/locations/gn-divisions?dsDivisionId={dsId}");
        Assert.Empty((await hiddenEditedGN.Content.ReadFromJsonAsync<JsonElement>()).EnumerateArray());

        // The official dataset has no Tamil GN names, so an edit must not force one to be invented.
        using var editWithoutTamil = await client.PutAsJsonAsync($"/api/locations/gn-divisions/{gnId}", new
        {
            dsDivisionId = dsId,
            code = "TEST-GN-001",
            nameEnglish = "Edited synthetic test GN division",
            nameSinhala = "සංස්කරණය",
            nameTamil = "  ",
            officialSourceUrl = "https://www.statistics.gov.lk/"
        });
        Assert.Equal(HttpStatusCode.OK, editWithoutTamil.StatusCode);
        using var withoutTamil = JsonDocument.Parse(await editWithoutTamil.Content.ReadAsStringAsync());
        Assert.Equal(JsonValueKind.Null, withoutTamil.RootElement.GetProperty("nameTamil").ValueKind);
        Assert.False(withoutTamil.RootElement.GetProperty("isOfficiallyVerified").GetBoolean());
    }

    [Fact]
    public async Task Map_returns_coarse_incidents_and_respects_public_resource_visibility()
    {
        using var app = new RecoveryApplication();
        using var client = app.Client();
        await app.RegisterAsync(client);
        var seeded = await SeedMapDataAsync(app);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            await LoginTokenAsync(client, RecoveryApplication.ExistingEmail));

        using var incidents = await client.GetAsync("/api/map/incidents");
        Assert.Equal(HttpStatusCode.OK, incidents.StatusCode);
        using var incidentsJson = JsonDocument.Parse(await incidents.Content.ReadAsStringAsync());
        var incident = Assert.Single(incidentsJson.RootElement.EnumerateArray());
        Assert.Equal(seeded.DistrictCode, incident.GetProperty("districtCode").GetString());
        Assert.Equal(2, incident.GetProperty("incidentCount").GetInt32());
        Assert.Equal("Critical", incident.GetProperty("severity").GetString());
        Assert.False(incident.TryGetProperty("description", out _));
        Assert.False(incident.TryGetProperty("location", out _));

        using var shelters = await client.GetAsync("/api/map/shelters");
        Assert.Equal(HttpStatusCode.OK, shelters.StatusCode);
        var shelter = Assert.Single((await shelters.Content.ReadFromJsonAsync<JsonElement>()).EnumerateArray());
        Assert.Equal(12, shelter.GetProperty("availableCapacity").GetInt32());
        Assert.False(shelter.TryGetProperty("address", out _));

        using var publicResources = await client.GetAsync("/api/map/resources");
        Assert.Equal(HttpStatusCode.OK, publicResources.StatusCode);
        var publicResource = Assert.Single((await publicResources.Content.ReadFromJsonAsync<JsonElement>()).EnumerateArray());
        Assert.Equal("Public collection point", publicResource.GetProperty("name").GetString());
        Assert.Equal(JsonValueKind.Null, publicResource.GetProperty("quantityAvailable").ValueKind);

        await AddRoleAsync(app, RecoveryApplication.ExistingEmail, "Coordinator");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            await LoginTokenAsync(client, RecoveryApplication.ExistingEmail));
        using var unpairedCoordinates = await client.PostAsJsonAsync("/api/resource-inventories", new
        {
            resourceTypeId = seeded.ResourceTypeId,
            quantityAvailable = 2,
            storageLocation = "Synthetic invalid test location",
            latitude = 7.1,
            longitude = (double?)null,
            isPublicLocation = false
        });
        Assert.Equal(HttpStatusCode.BadRequest, unpairedCoordinates.StatusCode);
        using var unpublishedWithoutCoordinates = await client.PostAsJsonAsync("/api/resource-inventories", new
        {
            resourceTypeId = seeded.ResourceTypeId,
            quantityAvailable = 2,
            storageLocation = "Synthetic invalid public location",
            latitude = (double?)null,
            longitude = (double?)null,
            isPublicLocation = true
        });
        Assert.Equal(HttpStatusCode.BadRequest, unpublishedWithoutCoordinates.StatusCode);
        using var staffResources = await client.GetAsync("/api/map/resources");
        using var staffJson = JsonDocument.Parse(await staffResources.Content.ReadAsStringAsync());
        Assert.Equal(2, staffJson.RootElement.GetArrayLength());
        Assert.Contains(staffJson.RootElement.EnumerateArray(),
            row => row.GetProperty("quantityAvailable").GetDecimal() == 40);
    }

    private static async Task<(int ProvinceId, int DistrictId, int DsId, int GnId, int ResourceTypeId, string DistrictCode)>
        SeedMapDataAsync(RecoveryApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await userManager.FindByEmailAsync(RecoveryApplication.ExistingEmail)
            ?? throw new InvalidOperationException("Synthetic test account was not created.");
        var province = new Province { Code = "LK-1", NameEnglish = "Western" };
        var district = new District { Code = "LK-11", NameEnglish = "Colombo", Province = province };
        var ds = new DSDivision
        {
            Code = "TEST-DS", NameEnglish = "Synthetic DS", NameSinhala = "පරීක්ෂණ",
            NameTamil = "சோதனை", District = district, IsOfficiallyVerified = true
        };
        var gn = new GNDivision
        {
            Code = "TEST-GN", NameEnglish = "Synthetic GN", NameSinhala = "පරීක්ෂණ",
            NameTamil = "சோதனை", DSDivision = ds, IsOfficiallyVerified = true
        };
        db.Provinces.Add(province);
        db.Districts.Add(district);
        db.DSDivisions.Add(ds);
        db.GNDivisions.Add(gn);
        var reports = new[]
        {
            new CrisisReport { Title = "Synthetic incident A", Description = "PRIVATE DESCRIPTION", Location = "PRIVATE LOCATION", CrisisType = "Flood", Severity = "High", Status = "Active" },
            new CrisisReport { Title = "Synthetic incident B", Description = "PRIVATE DESCRIPTION", Location = "PRIVATE LOCATION", CrisisType = "Landslide", Severity = "Critical", Status = "Active" },
            new CrisisReport { Title = "Pending synthetic incident", Description = "Pending", Location = "Pending", CrisisType = "Fire", Severity = "Critical", Status = "Pending" }
        };
        db.CrisisReports.AddRange(reports);
        await db.SaveChangesAsync();

        foreach (var report in reports)
        {
            db.EmergencyRequests.Add(new EmergencyRequest
            {
                RequesterUserId = user.Id,
                CrisisReportId = report.Id,
                RequestType = "Water",
                Description = "Synthetic test request",
                QuantityRequested = 1,
                UnitOfMeasure = "litres",
                GNDivisionId = gn.Id,
                Priority = "High",
                Status = "Pending",
                Version = new byte[8]
            });
        }

        var type = new ResourceType
        {
            Code = "WATER-TEST", NameEnglish = "Water", NameSinhala = "ජලය",
            NameTamil = "நீர்", UnitOfMeasure = "litres"
        };
        db.ResourceTypes.Add(type);
        db.Shelters.Add(new Shelter
        {
            Name = "Synthetic map shelter", District = "Colombo", Address = "PRIVATE SHELTER ADDRESS",
            Accessibility = "Wheelchair access", Capacity = 20, Occupied = 8, Latitude = 6.9271, Longitude = 79.8612
        });
        db.ResourceInventories.AddRange(
            new ResourceInventory
            {
                ResourceType = type, QuantityAvailable = 40, StorageLocation = "Private staff warehouse",
                Latitude = 6.93, Longitude = 79.86, IsPublicLocation = false, GNDivision = gn
            },
            new ResourceInventory
            {
                ResourceType = type, QuantityAvailable = 25, StorageLocation = "Public collection counter",
                Latitude = 6.94, Longitude = 79.87, IsPublicLocation = true, GNDivision = gn
            });
        await db.SaveChangesAsync();
        return (province.Id, district.Id, ds.Id, gn.Id, type.Id, district.Code);
    }

    private static async Task<int> GetDistrictIdAsync(RecoveryApplication app, string code)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.Districts.Where(row => row.Code == code).Select(row => row.Id).SingleAsync();
    }

    private static async Task AddRoleAsync(RecoveryApplication app, string email, string role)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await users.FindByEmailAsync(email)
            ?? throw new InvalidOperationException("Synthetic test account was not created.");
        var result = await users.AddToRoleAsync(user, role);
        Assert.True(result.Succeeded);
    }

    private static async Task<string> LoginTokenAsync(HttpClient client, string email)
    {
        using var response = await client.PostAsJsonAsync("/api/auth/login", new
        {
            email,
            password = RecoveryApplication.OriginalPassword
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        return json.GetProperty("accessToken").GetString()
            ?? throw new InvalidOperationException("Synthetic login did not return an access token.");
    }
}
