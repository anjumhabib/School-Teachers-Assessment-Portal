using System.Net;
using System.Reflection;
using System.Security.Claims;
using System.Text.Encodings.Web;
using EduScope.Contracts.Common;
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
public class Phase71ReportingWebTests : IClassFixture<EduScopeWebTestFactory>
{
    private readonly EduScopeWebTestFactory _factory;

    public Phase71ReportingWebTests(EduScopeWebTestFactory factory)
    {
        _factory = factory;
    }

    private sealed class P71AuthOptions : AuthenticationSchemeOptions
    {
        public string RoleName { get; set; } = "Principal";
    }

    private sealed class P71TestAuthHandler : AuthenticationHandler<P71AuthOptions>
    {
        public P71TestAuthHandler(
            IOptionsMonitor<P71AuthOptions> options,
            ILoggerFactory logger,
            UrlEncoder encoder) : base(options, logger, encoder) { }

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var claims = new[]
            {
                new Claim(ClaimTypes.NameIdentifier, "22222222-2222-2222-2222-222222222299"),
                new Claim(ClaimTypes.Email, "test.p71@greenfield.edu.pk"),
                new Claim(ClaimTypes.Name, "Test P71 User"),
                new Claim(ClaimTypes.Role, Options.RoleName)
            };
            var identity = new ClaimsIdentity(claims, Scheme.Name);
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }

    public class P71StubApiClient : DispatchProxy
    {
        public static IEduScopeApiClient Create() => Create<IEduScopeApiClient, P71StubApiClient>();

        public ApiResponse<ReportFilterMetadataDto>? MetadataResponse { get; set; }
        public ApiResponse<SchoolAssessmentSummaryReportDto>? AssessmentSummaryResponse { get; set; }
        public ApiResponse<CoordinatorWorkloadReportDto>? CoordinatorWorkloadResponse { get; set; }
        public ApiResponse<TeacherObservationReportDto>? TeacherObservationResponse { get; set; }
        public ApiResponse<SchoolComparisonReportDto>? SchoolComparisonResponse { get; set; }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod == null) return null;

