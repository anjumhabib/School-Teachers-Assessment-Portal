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
public class Phase72ReportingWebTests : IClassFixture<EduScopeWebTestFactory>
{
    private readonly EduScopeWebTestFactory _factory;

    public Phase72ReportingWebTests(EduScopeWebTestFactory factory)
    {
        _factory = factory;
    }

    private sealed class P72AuthOptions : AuthenticationSchemeOptions
    {
        public string RoleName { get; set; } = "Principal";
    }

    private sealed class P72TestAuthHandler : AuthenticationHandler<P72AuthOptions>
    {
        public P72TestAuthHandler(
            IOptionsMonitor<P72AuthOptions> options,
            ILoggerFactory logger,
            UrlEncoder encoder) : base(options, logger, encoder) { }

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var claims = new[]
            {
                new Claim(ClaimTypes.NameIdentifier, "22222222-2222-2222-2222-222222222298"),
                new Claim(ClaimTypes.Email, "test.p72@greenfield.edu.pk"),
                new Claim(ClaimTypes.Name, "Test P72 User"),
                new Claim(ClaimTypes.Role, Options.RoleName)
            };
            var identity = new ClaimsIdentity(claims, Scheme.Name);
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }

    public class P72StubApiClient : DispatchProxy
    {
        public static IEduScopeApiClient Create() => Create<IEduScopeApiClient, P72StubApiClient>();

        public ApiResponse<ReportFilterMetadataDto>? MetadataResponse { get; set; }
        public ApiResponse<SchoolAssessmentSummaryReportDto>? AssessmentSummaryResponse { get; set; }
        public ReportExportApiResponse? ExportResponse { get; set; }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            return targetMethod?.Name switch
            {
                nameof(IEduScopeApiClient.GetReportFilterMetadataAsync) => Task.FromResult(MetadataResponse),
                nameof(IEduScopeApiClient.GetAssessmentSummaryReportAsync) => Task.FromResult(AssessmentSummaryResponse),
                nameof(IEduScopeApiClient.ExportReportAsync) => Task.FromResult(ExportResponse ?? new ReportExportApiResponse
                {
                    Success = false,
                    StatusCode = 403,
                    ErrorMessage = "Forbidden"
                }),
                _ => null
            };
        }
    }

    private HttpClient CreateClient(string roleName, Action<P72StubApiClient> configure)
    {
        var stub = P72StubApiClient.Create();
        configure((P72StubApiClient)(object)stub);

        return _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services =>
            {
                services.AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme = "TestP72";
                    options.DefaultChallengeScheme = "TestP72";
                }).AddScheme<P72AuthOptions, P72TestAuthHandler>("TestP72", opts => opts.RoleName = roleName);

                services.AddScoped<IEduScopeApiClient>(_ => stub);
            });
        }).CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
    }

    private static ReportFilterMetadataDto BuildMetadata(bool canPdf, bool canDocx, bool canCsv) => new()
    {
        DefaultReportKey = ReportTypes.AssessmentSummary,
        DefaultDateFrom = new DateTime(2026, 12, 1),
        DefaultDateTo = new DateTime(2026, 12, 9),
        AvailableReports = new List<ReportDefinitionDto>
        {
            new() { Key = ReportTypes.AssessmentSummary, Title = "School Assessment Summary" }
        },
        CanExportPdf = canPdf,
        CanExportDocx = canDocx,
        CanExportCsv = canCsv
    };

    private static SchoolAssessmentSummaryReportDto BuildSampleSummary() => new()
    {
        Context = new ReportContextInfoDto
        {
            ReportKey = ReportTypes.AssessmentSummary,
            ReportTitle = "School Assessment Summary",
            PeriodSummary = "2026-12-01 to 2026-12-09",
            ScopeSummary = "Greenfield Academy",
            DateBasisLabel = "Cohort by Scheduled Date",
            GeneratedAtLocal = new DateTime(2026, 12, 9, 12, 0, 0)
        },
        Summary = new AssessmentSummaryKpisDto { ScheduledTasksCount = 1, AssessmentCount = 1, ApprovedCount = 1 },
        Rows = new PagedResult<AssessmentSummaryRowDto> { PageNumber = 1, PageSize = 25, TotalCount = 1 }
    };

    [Fact]
    public async Task ReportsPage_RendersOnlyAuthorizedExportFormats_AndHidesForReadOnlyRole()
    {
        var clientPrincipal = CreateClient("Principal", stub =>
        {
            stub.MetadataResponse = ApiResponse<ReportFilterMetadataDto>.Ok(BuildMetadata(canPdf: true, canDocx: true, canCsv: false));
            stub.AssessmentSummaryResponse = ApiResponse<SchoolAssessmentSummaryReportDto>.Ok(BuildSampleSummary());
        });

        var htmlPrin = await (await clientPrincipal.GetAsync("/reports")).Content.ReadAsStringAsync();
        Assert.Contains("id=\"btn-export-report\"", htmlPrin);
        Assert.Contains("id=\"btn-export-pdf\"", htmlPrin);
        Assert.Contains("id=\"btn-export-docx\"", htmlPrin);
        Assert.DoesNotContain("id=\"btn-export-csv\"", htmlPrin);

        var clientSchoolAdmin = CreateClient("SchoolAdmin", stub =>
        {
            stub.MetadataResponse = ApiResponse<ReportFilterMetadataDto>.Ok(BuildMetadata(canPdf: false, canDocx: false, canCsv: false));
            stub.AssessmentSummaryResponse = ApiResponse<SchoolAssessmentSummaryReportDto>.Ok(BuildSampleSummary());
        });

        var htmlSa = await (await clientSchoolAdmin.GetAsync("/reports")).Content.ReadAsStringAsync();
        Assert.DoesNotContain("id=\"btn-export-report\"", htmlSa);
    }

    [Fact]
    public async Task ReportsExportProxy_StreamsFileWithSecurityHeaders_AndPropagates403OnDenial()
    {
        var clientOk = CreateClient("Principal", stub =>
        {
            stub.ExportResponse = new ReportExportApiResponse
            {
                Success = true,
                StatusCode = 200,
                Content = "%PDF-1.4\n"u8.ToArray(),
                ContentType = "application/pdf",
                FileName = "EduScope_Assessment_Summary_2026-12-01_to_2026-12-09.pdf"
            };
        });

        var okResp = await clientOk.GetAsync("/reports/export?report=assessment-summary&format=pdf&dateFrom=2026-12-01&dateTo=2026-12-09");
        Assert.Equal(HttpStatusCode.OK, okResp.StatusCode);
        Assert.Equal("application/pdf", okResp.Content.Headers.ContentType?.MediaType);
        Assert.Contains("no-store", okResp.Headers.CacheControl?.ToString() ?? string.Empty);
        Assert.Equal("nosniff", okResp.Headers.GetValues("X-Content-Type-Options").FirstOrDefault());

        var clientDenied = CreateClient("SchoolAdmin", stub =>
        {
            stub.ExportResponse = new ReportExportApiResponse
            {
                Success = false,
                StatusCode = 403,
                ErrorMessage = "You do not have permission to export reports in PDF format."
            };
        });

        var deniedResp = await clientDenied.GetAsync("/reports/export?report=assessment-summary&format=pdf");
        Assert.Equal(HttpStatusCode.Forbidden, deniedResp.StatusCode);
        var deniedBody = await deniedResp.Content.ReadAsStringAsync();
        Assert.Contains("You do not have permission", deniedBody);

        var badReq = await clientOk.GetAsync("/reports/export");
        Assert.Equal(HttpStatusCode.BadRequest, badReq.StatusCode);
    }
}
