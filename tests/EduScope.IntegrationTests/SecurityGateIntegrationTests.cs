using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using EduScope.Contracts.Auth;
using EduScope.Contracts.Common;
using EduScope.Contracts.Tasks;
using EduScope.Contracts.Tenancy;
using EduScope.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace EduScope.IntegrationTests;

[Collection(EduScopeTestCollection.Name)]
public class SecurityGateIntegrationTests : IClassFixture<EduScopeApiTestFactory>
{
    private readonly HttpClient _apiClient;

    public SecurityGateIntegrationTests(EduScopeApiTestFactory factory)
    {
        _apiClient = factory.CreateClient();
    }

    private async Task<string> GetTokenAsync(string email, string password = "Password123!")
    {
        var response = await _apiClient.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, password));
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<LoginResponse>>();
        return body!.Data!.Token;
    }

    [Fact]
    public async Task SecurityGate_AnonymousRequest_ToTasks_Returns401Unauthorized()
    {
        // Unauthenticated request to /api/v1/tasks MUST return 401
        var response = await _apiClient.GetAsync("/api/v1/tasks");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task SecurityGate_AnonymousRequest_ToTaskById_Returns401Unauthorized()
    {
        // Unauthenticated request to /api/v1/tasks/{id} MUST return 401
        var response = await _apiClient.GetAsync("/api/v1/tasks/T-1001");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task SecurityGate_CrossTenantIsolation_GreenfieldCannotAccessBeaconTasks()
    {
        // 1. Authenticate Greenfield Coordinator
        var greenfieldToken = await GetTokenAsync("sana@greenfield.edu.pk");

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/tasks");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", greenfieldToken);
        var response = await _apiClient.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<List<TaskDto>>>();
        Assert.NotNull(body?.Data);

        // Ensure no Beacon task (Tariq Jamil / T-2001) is visible to Greenfield user and all tasks belong to Greenfield
        Assert.DoesNotContain(body.Data, t => t.TargetName == "Tariq Jamil" || t.Code == "T-2001");
        Assert.All(body.Data, t => Assert.Equal("Greenfield Public School", t.SchoolName));

        // 2. Requesting a Beacon task code or non-tenant ID directly returns 404 (non-disclosing)
        using var singleRequest = new HttpRequestMessage(HttpMethod.Get, "/api/v1/tasks/T-2001");
        singleRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", greenfieldToken);
        var singleResponse = await _apiClient.SendAsync(singleRequest);

        Assert.Equal(HttpStatusCode.NotFound, singleResponse.StatusCode);
    }

    [Fact]
    public async Task SecurityGate_BranchSpoofingPrevention_HeaderSpoofingRejected()
    {
        // Greenfield coordinator supplies a foreign branch GUID in X-Branch-Context
        var greenfieldToken = await GetTokenAsync("sana@greenfield.edu.pk");
        var foreignBranchGuid = Guid.NewGuid().ToString();

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/tasks");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", greenfieldToken);
        request.Headers.Add("X-Branch-Context", foreignBranchGuid);

        var response = await _apiClient.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<List<TaskDto>>>();
        Assert.NotNull(body?.Data);

        // Foreign branch must be rejected/ignored; no Beacon data leaked
        Assert.DoesNotContain(body.Data, t => t.TargetName == "Tariq Jamil" || t.Code == "T-2001");
        Assert.All(body.Data, t => Assert.Equal("Greenfield Public School", t.SchoolName));
    }

    [Fact]
    public async Task SecurityGate_OwnerRole_CanAccessAuthorizedOrganizationSchools()
    {
        // Authenticate Greenfield Owner
        var ownerToken = await GetTokenAsync("owner@greenfield.edu.pk");

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/schools");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ownerToken);

        var response = await _apiClient.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<ApiResponse<List<SchoolDto>>>();
        Assert.NotNull(body?.Data);
        Assert.NotEmpty(body.Data);
        Assert.All(body.Data, s => Assert.Equal("Greenfield Public School", s.Name));
    }
}
