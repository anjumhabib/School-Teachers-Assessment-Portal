using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using EduScope.Contracts.Academic;
using EduScope.Contracts.Auth;
using EduScope.Contracts.Common;
using EduScope.Contracts.Packages;
using EduScope.Contracts.Reports;
using EduScope.Contracts.Staff;
using EduScope.Contracts.Students;
using EduScope.Contracts.Subscriptions;
using EduScope.Contracts.Tasks;
using EduScope.Contracts.Dashboard;
using EduScope.Contracts.TeacherForms;
using EduScope.Contracts.Templates;
using EduScope.Contracts.Tenancy;
using EduScope.Domain.Enums;
using EduScope.Web.Services;
using EduScope.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Xunit;

namespace EduScope.IntegrationTests;

[Collection(EduScopeTestCollection.Name)]
public class MvcRoutingIntegrationTests : IClassFixture<EduScopeWebTestFactory>
{
    private readonly HttpClient _client;

    public MvcRoutingIntegrationTests(EduScopeWebTestFactory factory)
    {
        _client = factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services =>
            {
                // Register stub API client for deterministic Web testing
                services.AddScoped<IEduScopeApiClient, StubEduScopeApiClient>();

                // Bypass antiforgery validation in integration tests
                services.AddSingleton<Microsoft.AspNetCore.Antiforgery.IAntiforgery, TestAntiforgery>();

                // Configure authenticated test scheme
                services.AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme = "TestScheme";
                    options.DefaultChallengeScheme = "TestScheme";
                })
                .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>("TestScheme", options => { });
            });
        }).CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });
    }

    private class TestAuthHandler : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        public TestAuthHandler(IOptionsMonitor<AuthenticationSchemeOptions> options,
            ILoggerFactory logger, UrlEncoder encoder)
            : base(options, logger, encoder) { }

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var claims = new[]
            {
                new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
                new Claim(ClaimTypes.Name, "Nadia Siddiqui"),
                new Claim(ClaimTypes.Role, "Principal"),
                new Claim("tenant_name", "Greenfield Public School"),
                new Claim("branch_name", "Main Campus")
            };
            var identity = new ClaimsIdentity(claims, "TestScheme");
            var principal = new ClaimsPrincipal(identity);
            var ticket = new AuthenticationTicket(principal, "TestScheme");

            return Task.FromResult(AuthenticateResult.Success(ticket));
        }
    }

    private class TestAntiforgery : Microsoft.AspNetCore.Antiforgery.IAntiforgery
    {
        public Microsoft.AspNetCore.Antiforgery.AntiforgeryTokenSet GetAndStoreTokens(Microsoft.AspNetCore.Http.HttpContext httpContext) =>
            new("test-cookie", "test-request", "test-field", "test-header");

        public Microsoft.AspNetCore.Antiforgery.AntiforgeryTokenSet GetTokens(Microsoft.AspNetCore.Http.HttpContext httpContext) =>
            new("test-cookie", "test-request", "test-field", "test-header");

        public Task<bool> IsRequestValidAsync(Microsoft.AspNetCore.Http.HttpContext httpContext) =>
            Task.FromResult(true);

        public void SetCookieTokenAndHeader(Microsoft.AspNetCore.Http.HttpContext httpContext) { }

        public Task ValidateRequestAsync(Microsoft.AspNetCore.Http.HttpContext httpContext) =>
            Task.CompletedTask;
    }

    [Fact]
    public async Task RootUrl_RedirectsToDashboard()
    {
        var response = await _client.GetAsync("/");

        Assert.True(
            response.StatusCode == HttpStatusCode.Redirect ||
            response.StatusCode == HttpStatusCode.MovedPermanently ||
            response.StatusCode == HttpStatusCode.RedirectMethod);

        Assert.Equal("/dashboard", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task DashboardRoute_Returns200AndRendersOverview()
    {
        var response = await _client.GetAsync("/dashboard");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("Academic Quality Hub", html);
        Assert.Contains("Submitted for Review", html);
        Assert.Contains("Classroom Observation", html);
        Assert.Contains("/tasks/T-1001", html);
    }

    [Fact]
    public async Task TasksRoute_Returns200AndRendersTaskList()
    {
        var response = await _client.GetAsync("/tasks");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("My Execution &amp; Tasks", html);
        Assert.Contains("T-1001", html);
        Assert.Contains("Classroom Observation", html);
        Assert.Contains("/tasks/T-1001", html);
    }

    [Fact]
    public async Task TaskDetailsRoute_WithValidTask_Returns200AndRendersTaskDetails()
    {
        var response = await _client.GetAsync("/tasks/T-1001");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("T-1001", html);
        Assert.Contains("Classroom Observation", html);
        Assert.Contains("Ayesha Malik", html);
        Assert.Contains("Sana Fatima", html);
        Assert.Contains("Greenfield Public School", html);
        Assert.Contains("Evaluation Criteria &amp; Rubric", html);
        Assert.Contains("Lesson Plan Alignment", html);
        Assert.Contains("← Back to My Tasks", html);
    }

    [Fact]
    public async Task TaskDetailsRoute_WithInvalidTask_Returns404NotFoundView()
    {
        var response = await _client.GetAsync("/tasks/NONEXISTENT-999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("Record or Page Not Found", html);
        Assert.Contains("Return to Dashboard", html);
    }

    [Theory]
    [InlineData("/calendar")]
    [InlineData("/assessments")]
    [InlineData("/teacher-forms")]
    [InlineData("/observations")]
    [InlineData("/academic")]
    [InlineData("/students")]
    [InlineData("/staff")]
    [InlineData("/directory")]
    [InlineData("/templates")]
    [InlineData("/assignments")]
    [InlineData("/reviews")]
    [InlineData("/corrective-actions")]
    [InlineData("/actions")]
    [InlineData("/reports")]
    [InlineData("/analytics")]
    [InlineData("/insights")]
    [InlineData("/notifications")]
    [InlineData("/settings")]
    [InlineData("/audit")]
    [InlineData("/tenants")]
    [InlineData("/platform/tenants")]
    public async Task AllMajorModuleRoutes_Return200Success(string route)
    {
        var response = await _client.GetAsync(route);

        Assert.True(
            response.StatusCode == HttpStatusCode.OK,
            $"Expected route '{route}' to return 200 OK but returned {response.StatusCode}");

        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("sidebar", html);
        Assert.Contains("EduScope", html);
    }

    [Fact]
    public async Task Academic_CreateSession_MvcForm_WhenCheckboxChecked_BindsIsCurrentTrue()
    {
        StubEduScopeApiClient.LastCreateSessionRequest = null;

        var formData = new Dictionary<string, string>
        {
            ["Name"] = "2027–2028",
            ["Code"] = "SESS-2728",
            ["StartDate"] = "2027-08-01",
            ["EndDate"] = "2028-06-30",
            ["IsCurrent"] = "true"
        };

        var response = await _client.PostAsync("/academic/sessions", new FormUrlEncodedContent(formData));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.NotNull(StubEduScopeApiClient.LastCreateSessionRequest);
        Assert.True(StubEduScopeApiClient.LastCreateSessionRequest.IsCurrent, "Checked checkbox must bind IsCurrent = true.");
    }

    [Fact]
    public async Task Academic_CreateSession_MvcForm_WhenCheckboxUnchecked_BindsIsCurrentFalse()
    {
        StubEduScopeApiClient.LastCreateSessionRequest = null;

        // Browser sends NO IsCurrent field when checkbox is unchecked
        var formData = new Dictionary<string, string>
        {
            ["Name"] = "2028–2029",
            ["Code"] = "SESS-2829",
            ["StartDate"] = "2028-08-01",
            ["EndDate"] = "2029-06-30"
        };

        var response = await _client.PostAsync("/academic/sessions", new FormUrlEncodedContent(formData));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.NotNull(StubEduScopeApiClient.LastCreateSessionRequest);
        Assert.False(StubEduScopeApiClient.LastCreateSessionRequest.IsCurrent, "Unchecked checkbox must bind IsCurrent = false.");
    }

    [Fact]
    public async Task Academic_CreateSession_MvcForm_WhenDuplicateFalseAndTrueSubmitted_BindsIsCurrentTrue()
    {
        StubEduScopeApiClient.LastCreateSessionRequest = null;

        // Simulates presence of both a hidden input and checked checkbox in form submission
        var formEntries = new List<KeyValuePair<string, string>>
        {
            new("Name", "2029–2030"),
            new("Code", "SESS-2930"),
            new("StartDate", "2029-08-01"),
            new("EndDate", "2030-06-30"),
            new("IsCurrent", "false"),
            new("IsCurrent", "true")
        };

        var response = await _client.PostAsync("/academic/sessions", new FormUrlEncodedContent(formEntries));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.NotNull(StubEduScopeApiClient.LastCreateSessionRequest);
        Assert.True(StubEduScopeApiClient.LastCreateSessionRequest.IsCurrent, "Duplicate form entries with true must reliably bind IsCurrent = true.");
    }

    [Fact]
    public async Task TemplatesRoute_Returns200AndRendersTemplateList()
    {
        var response = await _client.GetAsync("/templates");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("Assessment Template Builder", html);
        Assert.Contains("TMP-101", html);
        Assert.Contains("Classroom Observation Rubric", html);
    }

    [Fact]
    public async Task TeacherFormsRoute_Returns200AndRendersFormsList()
    {
        var response = await _client.GetAsync("/teacher-forms");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("Teacher Forms", html);
        Assert.Contains("Weekly Syllabus Progress Tracking", html);
        Assert.Contains("Ayesha Malik", html);
    }

    private class StubEduScopeApiClient : IEduScopeApiClient
    {
        public Task<IReadOnlyList<TaskDto>> GetTasksAsync(CancellationToken cancellationToken = default)
        {
            var criteria = new List<TaskCriterionDto>
            {
                new("C1", "Lesson Plan Alignment", null, "YesNo", "Direct", 1, 1, true, 1, "Yes"),
                new("C2", "Instructional Delivery", null, "Rating", "Direct", 5, 2, true, 2, "4")
            };

            var tasks = new List<TaskDto>
            {
                new("guid-1", "T-1001", "Classroom Observation", "TMP-101", "Classroom Observation Rubric", 1,
                    "Sana Fatima", "Ayesha Malik", "Teacher", "Grade 7-A", "English",
                    DateTime.UtcNow, DateTime.UtcNow.AddDays(1), "InProgress", 85.0m, "Teacher is engaging",
                    "Greenfield Public School", "Main Campus", criteria),
                new("guid-2", "T-1002", "Student Notebook Inspection", "TMP-102", "Notebook Rubric", 1,
                    "Sana Fatima", "Ali Raza", "Student", "Grade 7-A", "English",
                    DateTime.UtcNow, DateTime.UtcNow.AddDays(2), "Scheduled", null, null,
                    "Greenfield Public School", "Main Campus", criteria)
            };

            return Task.FromResult<IReadOnlyList<TaskDto>>(tasks);
        }

        public Task<TaskDto?> GetTaskByIdAsync(string id, CancellationToken cancellationToken = default)
        {
            if (id == "T-1001" || id == "guid-1")
            {
                var criteria = new List<TaskCriterionDto>
                {
                    new("C1", "Lesson Plan Alignment", null, "YesNo", "Direct", 1, 1, true, 1, "Yes"),
                    new("C2", "Instructional Delivery", null, "Rating", "Direct", 5, 2, true, 2, "4")
                };

                return Task.FromResult<TaskDto?>(new TaskDto(
                    "guid-1", "T-1001", "Classroom Observation", "TMP-101", "Classroom Observation Rubric", 1,
                    "Sana Fatima", "Ayesha Malik", "Teacher", "Grade 7-A", "English",
                    DateTime.UtcNow, DateTime.UtcNow.AddDays(1), "InProgress", 85.0m, "Teacher is engaging",
                    "Greenfield Public School", "Main Campus", criteria
                ));
            }

            return Task.FromResult<TaskDto?>(null);
        }

        public Task<ApiResponse<LoginResponse>?> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default) =>
            Task.FromResult<ApiResponse<LoginResponse>?>(ApiResponse<LoginResponse>.Ok(new LoginResponse("token", "refresh", DateTime.UtcNow.AddHours(2),
                new UserProfileDto(Guid.NewGuid(), "nadia@greenfield.edu.pk", "Nadia Siddiqui", "Principal", Guid.NewGuid(), "Greenfield", Guid.NewGuid(), "School", Guid.NewGuid(), "Branch", false, Array.Empty<string>()))));

        public Task<IReadOnlyList<OrganizationDto>> GetOrganizationsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<OrganizationDto>>(Array.Empty<OrganizationDto>());

        public Task<OrganizationDetailDto?> GetOrganizationByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<OrganizationDetailDto?>(null);

        public Task<ApiResponse<OrganizationDto>?> CreateOrganizationAsync(CreateOrganizationRequest request, CancellationToken cancellationToken = default) =>
            Task.FromResult<ApiResponse<OrganizationDto>?>(null);

        public Task<bool> UpdateTenantStatusAsync(Guid id, UpdateTenantStatusRequest request, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task<TenantUsageDto?> GetTenantUsageAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<TenantUsageDto?>(null);

        public Task<IReadOnlyList<SchoolDto>> GetSchoolsAsync(Guid? tenantId = null, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<SchoolDto>>(Array.Empty<SchoolDto>());

        public Task<SchoolDto?> GetSchoolByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<SchoolDto?>(null);

        public Task<ApiResponse<SchoolDto>?> CreateSchoolAsync(CreateSchoolRequest request, CancellationToken cancellationToken = default) =>
            Task.FromResult<ApiResponse<SchoolDto>?>(null);

        public Task<IReadOnlyList<BranchDto>> GetBranchesAsync(Guid? schoolId = null, Guid? tenantId = null, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<BranchDto>>(Array.Empty<BranchDto>());

        public Task<ApiResponse<BranchDto>?> CreateBranchAsync(CreateBranchRequest request, CancellationToken cancellationToken = default) =>
            Task.FromResult<ApiResponse<BranchDto>?>(null);

        public Task<IReadOnlyList<PackageDto>> GetPackagesAsync(bool includeInactive = false, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<PackageDto>>(Array.Empty<PackageDto>());

        public Task<PackageDto?> GetPackageByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<PackageDto?>(null);

        public Task<ApiResponse<PackageDto>?> CreatePackageAsync(CreatePackageRequest request, CancellationToken cancellationToken = default) =>
            Task.FromResult<ApiResponse<PackageDto>?>(null);

        public Task<bool> PublishPackageVersionAsync(Guid packageId, Guid versionId, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task<IReadOnlyList<SubscriptionDto>> GetSubscriptionsAsync(Guid? tenantId = null, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<SubscriptionDto>>(Array.Empty<SubscriptionDto>());

        public Task<SubscriptionDto?> GetActiveSubscriptionAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<SubscriptionDto?>(null);

        public Task<ApiResponse<SubscriptionDto>?> AssignSubscriptionAsync(AssignSubscriptionRequest request, CancellationToken cancellationToken = default) =>
            Task.FromResult<ApiResponse<SubscriptionDto>?>(null);

        public Task<bool> UpdateSubscriptionStatusAsync(Guid id, UpdateSubscriptionStatusRequest request, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        // Phase 3 Stubs
        public static CreateAcademicSessionRequest? LastCreateSessionRequest { get; set; }
        public Task<AcademicStructureSummaryDto?> GetAcademicSummaryAsync(Guid? branchId = null, CancellationToken cancellationToken = default) => Task.FromResult<AcademicStructureSummaryDto?>(new AcademicStructureSummaryDto());
        public Task<IReadOnlyList<AcademicSessionDto>> GetAcademicSessionsAsync(Guid? branchId = null, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<AcademicSessionDto>>(new List<AcademicSessionDto>());
        public Task<AcademicSessionDto?> GetAcademicSessionByIdAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult<AcademicSessionDto?>(null);
        public Task<ApiResponse<AcademicSessionDto>?> CreateAcademicSessionAsync(CreateAcademicSessionRequest request, CancellationToken cancellationToken = default)
        {
            LastCreateSessionRequest = request;
            return Task.FromResult<ApiResponse<AcademicSessionDto>?>(ApiResponse<AcademicSessionDto>.Ok(new AcademicSessionDto
            {
                Id = Guid.NewGuid(),
                Name = request.Name,
                IsCurrent = request.IsCurrent
            }));
        }
        public Task<ApiResponse<AcademicSessionDto>?> UpdateAcademicSessionAsync(Guid id, UpdateAcademicSessionRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<AcademicSessionDto>?>(null);
        public Task<bool> SetCurrentAcademicSessionAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task<IReadOnlyList<GradeClassDto>> GetGradesAsync(Guid? branchId = null, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<GradeClassDto>>(new List<GradeClassDto>());
        public Task<ApiResponse<GradeClassDto>?> CreateGradeAsync(CreateGradeRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<GradeClassDto>?>(null);
        public Task<IReadOnlyList<ClassSectionDto>> GetSectionsAsync(Guid? gradeId = null, Guid? branchId = null, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<ClassSectionDto>>(new List<ClassSectionDto>());
        public Task<ApiResponse<ClassSectionDto>?> CreateSectionAsync(CreateSectionRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<ClassSectionDto>?>(null);
        public Task<IReadOnlyList<SubjectDto>> GetSubjectsAsync(Guid? branchId = null, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<SubjectDto>>(new List<SubjectDto>());
        public Task<ApiResponse<SubjectDto>?> CreateSubjectAsync(CreateSubjectRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<SubjectDto>?>(null);
        public Task<IReadOnlyList<TeacherSubjectMappingDto>> GetTeacherSubjectMappingsAsync(Guid? sessionId = null, Guid? sectionId = null, Guid? teacherId = null, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<TeacherSubjectMappingDto>>(new List<TeacherSubjectMappingDto>());
        public Task<ApiResponse<TeacherSubjectMappingDto>?> CreateTeacherSubjectMappingAsync(CreateTeacherSubjectMappingRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<TeacherSubjectMappingDto>?>(null);
        public Task<bool> DeleteTeacherSubjectMappingAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult(true);

        public Task<IReadOnlyList<StaffDto>> GetStaffListAsync(Guid? branchId = null, string? role = null, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<StaffDto>>(new List<StaffDto>());
        public Task<StaffDto?> GetStaffByIdAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult<StaffDto?>(null);
        public Task<ApiResponse<StaffDto>?> CreateStaffAsync(CreateStaffRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<StaffDto>?>(null);
        public Task<ApiResponse<StaffDto>?> UpdateStaffAsync(Guid userId, UpdateStaffRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<StaffDto>?>(null);
        public Task<ApiResponse<StaffDto>?> ActivateStaffAsync(Guid userId, StaffStatusChangeRequest? request = null, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<StaffDto>?>(null);
        public Task<ApiResponse<StaffDto>?> DeactivateStaffAsync(Guid userId, StaffStatusChangeRequest? request = null, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<StaffDto>?>(null);
        public Task<ApiResponse<AdminPasswordResetLinkResponse>?> RequestPasswordResetAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<AdminPasswordResetLinkResponse>?>(null);
        public Task<ApiResponse<object>?> AdminResetPasswordAsync(Guid userId, AdminSetPasswordRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<object>?>(null);
        public Task<ApiResponse<object>?> CompletePasswordResetAsync(Contracts.Auth.CompletePasswordResetRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<object>?>(null);
        public Task<IReadOnlyList<UserScopeGrantDto>> GetScopeGrantsAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<UserScopeGrantDto>>(new List<UserScopeGrantDto>());
        public Task<ApiResponse<UserScopeGrantDto>?> CreateScopeGrantAsync(Guid userId, CreateScopeGrantRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<UserScopeGrantDto>?>(null);
        public Task<bool> RevokeScopeGrantAsync(Guid grantId, CancellationToken cancellationToken = default) => Task.FromResult(true);

        public Task<IReadOnlyList<StudentDto>> GetStudentsAsync(Guid? branchId = null, Guid? sectionId = null, string? search = null, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<StudentDto>>(new List<StudentDto>());
        public Task<StudentDto?> GetStudentByIdAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult<StudentDto?>(null);
        public Task<ApiResponse<StudentDto>?> CreateStudentAsync(CreateStudentRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<StudentDto>?>(null);
        public Task<ApiResponse<StudentDto>?> UpdateStudentAsync(Guid id, UpdateStudentRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<StudentDto>?>(null);
        public Task<IReadOnlyList<StudentEnrollmentDto>> GetStudentEnrollmentsAsync(Guid studentId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<StudentEnrollmentDto>>(new List<StudentEnrollmentDto>());
        public Task<ApiResponse<StudentEnrollmentDto>?> EnrollStudentAsync(Guid studentId, EnrollStudentRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<StudentEnrollmentDto>?>(null);
        public Task<ApiResponse<StudentEnrollmentDto>?> TransferStudentSectionAsync(Guid studentId, Guid enrollmentId, TransferSectionRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<StudentEnrollmentDto>?>(null);
        public Task<ApiResponse<StudentEnrollmentDto>?> WithdrawStudentAsync(Guid studentId, Guid enrollmentId, WithdrawStudentRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<StudentEnrollmentDto>?>(null);
        public Task<ClassSectionRosterDto?> GetSectionRosterAsync(Guid sectionId, Guid? sessionId = null, CancellationToken cancellationToken = default) => Task.FromResult<ClassSectionRosterDto?>(null);

        public Task<CoordinatorScopeSummaryDto?> GetCoordinatorScopeSummaryAsync(Guid userId, Guid? branchId = null, CancellationToken cancellationToken = default) => Task.FromResult<CoordinatorScopeSummaryDto?>(null);
        public Task<CoordinatorScopeSummaryDto?> GetMyCoordinatorScopeAsync(Guid? branchId = null, CancellationToken cancellationToken = default) => Task.FromResult<CoordinatorScopeSummaryDto?>(null);

        // Phase 4 Templates & Criteria
        public Task<IReadOnlyList<AssessmentTemplateDto>> GetTemplatesAsync(Guid? schoolId = null, Guid? branchId = null, TemplateType? type = null, CancellationToken cancellationToken = default)
        {
            var list = new List<AssessmentTemplateDto>
            {
                new()
                {
                    Id = Guid.Parse("33333333-3333-3333-3333-333333333331"),
                    Code = "TMP-101",
                    Name = "Classroom Observation Rubric",
                    Category = "Pedagogical",
                    TargetType = AssessmentTargetType.Teacher,
                    TemplateType = TemplateType.Assessment,
                    IsActive = true,
                    LatestVersionNumber = 1,
                    LatestVersionStatus = TemplateStatus.Published,
                    CriteriaCount = 12
                }
            };
            return Task.FromResult<IReadOnlyList<AssessmentTemplateDto>>(list);
        }

        public Task<AssessmentTemplateDto?> GetTemplateByIdAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult<AssessmentTemplateDto?>(null);
        public Task<ApiResponse<AssessmentTemplateDto>?> CreateTemplateAsync(CreateTemplateRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<AssessmentTemplateDto>?>(null);
        public Task<ApiResponse<AssessmentTemplateDto>?> UpdateTemplateAsync(Guid id, UpdateTemplateRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<AssessmentTemplateDto>?>(null);
        public Task<bool> ArchiveTemplateAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task<IReadOnlyList<TemplateVersionDto>> GetTemplateVersionsAsync(Guid templateId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<TemplateVersionDto>>(new List<TemplateVersionDto>());
        public Task<TemplateVersionDto?> GetTemplateVersionDetailsAsync(Guid templateId, Guid versionId, CancellationToken cancellationToken = default) => Task.FromResult<TemplateVersionDto?>(null);
        public Task<TemplateVersionDto?> GetPublishedTemplateVersionAsync(Guid templateId, CancellationToken cancellationToken = default) => Task.FromResult<TemplateVersionDto?>(null);
        public Task<ApiResponse<TemplateVersionDto>?> PublishTemplateVersionAsync(Guid templateId, Guid versionId, PublishTemplateVersionRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<TemplateVersionDto>?>(null);
        public Task<ApiResponse<TemplateVersionDto>?> CreateNewTemplateVersionAsync(Guid templateId, CreateNewVersionRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<TemplateVersionDto>?>(null);
        public Task<ApiResponse<TemplateCriterionDto>?> AddCriterionAsync(Guid templateId, Guid versionId, CreateCriterionRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<TemplateCriterionDto>?>(null);
        public Task<ApiResponse<TemplateCriterionDto>?> UpdateCriterionAsync(Guid templateId, Guid versionId, Guid criterionId, UpdateCriterionRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<TemplateCriterionDto>?>(null);
        public Task<bool> DeleteCriterionAsync(Guid templateId, Guid versionId, Guid criterionId, CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task<bool> MoveCriterionAsync(Guid templateId, Guid versionId, Guid criterionId, MoveCriterionRequest request, CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task<ScoreCalculationPreviewResponse?> PreviewCalculateScoreAsync(ScoreCalculationPreviewRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ScoreCalculationPreviewResponse?>(null);

        // Phase 4 Teacher Forms
        public Task<IReadOnlyList<TeacherFormDto>> GetTeacherFormsAsync(Guid? branchId = null, Guid? teacherUserId = null, string? status = null, CancellationToken cancellationToken = default)
        {
            var list = new List<TeacherFormDto>
            {
                new()
                {
                    Id = Guid.Parse("44444444-4444-4444-4444-444444444441"),
                    Title = "Weekly Syllabus Progress Tracking",
                    TemplateCode = "TMP-103",
                    TemplateName = "Weekly Syllabus Progress Form",
                    TeacherName = "Ayesha Malik",
                    GradeName = "Grade 7-A",
                    SubjectName = "English",
                    Status = "Draft",
                    FormDate = DateTime.UtcNow
                }
            };
            return Task.FromResult<IReadOnlyList<TeacherFormDto>>(list);
        }
        public Task<TeacherFormDto?> GetTeacherFormByIdAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult<TeacherFormDto?>(null);
        public Task<ApiResponse<TeacherFormDto>?> AssignTeacherFormAsync(AssignTeacherFormRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<TeacherFormDto>?>(null);
        public Task<ApiResponse<TeacherFormDto>?> SaveTeacherFormDraftAsync(Guid id, SaveTeacherFormDraftRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<TeacherFormDto>?>(null);
        public Task<ApiResponse<TeacherFormDto>?> SubmitTeacherFormAsync(Guid id, SubmitTeacherFormRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<TeacherFormDto>?>(null);
        public Task<ApiResponse<TeacherFormDto>?> ReviewTeacherFormAsync(Guid id, string? reviewRemarks = null, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<TeacherFormDto>?>(null);

        // Phase 5 Tasks & Details
        public Task<IReadOnlyList<TaskDto>> GetTasksFilteredAsync(string? tab = null, Guid? branchId = null, Guid? assigneeUserId = null, CancellationToken cancellationToken = default) => GetTasksAsync(cancellationToken);
        public async Task<TaskDetailDto?> GetTaskDetailsAsync(string id, CancellationToken cancellationToken = default)
        {
            var task = await GetTaskByIdAsync(id, cancellationToken);
            if (task == null) return null;
            return new TaskDetailDto(task, new List<AssessmentInstanceDto>(), task.Criteria.ToList());
        }
        public Task<StudentBatchRosterDto?> GetTaskTargetsAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult<StudentBatchRosterDto?>(null);

        // Phase 5 Assignments
        public Task<IReadOnlyList<AssignmentPlanDto>> GetAssignmentPlansAsync(AssignmentPlanFilter? filter = null, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<AssignmentPlanDto>>(new List<AssignmentPlanDto>());
        public Task<AssignmentPlanDto?> GetAssignmentPlanByIdAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult<AssignmentPlanDto?>(null);
        public Task<ApiResponse<AssignmentPlanDto>?> CreateAssignmentPlanAsync(CreateAssignmentPlanRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<AssignmentPlanDto>?>(null);
        public Task<ApiResponse<AssignmentPlanDto>?> UpdateAssignmentPlanAsync(Guid id, UpdateAssignmentPlanRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<AssignmentPlanDto>?>(null);
        public Task<ApiResponse<AssignmentPlanDto>?> PauseAssignmentPlanAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<AssignmentPlanDto>?>(null);
        public Task<ApiResponse<AssignmentPlanDto>?> ResumeAssignmentPlanAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<AssignmentPlanDto>?>(null);
        public Task<ApiResponse<AssignmentPlanDto>?> ReassignCoordinatorAsync(Guid id, ReassignCoordinatorRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<AssignmentPlanDto>?>(null);
        public Task<ApiResponse<AssignmentPlanDto>?> CloseAssignmentPlanAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<AssignmentPlanDto>?>(null);
        public Task<ApiResponse<GenerateDueOccurrencesResult>?> GenerateDueOccurrencesAsync(GenerateDueOccurrencesRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<GenerateDueOccurrencesResult>?>(null);
        public Task<IReadOnlyList<ScheduleEventDto>> GetPlannerScheduleAsync(DateTime? start = null, DateTime? end = null, Guid? branchId = null, Guid? assigneeId = null, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<ScheduleEventDto>>(new List<ScheduleEventDto>());

        // Phase 5 Assessment Execution
        public Task<IReadOnlyList<AssessmentInstanceDto>> GetAssessmentsAsync(string? status = null, Guid? branchId = null, Guid? evaluatorUserId = null, string? targetType = null, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<AssessmentInstanceDto>>(new List<AssessmentInstanceDto>());
        public Task<AssessmentInstanceDto?> GetAssessmentByIdAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult<AssessmentInstanceDto?>(null);
        public Task<ApiResponse<AssessmentInstanceDto>?> SaveAssessmentDraftAsync(Guid id, SaveAssessmentDraftRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<AssessmentInstanceDto>?>(null);
        public Task<ApiResponse<AssessmentInstanceDto>?> SubmitAssessmentAsync(Guid id, SubmitAssessmentRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<AssessmentInstanceDto>?>(null);
        public Task<ApiResponse<int>?> BatchSaveDraftAsync(BatchSaveDraftRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<int>?>(null);
        public Task<ApiResponse<int>?> BatchSubmitAsync(BatchSubmitRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<int>?>(null);

        // Phase 5 Reviews
        public Task<IReadOnlyList<PendingReviewDto>> GetPendingReviewsAsync(ReviewFilter? filter = null, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<PendingReviewDto>>(new List<PendingReviewDto>());
        public Task<ApiResponse<AssessmentInstanceDto>?> ApproveAssessmentAsync(Guid id, ApproveAssessmentRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<AssessmentInstanceDto>?>(null);
        public Task<ApiResponse<AssessmentInstanceDto>?> ReturnAssessmentAsync(Guid id, ReturnAssessmentRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<AssessmentInstanceDto>?>(null);

        public Task<DashboardSummaryDto?> GetDashboardSummaryAsync(CancellationToken cancellationToken = default)
        {
            var activeTasks = new List<DashboardTaskItemDto>
            {
                new("guid-1", "T-1001", "Classroom Observation", "Ayesha Malik", "Teacher", "Grade 7-A", "English",
                    DateTime.UtcNow, "InProgress", true, false, "Normal")
            };

            var summary = new DashboardSummaryDto(
                "Principal",
                "Nadia Siddiqui",
                "Greenfield Public School",
                "Main Campus",
                null,
                new PrincipalDashboardMetricsDto(3, 1, 8, 5),
                activeTasks,
                new List<DashboardActivityItemDto>()
            );

            return Task.FromResult<DashboardSummaryDto?>(summary);
        }

        public Task<ApiResponse<ReportFilterMetadataDto>?> GetReportFilterMetadataAsync(CancellationToken cancellationToken = default)
        {
            return Task.FromResult<ApiResponse<ReportFilterMetadataDto>?>(ApiResponse<ReportFilterMetadataDto>.Ok(new ReportFilterMetadataDto
            {
                DefaultReportKey = ReportTypes.AssessmentSummary,
                DefaultDateFrom = new DateTime(2026, 12, 1),
                DefaultDateTo = new DateTime(2026, 12, 8),
                AvailableReports = new List<ReportDefinitionDto>
                {
                    new() { Key = ReportTypes.AssessmentSummary, Title = "Assessment Summary", Description = "Summary." }
                }
            }));
        }

        public Task<ApiResponse<SchoolAssessmentSummaryReportDto>?> GetAssessmentSummaryReportAsync(ReportFilterRequest filter, CancellationToken cancellationToken = default)
        {
            return Task.FromResult<ApiResponse<SchoolAssessmentSummaryReportDto>?>(ApiResponse<SchoolAssessmentSummaryReportDto>.Ok(new SchoolAssessmentSummaryReportDto()));
        }
    }
}
