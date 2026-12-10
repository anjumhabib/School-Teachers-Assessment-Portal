using System.Net;
using System.Reflection;
using System.Security.Claims;
using System.Text.Encodings.Web;
using EduScope.Contracts.Academic;
using EduScope.Contracts.Staff;
using EduScope.Contracts.Tenancy;
using EduScope.IntegrationTests.Infrastructure;
using EduScope.Web.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Xunit;

namespace EduScope.IntegrationTests;

[Collection(EduScopeTestCollection.Name)]
public class StaffDebt01WebIntegrationTests : IClassFixture<EduScopeWebTestFactory>
{
    private readonly EduScopeWebTestFactory _factory;

    public StaffDebt01WebIntegrationTests(EduScopeWebTestFactory factory)
    {
        _factory = factory;
    }

    private HttpClient CreateAuthenticatedClient(string role, string email)
    {
        return _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureTestServices(services =>
            {
                services.AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme = "TestScheme";
                    options.DefaultChallengeScheme = "TestScheme";
                    options.DefaultScheme = "TestScheme";
                })
                .AddScheme<AuthenticationSchemeOptions, StaffTestAuthHandler>("TestScheme", _ => { });

                services.AddSingleton(new StaffTestUserContext(role, email));
                services.RemoveAll<IEduScopeApiClient>();
                services.AddSingleton(CreateStubApiClient());
            });
        }).CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
    }

    [Fact]
    public async Task StaffDirectory_And_ResetPasswordPage_EnforceAuthorization_And_RenderActions()
    {
        var principalClient = CreateAuthenticatedClient("Principal", "nadia@greenfield.edu.pk");
        var resp = await principalClient.GetAsync("/staff");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var html = await resp.Content.ReadAsStringAsync();
        Assert.Contains("Edit Staff", html);
        Assert.Contains("Manage Access", html);
        Assert.Contains("Reset Password", html);
        Assert.Contains("Deactivate", html);
        Assert.DoesNotContain("AspNetUserRoles", html);
        Assert.DoesNotContain("SecurityStamp", html);

        var coordinatorClient = CreateAuthenticatedClient("Coordinator", "sana@greenfield.edu.pk");
        var coordResp = await coordinatorClient.GetAsync("/staff");
        Assert.Equal(HttpStatusCode.Forbidden, coordResp.StatusCode);

        var teacherClient = CreateAuthenticatedClient("Teacher", "ayesha@greenfield.edu.pk");
        var teacherResp = await teacherClient.GetAsync("/staff");
        Assert.Equal(HttpStatusCode.Forbidden, teacherResp.StatusCode);

        var anonClient = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var resetPageResp = await anonClient.GetAsync($"/auth/reset-password?userId={Guid.NewGuid()}&token=sample-token");
        Assert.Equal(HttpStatusCode.OK, resetPageResp.StatusCode);
        Assert.True(resetPageResp.Headers.CacheControl != null && resetPageResp.Headers.CacheControl.NoStore);
        Assert.True(resetPageResp.Headers.TryGetValues("Referrer-Policy", out var refVals) && refVals.Contains("no-referrer"));
        var resetHtml = await resetPageResp.Content.ReadAsStringAsync();
        Assert.Contains("Reset Your Password", resetHtml);
        Assert.Contains("name=\"referrer\" content=\"no-referrer\"", resetHtml);
    }

    private static IEduScopeApiClient CreateStubApiClient()
    {
        return DispatchProxy.Create<IEduScopeApiClient, StaffStubProxy>();
    }

    private sealed record StaffTestUserContext(string Role, string Email);

    private sealed class StaffTestAuthHandler : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        private readonly StaffTestUserContext _user;

        public StaffTestAuthHandler(
            IOptionsMonitor<AuthenticationSchemeOptions> options,
            ILoggerFactory logger,
            UrlEncoder encoder,
            StaffTestUserContext user) : base(options, logger, encoder)
        {
            _user = user;
        }

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var claims = new[]
            {
                new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
                new Claim(ClaimTypes.Name, "Test User"),
                new Claim(ClaimTypes.Email, _user.Email),
                new Claim(ClaimTypes.Role, _user.Role)
            };
            var identity = new ClaimsIdentity(claims, "TestScheme");
            var principal = new ClaimsPrincipal(identity);
            var ticket = new AuthenticationTicket(principal, "TestScheme");
            return Task.FromResult(AuthenticateResult.Success(ticket));
        }
    }

    public class StaffStubProxy : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            return targetMethod?.Name switch
            {
                nameof(IEduScopeApiClient.GetStaffListAsync) => Task.FromResult<IReadOnlyList<StaffDto>>(new[]
                {
                    new StaffDto
                    {
                        Id = Guid.NewGuid(),
                        UserId = Guid.NewGuid(),
                        FullName = "Ayesha Khan",
                        Email = "ayesha@greenfield.edu.pk",
                        Role = "Teacher",
                        IsActive = true,
                        AssignedBranches = new List<string> { "Main Campus" },
                        ActiveScopesCount = 1,
                        CreatedAtUtc = DateTime.UtcNow
                    }
                }),
                nameof(IEduScopeApiClient.GetBranchesAsync) => Task.FromResult<IReadOnlyList<BranchDto>>(Array.Empty<BranchDto>()),
                nameof(IEduScopeApiClient.GetGradesAsync) => Task.FromResult<IReadOnlyList<GradeClassDto>>(Array.Empty<GradeClassDto>()),
                nameof(IEduScopeApiClient.GetSubjectsAsync) => Task.FromResult<IReadOnlyList<SubjectDto>>(Array.Empty<SubjectDto>()),
                _ => null
            };
        }
    }
}
