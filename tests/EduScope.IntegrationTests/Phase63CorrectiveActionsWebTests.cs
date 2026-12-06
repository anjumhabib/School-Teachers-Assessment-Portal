using System.Net;
using System.Reflection;
using System.Security.Claims;
using System.Text.Encodings.Web;
using EduScope.Contracts.Common;
using EduScope.Contracts.Observations;
using EduScope.Contracts.Quality;
using EduScope.IntegrationTests.Infrastructure;
using EduScope.Web.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Xunit;

namespace EduScope.IntegrationTests;

[Collection(EduScopeTestCollection.Name)]
public class Phase63CorrectiveActionsWebTests : IClassFixture<EduScopeWebTestFactory>
{
    private readonly EduScopeWebTestFactory _factory;

    public Phase63CorrectiveActionsWebTests(EduScopeWebTestFactory factory)
    {
        _factory = factory;
    }

    private sealed class P63AuthOptions : AuthenticationSchemeOptions
    {
        public string RoleName { get; set; } = "Teacher";
    }

    private sealed class P63TestAuthHandler : AuthenticationHandler<P63AuthOptions>
    {
        public P63TestAuthHandler(
            IOptionsMonitor<P63AuthOptions> options,
            ILoggerFactory logger,
            UrlEncoder encoder) : base(options, logger, encoder) { }

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var claims = new[]
            {
                new Claim(ClaimTypes.NameIdentifier, "11111111-1111-1111-1111-111111111199"),
                new Claim(ClaimTypes.Email, "test.p63@greenfield.edu.pk"),
                new Claim(ClaimTypes.Name, "Test P63 User"),
                new Claim(ClaimTypes.Role, Options.RoleName)
            };
            var identity = new ClaimsIdentity(claims, Scheme.Name);
            var principal = new ClaimsPrincipal(identity);
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name)));
        }
    }

    public class P63StubApiClient : DispatchProxy
    {
        public static IEduScopeApiClient Create() => Create<IEduScopeApiClient, P63StubApiClient>();

        public CorrectiveActionBoardDto? Board { get; set; }
        public ApiResponse<CorrectiveActionDetailDto>? DetailResponse { get; set; }
        public ApiResponse<ObservationDetailDto>? ObservationDetailResponse { get; set; }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod == null) return null;

            return targetMethod.Name switch
            {
                nameof(IEduScopeApiClient.GetCorrectiveActionsBoardAsync) =>
                    Task.FromResult(Board),
                nameof(IEduScopeApiClient.GetCorrectiveActionDetailAsync) =>
                    Task.FromResult(DetailResponse),
                nameof(IEduScopeApiClient.GetEligibleCorrectiveActionAssigneesAsync) =>
                    Task.FromResult<IReadOnlyList<CorrectiveActionAssigneeOptionDto>>(Array.Empty<CorrectiveActionAssigneeOptionDto>()),
                nameof(IEduScopeApiClient.GetObservationDetailAsync) =>
                    Task.FromResult(ObservationDetailResponse),
                _ => GetDefaultReturnValue(targetMethod.ReturnType)
            };
        }

        private static object? GetDefaultReturnValue(Type returnType)
        {
            if (returnType.IsGenericType && returnType.GetGenericTypeDefinition() == typeof(Task<>))
            {
                var innerType = returnType.GetGenericArguments()[0];
                var fromResult = typeof(Task).GetMethod(nameof(Task.FromResult))!.MakeGenericMethod(innerType);
                object? innerDefault = innerType.IsValueType ? Activator.CreateInstance(innerType) : null;
                return fromResult.Invoke(null, new[] { innerDefault });
            }
            return null;
        }
    }

    private HttpClient CreateAuthenticatedClient(string roleName, P63StubApiClient stub)
    {
        var customFactory = _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services =>
            {
                services.AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme = "P63Test";
                    options.DefaultChallengeScheme = "P63Test";
                }).AddScheme<P63AuthOptions, P63TestAuthHandler>("P63Test", opts => opts.RoleName = roleName);

                services.AddSingleton<IEduScopeApiClient>((IEduScopeApiClient)(object)stub);
            });
        });

        return customFactory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
    }

    [Fact]
    public async Task CorrectiveActionsIndex_RendersRoleSpecificHeadings_And_ActionRows()
    {
        var stub = (P63StubApiClient)P63StubApiClient.Create();
        stub.Board = new CorrectiveActionBoardDto
        {
            TotalCount = 1,
            OpenCount = 1,
            CanCreate = false,
            IsSupervisorView = false,
            Items = new List<CorrectiveActionSummaryDto>
            {
                new()
                {
                    Id = Guid.NewGuid(),
                    Title = "Improve Lesson Planning",
                    Description = "Weekly plans",
                    AssignedToName = "Ayesha Malik",
                    CreatedByName = "Nadia Khan",
                    BranchName = "Main Campus",
                    Priority = "High",
                    Status = "Open",
                    StatusLabel = "Open",
                    DueDate = DateTime.Today.AddDays(5),
                    CreatedAtLocal = DateTime.Now
                }
            }
        };

        var teacherClient = CreateAuthenticatedClient("Teacher", stub);
        var teacherResp = await teacherClient.GetAsync("/corrective-actions");
        Assert.Equal(HttpStatusCode.OK, teacherResp.StatusCode);
        var teacherHtml = await teacherResp.Content.ReadAsStringAsync();
        Assert.Contains("My Improvement Actions", teacherHtml);
        Assert.Contains("Improve Lesson Planning", teacherHtml);
        Assert.DoesNotContain("btn-open-create-action", teacherHtml);

        stub.Board.CanCreate = true;
        stub.Board.IsSupervisorView = true;
        var principalClient = CreateAuthenticatedClient("Principal", stub);
        var principalResp = await principalClient.GetAsync("/corrective-actions");
        Assert.Equal(HttpStatusCode.OK, principalResp.StatusCode);
        var principalHtml = await principalResp.Content.ReadAsStringAsync();
        Assert.Contains("Corrective Actions", principalHtml);
        Assert.Contains("btn-open-create-action", principalHtml);
    }

    [Fact]
    public async Task CorrectiveActionsDetails_ReturnsFriendly404_WhenMissingOrUnauthorized()
    {
        var stub = (P63StubApiClient)P63StubApiClient.Create();
        stub.DetailResponse = ApiResponse<CorrectiveActionDetailDto>.Fail("Not found");

        var teacherClient = CreateAuthenticatedClient("Teacher", stub);
        var resp = await teacherClient.GetAsync($"/corrective-actions/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, resp.StatusCode);
        var html = await resp.Content.ReadAsStringAsync();
        Assert.Contains("Action Not Available", html);
    }

    [Fact]
    public async Task ObservationDetails_ShowsCreateImprovementActionOnlyForSupervisor()
    {
        var stub = (P63StubApiClient)P63StubApiClient.Create();
        var obsId = Guid.NewGuid();
        stub.ObservationDetailResponse = ApiResponse<ObservationDetailDto>.Ok(new ObservationDetailDto
        {
            AssessmentInstanceId = obsId,
            Title = "Classroom Observation",
            TeacherName = "Ayesha Malik",
            SchoolName = "Greenfield",
            BranchName = "Main",
            ObservationLocalDate = DateTime.Today,
            IsReleased = true,
            IsSupervisorView = true,
            CanRelease = true
        });

        var principalClient = CreateAuthenticatedClient("Principal", stub);
        var supResp = await principalClient.GetAsync($"/observations/{obsId}");
        Assert.Equal(HttpStatusCode.OK, supResp.StatusCode);
        var supHtml = await supResp.Content.ReadAsStringAsync();
        Assert.Contains("btn-create-improvement-action", supHtml);

        stub.ObservationDetailResponse.Data!.IsSupervisorView = false;
        stub.ObservationDetailResponse.Data!.CanRelease = false;
        var teacherClient = CreateAuthenticatedClient("Teacher", stub);
        var teacherResp = await teacherClient.GetAsync($"/observations/{obsId}");
        Assert.Equal(HttpStatusCode.OK, teacherResp.StatusCode);
        var teacherHtml = await teacherResp.Content.ReadAsStringAsync();
        Assert.DoesNotContain("btn-create-improvement-action", teacherHtml);
    }
}
