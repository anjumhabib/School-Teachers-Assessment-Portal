using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using EduScope.Contracts.Auth;
using EduScope.Contracts.Common;
using EduScope.Contracts.Tasks;
using EduScope.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace EduScope.IntegrationTests;

[Collection(EduScopeTestCollection.Name)]
public class TasksApiIntegrationTests : IClassFixture<EduScopeApiTestFactory>
{
    private readonly HttpClient _client;

    public TasksApiIntegrationTests(EduScopeApiTestFactory factory)
    {
        _client = factory.CreateClient();
    }

    private async Task<string> GetTokenAsync(string email = "nadia@greenfield.edu.pk", string password = "Password123!")
    {
        var response = await _client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, password));
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<LoginResponse>>();
        return body!.Data!.Token;
    }

    [Fact]
    public async Task GetTasks_ReturnsOk_WithSeededTasksList()
    {
        var token = await GetTokenAsync();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/tasks");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<ApiResponse<List<TaskDto>>>();
        Assert.NotNull(body);
        Assert.True(body.Success);
        Assert.NotNull(body.Data);
        Assert.NotEmpty(body.Data);

        var firstTask = body.Data[0];
        Assert.Equal("T-1001", firstTask.Code);
        Assert.Equal("Classroom Observation", firstTask.Title);
        Assert.Equal("Ayesha Malik", firstTask.TargetName);
        Assert.Equal("Grade 7-A", firstTask.GradeName);
        Assert.Equal("English", firstTask.SubjectName);
        Assert.NotEmpty(firstTask.Criteria);
    }

    [Fact]
    public async Task GetTaskById_WithFriendlyCode_ReturnsTaskDetails()
    {
        var token = await GetTokenAsync();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/tasks/T-1001");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<ApiResponse<TaskDto>>();
        Assert.NotNull(body?.Data);
        Assert.Equal("T-1001", body.Data.Code);
        Assert.Equal("Classroom Observation", body.Data.Title);
        Assert.Equal("Sana Fatima", body.Data.AssigneeName);
        Assert.Equal("Greenfield Public School", body.Data.SchoolName);
        Assert.Equal("Main Campus", body.Data.BranchName);
        Assert.True(body.Data.Criteria.Count > 0);
    }

    [Fact]
    public async Task GetTaskById_WithNonExistentId_ReturnsNotFound()
    {
        var token = await GetTokenAsync();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/tasks/NONEXISTENT-9999");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
