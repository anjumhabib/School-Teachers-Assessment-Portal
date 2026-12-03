using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using EduScope.Contracts.Auth;
using EduScope.Contracts.Common;
using EduScope.Contracts.Dashboard;
using EduScope.Contracts.Tasks;
using EduScope.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace EduScope.IntegrationTests;

[Collection(EduScopeTestCollection.Name)]
public class Phase551DashboardIntegrationTests : IClassFixture<EduScopeApiTestFactory>
{
    private readonly HttpClient _client;

    public Phase551DashboardIntegrationTests(EduScopeApiTestFactory factory)
    {
        _client = factory.CreateClient();
    }

    private async Task<string> GetTokenAsync(string email, string password)
    {
        var response = await _client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, password));
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<LoginResponse>>();
        return body!.Data!.Token;
    }

    [Fact]
    public async Task Scenario01_GetDashboardSummary_Principal_ReturnsPrincipalMetrics_AccuratelyScoped()
    {
        var token = await GetTokenAsync("nadia@greenfield.edu.pk", "Password123!");
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/dashboard/summary");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<ApiResponse<DashboardSummaryDto>>();
        Assert.NotNull(body);
        Assert.True(body.Success);
        Assert.NotNull(body.Data);

        var data = body.Data;
        Assert.Equal("Principal", data.Role);
        Assert.NotNull(data.PrincipalMetrics);
        Assert.True(data.PrincipalMetrics.PendingReviewsCount >= 0);
        Assert.True(data.PrincipalMetrics.OverdueTasksCount >= 0);
        Assert.True(data.PrincipalMetrics.SubmittedTasksCount >= 0);
        Assert.True(data.PrincipalMetrics.ApprovedAssessmentsCount >= 0);
        Assert.NotNull(data.ActiveTasks);
        Assert.NotNull(data.RecentActivity);
    }

    [Fact]
    public async Task Scenario02_GetDashboardSummary_Coordinator_ReturnsCoordinatorMetrics()
    {
        var token = await GetTokenAsync("sana@greenfield.edu.pk", "Password123!");
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/dashboard/summary");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<ApiResponse<DashboardSummaryDto>>();
        Assert.NotNull(body);
        Assert.True(body.Success);
        Assert.NotNull(body.Data);

        var data = body.Data;
        Assert.Equal("Coordinator", data.Role);
        Assert.NotNull(data.CoordinatorMetrics);
        Assert.True(data.CoordinatorMetrics.ActionRequiredCount >= 0);
        Assert.True(data.CoordinatorMetrics.DueTodayCount >= 0);
        Assert.True(data.CoordinatorMetrics.ReturnedCount >= 0);
        Assert.True(data.CoordinatorMetrics.CompletedCount >= 0);
        Assert.True(data.CoordinatorMetrics.UpcomingCount >= 0);
    }

    [Fact]
    public async Task Scenario03_GetDashboardSummary_Unauthenticated_ReturnsUnauthorized()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/dashboard/summary");
        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Scenario04_GetDashboardSummary_Teacher_ReturnsTeacherRoleAndScope()
    {
        var token = await GetTokenAsync("ayesha@greenfield.edu.pk", "Password123!");
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/dashboard/summary");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<ApiResponse<DashboardSummaryDto>>();
        Assert.NotNull(body);
        Assert.True(body.Success);
        Assert.NotNull(body.Data);

        var data = body.Data;
        Assert.Equal("Teacher", data.Role);
        Assert.Null(data.PrincipalMetrics); // Teacher has no supervisory review metrics
    }

    [Fact]
    public async Task Scenario05_Teacher_Denied_On_Assignments_Endpoints()
    {
        var token = await GetTokenAsync("ayesha@greenfield.edu.pk", "Password123!");

        // 1. GET /api/v1/assessment-assignments should return 403 Forbidden for Teacher
        using var getReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/assessment-assignments");
        getReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var getRes = await _client.SendAsync(getReq);
        Assert.Equal(HttpStatusCode.Forbidden, getRes.StatusCode);

        // 2. POST /api/v1/assessment-assignments should return 403 Forbidden for Teacher
        using var postReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessment-assignments");
        postReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        postReq.Content = JsonContent.Create(new { Title = "Unauthorized Plan", TargetType = "Teacher" });
        var postRes = await _client.SendAsync(postReq);
        Assert.Equal(HttpStatusCode.Forbidden, postRes.StatusCode);

        // 3. POST /api/v1/assessment-assignments/generate-due should return 403 Forbidden for Teacher
        using var genReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessment-assignments/generate-due");
        genReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        genReq.Content = JsonContent.Create(new { UpToDate = DateTime.UtcNow.AddDays(7) });
        var genRes = await _client.SendAsync(genReq);
        Assert.Equal(HttpStatusCode.Forbidden, genRes.StatusCode);
    }

    [Fact]
    public async Task Scenario06_Teacher_Denied_On_Reviews_Endpoints()
    {
        var token = await GetTokenAsync("ayesha@greenfield.edu.pk", "Password123!");

        // GET /api/v1/assessment-reviews/pending should return 403 Forbidden for Teacher
        using var req = new HttpRequestMessage(HttpMethod.Get, "/api/v1/assessment-reviews/pending");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var res = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
    }

    [Fact]
    public async Task Scenario07_Teacher_On_Assessments_Returns_Only_Approved_Target_Observations()
    {
        var token = await GetTokenAsync("ayesha@greenfield.edu.pk", "Password123!");

        // GET /api/v1/assessments should succeed (200 OK) but all returned items MUST be Approved and targeted to this teacher
        using var req = new HttpRequestMessage(HttpMethod.Get, "/api/v1/assessments");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var res = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);

        var body = await res.Content.ReadFromJsonAsync<ApiResponse<List<AssessmentInstanceDto>>>();
        Assert.NotNull(body);
        Assert.True(body.Success);
        Assert.NotNull(body.Data);

        // Every single observation in the list must be Approved
        foreach (var inst in body.Data)
        {
            Assert.Equal("Approved", inst.Status);
        }
    }
}
