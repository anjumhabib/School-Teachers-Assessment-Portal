using System.Net;
using System.Reflection;
using System.Security.Claims;
using System.Text.Encodings.Web;
using EduScope.Contracts.Dashboard;
using EduScope.Contracts.Reports;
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
public class Phase73DashboardWebTests : IClassFixture<EduScopeWebTestFactory>
{
    private readonly EduScopeWebTestFactory _factory;

    public Phase73DashboardWebTests(EduScopeWebTestFactory factory)
    {
        _factory = factory;
    }

    private sealed class P73AuthOptions : AuthenticationSchemeOptions
    {
        public string RoleName { get; set; } = "Principal";
        public bool IsPlatformAdmin { get; set; }
    }

    private sealed class P73TestAuthHandler : AuthenticationHandler<P73AuthOptions>
    {
        public P73TestAuthHandler(
            IOptionsMonitor<P73AuthOptions> options,
            ILoggerFactory logger,
            UrlEncoder encoder) : base(options, logger, encoder) { }

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, "33333333-3333-3333-3333-333333333399"),
                new(ClaimTypes.Email, "test.p73@greenfield.edu.pk"),
                new(ClaimTypes.Name, "Test P73 User"),
                new(ClaimTypes.Role, Options.RoleName)
            };
            if (Options.IsPlatformAdmin)
            {
                claims.Add(new Claim("is_platform_admin", "True"));
            }

            var identity = new ClaimsIdentity(claims, Scheme.Name);
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }

    public class P73StubApiClient : DispatchProxy
    {
        public static IEduScopeApiClient Create() => Create<IEduScopeApiClient, P73StubApiClient>();

        public DashboardAnalyticsApiResult? AnalyticsResult { get; set; }
        public DashboardSummaryDto? SummaryResult { get; set; }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod == null) return null;
            return targetMethod.Name switch
            {
                nameof(IEduScopeApiClient.GetDashboardAnalyticsAsync) => Task.FromResult(
                    AnalyticsResult ?? new DashboardAnalyticsApiResult { Success = false, StatusCode = 500, ErrorMessage = "Not configured" }),
                nameof(IEduScopeApiClient.GetDashboardSummaryAsync) => Task.FromResult(SummaryResult),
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

    private HttpClient CreateAuthenticatedClient(string roleName, P73StubApiClient stub, bool isPlatformAdmin = false)
    {
        var customFactory = _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services =>
            {
                services.AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme = "P73Test";
                    options.DefaultChallengeScheme = "P73Test";
                }).AddScheme<P73AuthOptions, P73TestAuthHandler>("P73Test", opts =>
                {
                    opts.RoleName = roleName;
                    opts.IsPlatformAdmin = isPlatformAdmin;
                });

                services.AddSingleton<IEduScopeApiClient>((IEduScopeApiClient)(object)stub);
            });
        });

        return customFactory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
    }

    private static DashboardAnalyticsDto BuildSampleAnalytics(string mode, string roleDisplay)
    {
        return new DashboardAnalyticsDto
        {
            Context = new DashboardAnalyticsContextDto
            {
                RoleDisplay = roleDisplay,
                DashboardMode = mode,
                SchoolName = "Greenfield Public School",
                BranchName = "Main Campus",
                ScopeSummary = "Greenfield Public School · Main Campus",
                PeriodSummary = "All Dates",
                SessionSummary = "2026-2027 (Current)",
                LastUpdatedDisplay = "Dec 10, 2026 12:05:00 PM"
            },
            Kpis = new List<DashboardKpiCardDto>
            {
                new() { Key = "completion", Title = "Completion Rate", ValueDisplay = "75%", Subtext = "3 approved / 4 eligible", Tone = "green" }
            },
            AssessmentStatusDistribution = new DashboardStatusDistributionDto
            {
                ScheduledTasksCount = 2,
                TotalAssessmentsCount = 4,
                ApprovedCount = 3,
                SubmittedCount = 1,
                CompletionRate = 75.0m,
                Segments = new List<DashboardChartSegmentDto>
                {
                    new() { Key = "approved", Label = "Finally Approved", Count = 3, Percentage = 75.0m, Color = "#16866a", DrillDownUrl = "/reports?report=assessment-summary&status=approved" },
                    new() { Key = "submitted", Label = "Submitted — Awaiting Review", Count = 1, Percentage = 25.0m, Color = "#2863e6", DrillDownUrl = "/reviews" }
                }
            },
            CompletionTrend = new DashboardTrendChartDto
            {
                Granularity = "month",
                Buckets = new List<DashboardTrendPointDto>
                {
                    new() { BucketKey = "2026-12", Label = "Dec 2026", EligibleAssessmentsCount = 4, FinallyApprovedCount = 3, CompletionRate = 75.0m, ApprovalEventsCount = 3 }
                }
            }
        };
    }

    [Fact]
    public async Task AnalyticsView_And_JsonProxy_RenderLiveData_WithNoStoreCacheHeaders()
    {
        var stub = (P73StubApiClient)P73StubApiClient.Create();
        stub.AnalyticsResult = new DashboardAnalyticsApiResult
        {
            Success = true,
            StatusCode = 200,
            Data = BuildSampleAnalytics("Principal", "Principal")
        };

        var client = CreateAuthenticatedClient("Principal", stub);
        var htmlResp = await client.GetAsync("/analytics");
        Assert.Equal(HttpStatusCode.OK, htmlResp.StatusCode);
        var html = await htmlResp.Content.ReadAsStringAsync();
        Assert.Contains("Academic Analytics", html);
        Assert.Contains("Last updated:", html);
        Assert.Contains("btn-refresh-analytics", html);
        Assert.Contains("analytics-initial-data", html);
        Assert.DoesNotContain("88%", html); // Old hardcoded prototype figure gone

        var dataResp = await client.GetAsync("/analytics/data");
        Assert.Equal(HttpStatusCode.OK, dataResp.StatusCode);
        Assert.Contains("no-store", dataResp.Headers.CacheControl?.ToString() ?? string.Empty);

        var badDateResp = await client.GetAsync("/analytics/data?dateFrom=2026-12-20&dateTo=2026-12-01");
        Assert.Equal(HttpStatusCode.BadRequest, badDateResp.StatusCode);
    }

    [Fact]
    public async Task AnalyticsView_PlatformAdminWithoutSupportContext_ShowsSupportContextPrompt()
    {
        var stub = (P73StubApiClient)P73StubApiClient.Create();
        stub.AnalyticsResult = new DashboardAnalyticsApiResult
        {
            Success = false,
            StatusCode = 403,
            ErrorMessage = "Platform Administrator reporting requires an explicit tenant or school support context."
        };

        var client = CreateAuthenticatedClient("PlatformAdmin", stub, isPlatformAdmin: true);
        var resp = await client.GetAsync("/analytics");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var html = await resp.Content.ReadAsStringAsync();
        Assert.Contains("Support Context Required", html);
    }

    [Fact]
    public async Task AnalyticsView_ManagementViewerDenied_Returns403()
    {
        var stub = (P73StubApiClient)P73StubApiClient.Create();
        stub.AnalyticsResult = new DashboardAnalyticsApiResult
        {
            Success = false,
            StatusCode = 403,
            ErrorMessage = "Management Viewer access requires an explicit school scope or consolidated reporting permission."
        };

        var client = CreateAuthenticatedClient("ManagementViewer", stub);
        var resp = await client.GetAsync("/analytics");
        Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
        var html = await resp.Content.ReadAsStringAsync();
        Assert.Contains("Access Denied", html);
    }

    [Theory]
    [InlineData("Owner")]
    [InlineData("Principal")]
    [InlineData("SeniorCoordinator")]
    [InlineData("HOD")]
    [InlineData("Coordinator")]
    [InlineData("Teacher")]
    [InlineData("SchoolAdmin")]
    [InlineData("ManagementViewer")]
    public void NavigationService_IncludesSingleAnalyticsLink_ForAuthorizedRoles(string role)
    {
        var nav = new NavigationService();
        var user = new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
            new Claim(ClaimTypes.Role, role)
        }, "Test"));

        var items = nav.GetNavigationSections(user, "insights").SelectMany(s => s.Items).ToList();
        Assert.Single(items, i => i.Url == "/analytics");
    }
}
