using EduScope.Contracts.Auth;
using EduScope.Contracts.Common;
using EduScope.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace EduScope.IntegrationTests;

[Collection(EduScopeTestCollection.Name)]
public class AuthApiIntegrationTests : IClassFixture<EduScopeApiTestFactory>
{
    private readonly HttpClient _client;

    public AuthApiIntegrationTests(EduScopeApiTestFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task HealthEndpoint_ReturnsHealthyStatus()
    {
        var response = await _client.GetAsync("/api/v1/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var content = await response.Content.ReadFromJsonAsync<ApiResponse<object>>();
        Assert.NotNull(content);
        Assert.True(content.Success);
        Assert.Equal("EduScope API is online and operational.", content.Message);
    }

    [Fact]
    public async Task Login_WithPlatformAdminCredentials_ReturnsValidJwtAndProfile()
    {
        var request = new LoginRequest("admin@eduscope.app", "Admin@123!");

        var response = await _client.PostAsJsonAsync("/api/v1/auth/login", request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<ApiResponse<LoginResponse>>();
        Assert.NotNull(body);
        Assert.True(body.Success);
        Assert.NotNull(body.Data);
        Assert.NotEmpty(body.Data.Token);
        Assert.True(body.Data.User.IsPlatformAdmin);
        Assert.Equal("PlatformAdmin", body.Data.User.Role);
    }

    [Fact]
    public async Task Login_WithInvalidPassword_ReturnsUnauthorized()
    {
        var request = new LoginRequest("admin@eduscope.app", "WrongPassword!");

        var response = await _client.PostAsJsonAsync("/api/v1/auth/login", request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_WithSchoolPrincipal_AndAccessProtectedMeEndpoint_ReturnsUserProfile()
    {
        // 1. Authenticate with seeded development Principal credentials
        var loginRequest = new LoginRequest("nadia@greenfield.edu.pk", "Password123!");
        var loginResponse = await _client.PostAsJsonAsync("/api/v1/auth/login", loginRequest);

        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);

        var loginBody = await loginResponse.Content.ReadFromJsonAsync<ApiResponse<LoginResponse>>();
        Assert.NotNull(loginBody?.Data);
        Assert.NotEmpty(loginBody.Data.Token);
        Assert.Equal("Principal", loginBody.Data.User.Role);
        Assert.Equal("Greenfield Public School", loginBody.Data.User.TenantName);

        // 2. Call protected endpoint with Bearer token
        using var authRequest = new HttpRequestMessage(HttpMethod.Get, "/api/v1/auth/me");
        authRequest.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", loginBody.Data.Token);

        var meResponse = await _client.SendAsync(authRequest);
        Assert.Equal(HttpStatusCode.OK, meResponse.StatusCode);

        var meBody = await meResponse.Content.ReadFromJsonAsync<ApiResponse<UserProfileDto>>();
        Assert.NotNull(meBody?.Data);
        Assert.Equal("nadia@greenfield.edu.pk", meBody.Data.Email);
        Assert.Equal("Nadia Siddiqui", meBody.Data.FullName);
        Assert.Equal("Principal", meBody.Data.Role);
    }
}
