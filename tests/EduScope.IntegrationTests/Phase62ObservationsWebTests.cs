using System.Net;
using System.Reflection;
using System.Security.Claims;
using System.Text.Encodings.Web;
using EduScope.Contracts.Common;
using EduScope.Contracts.Observations;
using EduScope.Contracts.Tasks;
using EduScope.Contracts.Tenancy;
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
public class Phase62ObservationsWebTests : IClassFixture<EduScopeWebTestFactory>
{
    private readonly EduScopeWebTestFactory _factory;

    public Phase62ObservationsWebTests(EduScopeWebTestFactory factory)
    {
        _factory = factory;
    }

    private sealed class P62AuthOptions : AuthenticationSchemeOptions
    {
        public string RoleName { get; set; } = "Teacher";
    }

    private sealed class P62TestAuthHandler : AuthenticationHandler<P62AuthOptions>
    {
        public P62TestAuthHandler(
            IOptionsMonitor<P62AuthOptions> options,
            ILoggerFactory logger,
            UrlEncoder encoder) : base(options, logger, encoder) { }

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var claims = new[]
            {
                new Claim(ClaimTypes.NameIdentifier, "11111111-1111-1111-1111-111111111199"),
                new Claim(ClaimTypes.Email, "test.p62@greenfield.edu.pk"),
                new Claim(ClaimTypes.Name, "Test P62 User"),
                new Claim(ClaimTypes.Role, Options.RoleName)
            };
            var identity = new ClaimsIdentity(claims, Scheme.Name);
            var principal = new ClaimsPrincipal(identity);
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name)));
        }
    }

    public class P62StubApiClient : DispatchProxy
    {
        public static IEduScopeApiClient Create() => Create<IEduScopeApiClient, P62StubApiClient>();

        protected override object? Invoke(System.Reflection.MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod == null) return null;

            if (targetMethod.Name == nameof(IEduScopeApiClient.GetObservationsAsync))
            {
                return Task.FromResult<IReadOnlyList<ObservationSummaryDto>>(new List<ObservationSummaryDto>
                {
                    new()
                    {
                        AssessmentInstanceId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa1"),
                        Title = "Classroom Observation — Ayesha Malik",
                        TemplateName = "Classroom Observation Rubric",
                        ObservationLocalDate = new DateTime(2026, 12, 5, 10, 0, 0),
                        SchoolName = "Greenfield Academy",
                        BranchName = "Main Campus",
                        TeacherName = "Ayesha Malik",
                        EvaluatorName = "Sana Fatima",
                        NormalizedPercentage = 88m,
                        Status = "Approved",
                        IsReleased = true,
                        IsAcknowledged = false,
                        CanAcknowledge = true,
                        EvaluatorRemarks = "Strong student engagement."
                    }
                });
            }

            if (targetMethod.Name == nameof(IEduScopeApiClient.GetSupervisoryObservationsAsync))
            {
                return Task.FromResult<IReadOnlyList<ObservationSummaryDto>>(new List<ObservationSummaryDto>
                {
                    new()
                    {
                        AssessmentInstanceId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa2"),
                        Title = "Classroom Observation — Manual Release Pending",
                        TemplateName = "Classroom Observation Rubric",
                        ObservationLocalDate = new DateTime(2026, 12, 5, 10, 0, 0),
                        ApprovedAtLocal = new DateTime(2026, 12, 5, 11, 0, 0),
                        SchoolName = "Greenfield Academy",
                        BranchName = "Main Campus",
                        TeacherName = "Ayesha Malik",
                        EvaluatorName = "Sana Fatima",
                        NormalizedPercentage = 92m,
                        Status = "Approved",
                        IsReleased = false,
                        CanRelease = true
                    }
                });
            }

            if (targetMethod.Name == nameof(IEduScopeApiClient.GetObservationDetailAsync))
            {
                var id = (Guid)args![0]!;
                if (id == Guid.Parse("ffffffff-ffff-ffff-ffff-ffffffffffff"))
                {
                    return Task.FromResult<ApiResponse<ObservationDetailDto>?>(ApiResponse<ObservationDetailDto>.Fail("Observation was not found."));
                }
                return Task.FromResult<ApiResponse<ObservationDetailDto>?>(ApiResponse<ObservationDetailDto>.Ok(new ObservationDetailDto
                {
                    AssessmentInstanceId = id,
                    Title = "Classroom Observation — Ayesha Malik",
                    TemplateName = "Classroom Observation Rubric",
                    ObservationLocalDate = new DateTime(2026, 12, 5, 10, 0, 0),
                    SchoolName = "Greenfield Academy",
                    BranchName = "Main Campus",
                    TeacherName = "Ayesha Malik",
                    EvaluatorName = "Sana Fatima",
                    NormalizedPercentage = 88m,
                    Status = "Approved",
                    IsReleased = true,
                    IsAcknowledged = false,
                    CanAcknowledge = true,
                    EvaluatorRemarks = "Strong student engagement.",
                    CriteriaTree = new List<TaskCriterionDto>
                    {
                        new("GRP-1", "Pedagogical Delivery", null, "Informational", "NoneGroup", 0, 0, false, 1, Children: new List<TaskCriterionDto>
                        {
                            new("CR-1", "Instructional Clarity", "GRP-1", "Rating1To5", "Direct", 5, 1, true, 1, "4", 4m, Level: 1)
                        })
                    }
                }));
            }

            if (targetMethod.Name == nameof(IEduScopeApiClient.GetSchoolsAsync))
            {
                return Task.FromResult<IReadOnlyList<SchoolDto>>(new List<SchoolDto>
                {
                    new(Guid.NewGuid(), Guid.NewGuid(), "Greenfield Academy", "GFA", null, true, 1, Array.Empty<BranchDto>(), "SingleTier", "AutoOnApproval")
                });
            }

            if (targetMethod.ReturnType == typeof(Task)) return Task.CompletedTask;
            if (targetMethod.ReturnType.IsGenericType && targetMethod.ReturnType.GetGenericTypeDefinition() == typeof(Task<>))
            {
                var resultType = targetMethod.ReturnType.GetGenericArguments()[0];
                if (resultType.IsGenericType && resultType.GetGenericTypeDefinition() == typeof(IReadOnlyList<>))
                {
                    var elemType = resultType.GetGenericArguments()[0];
                    var emptyArr = Array.CreateInstance(elemType, 0);
                    return typeof(Task).GetMethod(nameof(Task.FromResult))!.MakeGenericMethod(resultType).Invoke(null, new object?[] { emptyArr });
                }
                var defaultVal = resultType.IsValueType ? Activator.CreateInstance(resultType) : null;
                return typeof(Task).GetMethod(nameof(Task.FromResult))!.MakeGenericMethod(resultType).Invoke(null, new object?[] { defaultVal });
            }
            return null;
        }
    }

    private sealed class P62ExceptionFilter : Microsoft.AspNetCore.Mvc.Filters.IExceptionFilter
    {
        public void OnException(Microsoft.AspNetCore.Mvc.Filters.ExceptionContext context)
        {
            context.Result = new Microsoft.AspNetCore.Mvc.ContentResult
            {
                StatusCode = 500,
                Content = context.Exception.ToString()
            };
            context.ExceptionHandled = true;
        }
    }

    private HttpClient CreateAuthenticatedClient(string role)
    {
        return _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services =>
            {
                services.AddScoped<IEduScopeApiClient>(_ => P62StubApiClient.Create());
                services.AddMvc(o => o.Filters.Add<P62ExceptionFilter>());
                services.AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme = "P62Scheme";
                    options.DefaultChallengeScheme = "P62Scheme";
                })
                .AddScheme<P62AuthOptions, P62TestAuthHandler>("P62Scheme", opts => opts.RoleName = role);
            });
        }).CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
    }

    private static ClaimsPrincipal BuildUser(params string[] roles)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
            new(ClaimTypes.Email, "test@greenfield.edu.pk")
        };
        foreach (var r in roles)
            claims.Add(new Claim(ClaimTypes.Role, r));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"));
    }

    [Theory]
    [InlineData("Teacher", "My Observations")]
    [InlineData("Principal", "Observations")]
    [InlineData("AcademicHead", "Observations")]
    [InlineData("SeniorCoordinator", "Observations")]
    [InlineData("HOD", "Observations")]
    [InlineData("SchoolAdmin", "Observations")]
    [InlineData("Owner", "Observations")]
    public void NavigationService_IncludesObservationsForAuthorizedRoles(string role, string expectedTitle)
    {
        var nav = new NavigationService();
        var user = BuildUser(role);
        var items = nav.GetNavigationSections(user, "observations").SelectMany(s => s.Items).ToList();
        Assert.Contains(items, i => i.Url == "/observations" && i.Title == expectedTitle);
    }

    [Theory]
    [InlineData("Coordinator")]
    [InlineData("ManagementViewer")]
    public void NavigationService_ExcludesObservationsForNonObservationRoles(string role)
    {
        var nav = new NavigationService();
        var user = BuildUser(role);
        var items = nav.GetNavigationSections(user, "observations").SelectMany(s => s.Items).ToList();
        Assert.DoesNotContain(items, i => i.Url == "/observations");
    }

    [Fact]
    public async Task UnauthenticatedObservationsRequest_RedirectsToLogin()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var resp = await client.GetAsync("/observations");
        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.StartsWith("/auth/login", resp.Headers.Location?.PathAndQuery, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task TeacherObservationsListAndDetails_RenderPlainLanguageUiAndAcknowledgementForm()
    {
        using var client = CreateAuthenticatedClient("Teacher");

        var indexResp = await client.GetAsync("/observations");
        var html = WebUtility.HtmlDecode(await indexResp.Content.ReadAsStringAsync());
        Assert.True(indexResp.StatusCode == HttpStatusCode.OK, $"Status={indexResp.StatusCode}\n{html}");

        Assert.Contains("My Observations", html);
        Assert.Contains("View feedback from your classroom observations and acknowledge when you have read it.", html);
        Assert.Contains("New Feedback", html);
        Assert.Contains("Awaiting Acknowledgement", html);
        Assert.Contains("Acknowledged", html);
        Assert.Contains("View Feedback", html);
        Assert.DoesNotContain("/tasks/T-1003", html);

        var detailResp = await client.GetAsync("/observations/aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa1");
        Assert.Equal(HttpStatusCode.OK, detailResp.StatusCode);
        var detailHtml = WebUtility.HtmlDecode(await detailResp.Content.ReadAsStringAsync());

        Assert.Contains("Acknowledge Observation", detailHtml);
        Assert.Contains("Pedagogical Delivery", detailHtml);
        Assert.Contains("Instructional Clarity", detailHtml);
        Assert.DoesNotContain("btn-save-draft", detailHtml);
        Assert.Contains("I confirm that I have read this observation and its feedback.", detailHtml);
        Assert.Contains("My Reflection (Optional)", detailHtml);
        Assert.Contains("class=\"form-textarea\"", detailHtml);
        Assert.Contains("You may share your comments or planned improvements. Acknowledging does not mean you agree with every finding.", detailHtml);
        Assert.Contains("__RequestVerificationToken", detailHtml);
    }

    [Fact]
    public async Task PrincipalAndOversightObservationsPages_EnforceReleaseActionVisibility()
    {
        using var principalClient = CreateAuthenticatedClient("Principal");
        var pResp = await principalClient.GetAsync("/observations");
        Assert.Equal(HttpStatusCode.OK, pResp.StatusCode);
        var pHtml = WebUtility.HtmlDecode(await pResp.Content.ReadAsStringAsync());
        Assert.Contains("Observations & Release", pHtml);
        Assert.Contains("Awaiting Release", pHtml);
        Assert.Contains("Release to Teacher", pHtml);
        Assert.Contains("Release Observation to Teacher?", pHtml);
        Assert.Contains("Confirm Release", pHtml);
        Assert.Contains("id=\"release-confirm-modal\"", pHtml);

        var settingsResp = await principalClient.GetAsync("/settings");
        Assert.Equal(HttpStatusCode.OK, settingsResp.StatusCode);
        var settingsHtml = WebUtility.HtmlDecode(await settingsResp.Content.ReadAsStringAsync());
        Assert.Contains("Observation Release Policy", settingsHtml);
        Assert.Contains("/settings/release-policy", settingsHtml);

        using var schoolAdminClient = CreateAuthenticatedClient("SchoolAdmin");
        var saResp = await schoolAdminClient.GetAsync("/observations");
        Assert.Equal(HttpStatusCode.OK, saResp.StatusCode);
        var saHtml = WebUtility.HtmlDecode(await saResp.Content.ReadAsStringAsync());
        Assert.Contains("Awaiting Release", saHtml);
        Assert.DoesNotContain("Release to Teacher", saHtml);
    }

    [Fact]
    public async Task NotFoundObservation_ReturnsFriendly404WithLayoutAndZeroDisclosure()
    {
        using var client = CreateAuthenticatedClient("Teacher");
        var missingId = Guid.Parse("ffffffff-ffff-ffff-ffff-ffffffffffff");
        var resp = await client.GetAsync($"/observations/{missingId}");

        Assert.Equal(HttpStatusCode.NotFound, resp.StatusCode);
        var html = WebUtility.HtmlDecode(await resp.Content.ReadAsStringAsync());
        Assert.Contains("Observation Not Available", html);
        Assert.Contains("This observation could not be found, or you do not have permission to view it.", html);
        Assert.Contains("Back to My Observations", html);
        Assert.DoesNotContain("Ayesha Malik", html);
        Assert.DoesNotContain(missingId.ToString(), html);
    }
}
