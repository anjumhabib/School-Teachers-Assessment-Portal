using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using EduScope.Contracts.Auth;
using EduScope.Contracts.Common;
using EduScope.Contracts.Packages;
using EduScope.Contracts.Subscriptions;
using EduScope.Contracts.Tenancy;
using EduScope.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace EduScope.IntegrationTests;

[Collection(EduScopeTestCollection.Name)]
public class Phase2SaaSTests : IClassFixture<EduScopeApiTestFactory>
{
    private readonly HttpClient _client;

    public Phase2SaaSTests(EduScopeApiTestFactory factory)
    {
        _client = factory.CreateClient();
    }

    private async Task<string> GetAdminTokenAsync()
    {
        var response = await _client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("admin@eduscope.app", "Admin@123!"));
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<LoginResponse>>();
        return body!.Data!.Token;
    }

    [Fact]
    public async Task Phase2_PackageVersionImmutability_CreatingNewVersionPreservesPrevious()
    {
        var adminToken = await GetAdminTokenAsync();

        // 1. Create a new test package
        var pkgCode = "PK_" + Guid.NewGuid().ToString("N")[..8].ToUpper();
        var createPkgReq = new CreatePackageRequest(
            Name: "Immutability Test Package",
            Code: pkgCode,
            Description: "Testing version immutability",
            DisplayOrder: 99,
            MonthlyPrice: 50,
            AnnualPrice: 500,
            TrialDays: 7,
            GraceDays: 3,
            Limits: new Dictionary<string, int> { ["MaxSchools"] = 1, ["MaxBranches"] = 2 },
            Features: new Dictionary<string, bool> { ["TeacherForms"] = true }
        );

        using var createMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/packages");
        createMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        createMsg.Content = JsonContent.Create(createPkgReq);

        var createResp = await _client.SendAsync(createMsg);
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);

        var pkgBody = await createResp.Content.ReadFromJsonAsync<ApiResponse<PackageDto>>();
        Assert.NotNull(pkgBody?.Data);
        var pkgId = pkgBody.Data.Id;

        // 2. Add version 2
        var ver2Req = new CreatePackageVersionRequest(
            MonthlyPrice: 75,
            AnnualPrice: 750,
            TrialDays: 0,
            GraceDays: 5,
            Limits: new Dictionary<string, int> { ["MaxSchools"] = 2, ["MaxBranches"] = 5 },
            Features: new Dictionary<string, bool> { ["TeacherForms"] = true, ["Analytics"] = true },
            PublishImmediately: true
        );

        using var ver2Msg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/packages/{pkgId}/versions");
        ver2Msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        ver2Msg.Content = JsonContent.Create(ver2Req);

        var ver2Resp = await _client.SendAsync(ver2Msg);
        Assert.Equal(HttpStatusCode.OK, ver2Resp.StatusCode);

        // 3. Verify package has both versions with distinct limits and version numbers
        using var getMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/packages/{pkgId}");
        getMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

        var getResp = await _client.SendAsync(getMsg);
        Assert.Equal(HttpStatusCode.OK, getResp.StatusCode);

        var detailedPkg = await getResp.Content.ReadFromJsonAsync<ApiResponse<PackageDto>>();
        Assert.NotNull(detailedPkg?.Data);
        Assert.Equal(2, detailedPkg.Data.Versions.Count);

        var v1 = detailedPkg.Data.Versions.FirstOrDefault(v => v.VersionNumber == 1);
        var v2 = detailedPkg.Data.Versions.FirstOrDefault(v => v.VersionNumber == 2);

        Assert.NotNull(v1);
        Assert.NotNull(v2);
        Assert.Equal(50, v1.MonthlyPrice);
        Assert.Equal(75, v2.MonthlyPrice);
    }

    [Fact]
    public async Task Phase2_QuotaEnforcement_ExceedingMaxSchools_ReturnsForbidden()
    {
        var adminToken = await GetAdminTokenAsync();

        // 1. Create a test organization on Free Trial package (MaxSchools = 1)
        var orgCode = $"quota_{Guid.NewGuid():N}".Substring(0, 10);
        var createOrgReq = new CreateOrganizationRequest(
            Name: "Quota Test Organization",
            Code: orgCode,
            PrimaryContactEmail: $"{orgCode}@test.edu.pk",
            PrimaryContactPhone: "0300-1234567",
            TimeZoneId: "Pakistan Standard Time",
            InitialPackageVersionId: null // default trial package (MaxSchools = 1)
        );

        using var createOrgMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/organizations");
        createOrgMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        createOrgMsg.Content = JsonContent.Create(createOrgReq);

        var orgResp = await _client.SendAsync(createOrgMsg);
        Assert.Equal(HttpStatusCode.Created, orgResp.StatusCode);
        var orgBody = await orgResp.Content.ReadFromJsonAsync<ApiResponse<OrganizationDto>>();
        var tenantId = orgBody!.Data!.Id;

        // 2. Create School 1 (Allowed: 1 / 1)
        var sch1Req = new CreateSchoolRequest(tenantId, "School Alpha", $"{orgCode}-A", null);
        using var sch1Msg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/schools");
        sch1Msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        sch1Msg.Content = JsonContent.Create(sch1Req);

        var sch1Resp = await _client.SendAsync(sch1Msg);
        Assert.Equal(HttpStatusCode.Created, sch1Resp.StatusCode);

        // 3. Attempt School 2 (Blocked: 2 > 1) -> 403 Forbidden
        var sch2Req = new CreateSchoolRequest(tenantId, "School Beta", $"{orgCode}-B", null);
        using var sch2Msg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/schools");
        sch2Msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        sch2Msg.Content = JsonContent.Create(sch2Req);

        var sch2Resp = await _client.SendAsync(sch2Msg);
        Assert.Equal(HttpStatusCode.Forbidden, sch2Resp.StatusCode);
    }

    [Fact]
    public async Task Phase2_SafeArchival_DeletingSchool_SoftDeletesWithoutDestructiveLoss()
    {
        var adminToken = await GetAdminTokenAsync();

        // 1. Create test organization
        var orgCode = $"arch_{Guid.NewGuid():N}".Substring(0, 10);
        var createOrgReq = new CreateOrganizationRequest(
            Name: "Archival Test Org",
            Code: orgCode,
            PrimaryContactEmail: $"{orgCode}@test.edu.pk",
            PrimaryContactPhone: null,
            TimeZoneId: null,
            InitialPackageVersionId: null
        );

        using var createOrgMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/organizations");
        createOrgMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        createOrgMsg.Content = JsonContent.Create(createOrgReq);
        var orgResp = await _client.SendAsync(createOrgMsg);
        var tenantId = (await orgResp.Content.ReadFromJsonAsync<ApiResponse<OrganizationDto>>())!.Data!.Id;

        // 2. Create school
        var schReq = new CreateSchoolRequest(tenantId, "Archive Target School", $"{orgCode}-S", null);
        using var schMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/schools");
        schMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        schMsg.Content = JsonContent.Create(schReq);
        var schResp = await _client.SendAsync(schMsg);
        var schId = (await schResp.Content.ReadFromJsonAsync<ApiResponse<SchoolDto>>())!.Data!.Id;

        // 3. Delete School (Soft delete / Safe archival)
        using var delMsg = new HttpRequestMessage(HttpMethod.Delete, $"api/v1/schools/{schId}");
        delMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        var delResp = await _client.SendAsync(delMsg);

        Assert.Equal(HttpStatusCode.OK, delResp.StatusCode);

        // 4. Getting by ID now returns 404 (non-disclosing / soft deleted)
        using var getMsg = new HttpRequestMessage(HttpMethod.Get, $"api/v1/schools/{schId}");
        getMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        var getResp = await _client.SendAsync(getMsg);

        Assert.Equal(HttpStatusCode.NotFound, getResp.StatusCode);
    }
}