            return targetMethod.Name switch
            {
                nameof(IEduScopeApiClient.GetReportFilterMetadataAsync) => Task.FromResult(MetadataResponse),
                nameof(IEduScopeApiClient.GetAssessmentSummaryReportAsync) => Task.FromResult(AssessmentSummaryResponse),
                nameof(IEduScopeApiClient.GetCoordinatorWorkloadReportAsync) => Task.FromResult(CoordinatorWorkloadResponse),
                nameof(IEduScopeApiClient.GetTeacherObservationReportAsync) => Task.FromResult(TeacherObservationResponse),
                nameof(IEduScopeApiClient.GetSchoolComparisonReportAsync) => Task.FromResult(SchoolComparisonResponse),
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

    private HttpClient CreateAuthenticatedClient(string roleName, P71StubApiClient stub)
    {
        var customFactory = _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services =>
            {
                services.AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme = "P71Test";
                    options.DefaultChallengeScheme = "P71Test";
                }).AddScheme<P71AuthOptions, P71TestAuthHandler>("P71Test", opts => opts.RoleName = roleName);

                services.AddSingleton<IEduScopeApiClient>((IEduScopeApiClient)(object)stub);
            });
        });

        return customFactory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
    }

    [Fact]
    public async Task ReportsIndex_RendersSimplePrincipalView_WithoutFakeExportButtons()
    {
        var stub = (P71StubApiClient)P71StubApiClient.Create();
        stub.MetadataResponse = ApiResponse<ReportFilterMetadataDto>.Ok(new ReportFilterMetadataDto
        {
            DefaultReportKey = ReportTypes.AssessmentSummary,
            DefaultDateFrom = new DateTime(2026, 12, 1),
            DefaultDateTo = new DateTime(2026, 12, 8),
            AvailableReports = new List<ReportDefinitionDto>
            {
                new() { Key = ReportTypes.AssessmentSummary, Title = "Assessment Summary", Description = "Assessment summary." },
                new() { Key = ReportTypes.CoordinatorWorkload, Title = "Coordinator Work Summary", Description = "Coordinator work." }
            }
        });
        stub.AssessmentSummaryResponse = ApiResponse<SchoolAssessmentSummaryReportDto>.Ok(new SchoolAssessmentSummaryReportDto
        {
            Context = new ReportContextInfoDto
            {
                ReportKey = ReportTypes.AssessmentSummary,
                ReportTitle = "School Assessment Summary",
                ScopeSummary = "Greenfield Public School · Main Campus",
                PeriodSummary = "Dec 1, 2026 – Dec 8, 2026",
                DateBasisLabel = "Cohort by Scheduled Date",
                GeneratedAtLocal = DateTime.Now
            },
            Summary = new AssessmentSummaryKpisDto
            {
                ScheduledTasksCount = 3,
                AssessmentCount = 4,
                ApprovedCount = 2,
                AwaitingReviewCount = 1,
                OverdueCount = 1,
                CompletionRate = 50.0m,
                ScoredAssessmentsCount = 2,
                AverageApprovedScore = 85.5m
            },
            Rows = new PagedResult<AssessmentSummaryRowDto>
            {
                PageNumber = 1,
                PageSize = 25,
                TotalCount = 1,
                Items = new List<AssessmentSummaryRowDto>
                {
                    new()
                    {
                        AssessmentInstanceId = Guid.NewGuid(),
                        TaskOccurrenceId = Guid.NewGuid(),
                        TaskTitle = "Grade 8 Notebook Check",
                        TemplateName = "Student Notebook Inspection",
                        TargetType = "Student",
                        TargetDisplayName = "Adan Saeed",
                        BranchName = "Main Campus",
                        GradeName = "Grade 8",
                        SectionName = "A",
                        SubjectName = "English",
                        EvaluatorName = "Sana Fatima",
                        ScheduledDate = new DateTime(2026, 12, 5),
                        DueDate = new DateTime(2026, 12, 7),
                        Status = "Approved",
                        StatusLabel = "Approved",
                        NormalizedPercentage = 90m,
                        DrillDownUrl = "/tasks/123"
                    }
                }
            }
        });

        var client = CreateAuthenticatedClient("Principal", stub);
        var resp = await client.GetAsync("/reports");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);

        var html = await resp.Content.ReadAsStringAsync();
        Assert.Contains("School Reports", html);
        Assert.Contains("Grade 8 Notebook Check", html);
        Assert.Contains("85.5%", html);
        Assert.DoesNotContain("Export DOCX", html);
        Assert.DoesNotContain("Export CSV", html);
    }

    [Fact]
    public async Task ReportsIndex_Returns403_WhenUnauthorizedReportRequested()
    {
        var stub = (P71StubApiClient)P71StubApiClient.Create();
        stub.MetadataResponse = ApiResponse<ReportFilterMetadataDto>.Ok(new ReportFilterMetadataDto
        {
            DefaultReportKey = ReportTypes.TeacherObservations,
            AvailableReports = new List<ReportDefinitionDto>
            {
                new() { Key = ReportTypes.TeacherObservations, Title = "Teacher Observations", Description = "Released observations." }
            }
        });

        var client = CreateAuthenticatedClient("Teacher", stub);
        var resp = await client.GetAsync("/reports?report=school-comparison");
        Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
    }

    [Theory]
    [InlineData("Owner")]
    [InlineData("Principal")]
    [InlineData("SeniorCoordinator")]
    [InlineData("HOD")]
    [InlineData("Coordinator")]
    [InlineData("SchoolAdmin")]
    [InlineData("ManagementViewer")]
    public void NavigationService_HasSingleDeduplicatedReportsLink_ForAuthorizedRoles(string role)
    {
        var nav = new NavigationService();
        var user = new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
            new Claim(ClaimTypes.Role, role)
        }, "Test"));

        var sections = nav.GetNavigationSections(user, "reports");
        var reportLinks = sections.SelectMany(s => s.Items).Where(i => i.Url == "/reports").ToList();
        Assert.Single(reportLinks);
    }

    [Fact]
    public void NavigationService_PlatformAdminReportsRequiresSupportContext()
    {
        var nav = new NavigationService();
        var paNoContext = new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
            new Claim(ClaimTypes.Role, "PlatformAdmin")
        }, "Test"));
        Assert.DoesNotContain(nav.GetNavigationSections(paNoContext, "reports").SelectMany(s => s.Items), i => i.Url == "/reports");

        var paSupport = new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
            new Claim(ClaimTypes.Role, "PlatformAdmin"),
            new Claim("school_id", Guid.NewGuid().ToString())
        }, "Test"));
        Assert.Single(nav.GetNavigationSections(paSupport, "reports").SelectMany(s => s.Items), i => i.Url == "/reports");
    }
}
