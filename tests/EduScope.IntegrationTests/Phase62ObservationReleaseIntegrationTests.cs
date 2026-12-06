using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using EduScope.Application.Common.Helpers;
using EduScope.Contracts.Academic;
using EduScope.Contracts.Auth;
using EduScope.Contracts.Common;
using EduScope.Contracts.Observations;
using EduScope.Contracts.Staff;
using EduScope.Contracts.Students;
using EduScope.Contracts.Tasks;
using EduScope.Contracts.Templates;
using EduScope.Contracts.Tenancy;
using EduScope.Domain.Entities.Identity;
using EduScope.Domain.Enums;
using EduScope.Infrastructure.Identity;
using EduScope.Infrastructure.Persistence;
using EduScope.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EduScope.IntegrationTests;

[Collection(EduScopeTestCollection.Name)]
public class Phase62ObservationReleaseIntegrationTests : IClassFixture<EduScopeApiTestFactory>
{
    private readonly EduScopeApiTestFactory _factory;
    private readonly HttpClient _client;

    public Phase62ObservationReleaseIntegrationTests(EduScopeApiTestFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    private async Task<string> GetTokenAsync(string email, string password = "Password123!")
    {
        var response = await _client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, password));
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<LoginResponse>>();
        return body!.Data!.Token;
    }

    private Task<string> GetPrincipalTokenAsync() => GetTokenAsync("nadia@greenfield.edu.pk");
    private Task<string> GetSeniorCoordinatorTokenAsync() => GetTokenAsync("farah@greenfield.edu.pk");
    private Task<string> GetHodTokenAsync() => GetTokenAsync("kamran@greenfield.edu.pk");
    private Task<string> GetCoordinatorTokenAsync() => GetTokenAsync("sana@greenfield.edu.pk");
    private Task<string> GetTeacherTokenAsync() => GetTokenAsync("ayesha@greenfield.edu.pk");
    private Task<string> GetOtherTenantCoordTokenAsync() => GetTokenAsync("coordinator@beacon.edu.pk");

    private async Task<T> SendGetAsync<T>(string url, string token)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var resp = await _client.SendAsync(req);
        resp.EnsureSuccessStatusCode();
        var body = await resp.Content.ReadFromJsonAsync<ApiResponse<T>>();
        return body!.Data!;
    }

    private async Task<HttpResponseMessage> SendGetRawAsync(string url, string token)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await _client.SendAsync(req);
    }

    private async Task<HttpResponseMessage> SendPostAsync(string url, string token, object? payload = null)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (payload != null)
            req.Content = JsonContent.Create(payload);
        return await _client.SendAsync(req);
    }

    private async Task<HttpResponseMessage> SendPutAsync(string url, string token, object payload)
    {
        using var req = new HttpRequestMessage(HttpMethod.Put, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        req.Content = JsonContent.Create(payload);
        return await _client.SendAsync(req);
    }

    private async Task SetSchoolPoliciesAsync(string principalToken, string approvalMode, string releaseMode)
    {
        var schools = await SendGetAsync<List<SchoolDto>>("/api/v1/schools", principalToken);
        var school = schools.First();

        var appResp = await SendPutAsync($"/api/v1/schools/{school.Id}/approval-policy", principalToken, new UpdateSchoolApprovalPolicyRequest(approvalMode));
        appResp.EnsureSuccessStatusCode();

        var relResp = await SendPutAsync($"/api/v1/schools/{school.Id}/release-policy", principalToken, new UpdateSchoolReleasePolicyRequest(releaseMode));
        relResp.EnsureSuccessStatusCode();
    }

    private async Task<(Guid TemplateId, Guid CriterionId)> CreatePublishedTemplateAsync(
        string principalToken,
        AssessmentTargetType targetType,
        bool qualitativeOnly = false)
    {
        var code = $"P62-{Guid.NewGuid().ToString("N")[..5].ToUpper()}";
        var createResp = await SendPostAsync("/api/v1/assessment-templates", principalToken, new CreateTemplateRequest
        {
            Code = code,
            Name = qualitativeOnly ? $"Qualitative Obs {code}" : $"Observation Rubric {code}",
            Category = targetType == AssessmentTargetType.Student ? "Student" : "Teacher",
            TargetType = targetType,
            TemplateType = TemplateType.Assessment
        });
        createResp.EnsureSuccessStatusCode();
        var tpl = (await createResp.Content.ReadFromJsonAsync<ApiResponse<AssessmentTemplateDto>>())!.Data!;

        var versions = await SendGetAsync<List<TemplateVersionDto>>($"/api/v1/assessment-templates/{tpl.Id}/versions", principalToken);
        var verId = versions.First().Id;

        var critResp = await SendPostAsync($"/api/v1/assessment-templates/{tpl.Id}/versions/{verId}/criteria", principalToken, new CreateCriterionRequest
        {
            Code = "CR-1",
            Title = qualitativeOnly ? "Classroom Engagement Summary" : "Instructional Clarity",
            ResponseType = qualitativeOnly ? CriterionResponseType.RemarksOnly : CriterionResponseType.Rating1To5,
            ScoringMode = qualitativeOnly ? CriterionScoringMode.NoneGroup : CriterionScoringMode.Direct,
            MaxScore = qualitativeOnly ? 0 : 5,
            Weight = qualitativeOnly ? 0 : 1,
            IsRequired = !qualitativeOnly,
            DisplayOrder = 1
        });
        critResp.EnsureSuccessStatusCode();
        var crit = (await critResp.Content.ReadFromJsonAsync<ApiResponse<TemplateCriterionDto>>())!.Data!;

        var pubResp = await SendPostAsync($"/api/v1/assessment-templates/{tpl.Id}/versions/{verId}/publish", principalToken, new { });
        pubResp.EnsureSuccessStatusCode();

        return (tpl.Id, crit.Id);
    }

    private async Task<(Guid TaskId, Guid InstanceId, Guid CriterionId)> CreateAndSubmitTeacherObservationAsync(
        string principalToken,
        string coordToken,
        bool qualitativeOnly = false)
    {
        var (templateId, criterionId) = await CreatePublishedTemplateAsync(principalToken, AssessmentTargetType.Teacher, qualitativeOnly);
        var staff = await SendGetAsync<List<StaffDto>>("/api/v1/staff", principalToken);
        var coord = staff.First(s => s.Email == "sana@greenfield.edu.pk");
        var teacher = staff.First(s => s.Email == "ayesha@greenfield.edu.pk");
        var branches = await SendGetAsync<List<BranchDto>>("/api/v1/branches", principalToken);
        var branch = branches.First();

        var planReq = new CreateAssignmentPlanRequest
        {
            Title = $"Phase 6.2 Observation {Guid.NewGuid():N}"[..36],
            TemplateId = templateId,
            BranchId = branch.Id,
            AssigneeUserId = coord.UserId,
            TargetType = "Teacher",
            TargetTeacherUserId = teacher.UserId,
            ExecutionMode = "SingleTarget",
            Frequency = "OneTime",
            StartDate = SchoolDateTimeHelper.GetLocalToday(branch.TimeZoneId),
            DueDaysOffset = 2,
            GenerateImmediateOccurrence = true
        };

        var createResp = await SendPostAsync("/api/v1/assessment-assignments", principalToken, planReq);
        createResp.EnsureSuccessStatusCode();
        var plan = (await createResp.Content.ReadFromJsonAsync<ApiResponse<AssignmentPlanDto>>())!.Data!;

        var tasks = await SendGetAsync<List<TaskDto>>("/api/v1/tasks/my", coordToken);
        var task = tasks.First(t => t.AssignmentPlanId == plan.Id);
        var detail = await SendGetAsync<TaskDetailDto>($"/api/v1/tasks/{task.Id}/details", coordToken);
        var inst = detail.AssessmentInstances.First();

        var responses = new List<SaveResponseInput>
        {
            qualitativeOnly
                ? new SaveResponseInput { CriterionId = criterionId, StringValue = "Strong student participation", Remarks = "Observed group discussion" }
                : new SaveResponseInput { CriterionId = criterionId, NumericScore = 4, Remarks = "Clear lesson pacing" }
        };

        var submitResp = await SendPostAsync($"/api/v1/assessments/{inst.Id}/submit", coordToken, new SubmitAssessmentRequest
        {
            EvaluatorRemarks = "Well-structured lesson with active student participation.",
            Responses = responses
        });
        submitResp.EnsureSuccessStatusCode();

        return (Guid.Parse(task.Id), inst.Id, criterionId);
    }

    private async Task<string> EnsureTestUserAsync(
        string email,
        string fullName,
        Guid tenantId,
        Guid schoolId,
        Guid branchId,
        bool isPlatformAdmin = false,
        bool isActive = true,
        params SystemRole[] roles)
    {
        using var scope = _factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();

        var appUser = await userManager.FindByEmailAsync(email);
        if (appUser == null)
        {
            var domainUser = new User
            {
                Email = email,
                FullName = fullName,
                IsActive = isActive
            };
            db.DomainUsers.Add(domainUser);
            db.UserTenantMemberships.Add(new UserTenantMembership
            {
                UserId = domainUser.Id,
                TenantId = tenantId,
                PrimaryRole = roles[0],
                IsActive = isActive
            });
            await db.SaveChangesAsync();

            appUser = new ApplicationUser
            {
                Id = domainUser.Id,
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                FullName = fullName,
                CurrentTenantId = tenantId,
                CurrentSchoolId = schoolId,
                CurrentBranchId = branchId,
                IsPlatformAdmin = isPlatformAdmin,
                IsActive = isActive
            };
            var res = await userManager.CreateAsync(appUser, "Password123!");
            Assert.True(res.Succeeded, string.Join("; ", res.Errors.Select(e => e.Description)));

            foreach (var role in roles)
            {
                await userManager.AddToRoleAsync(appUser, role.ToString());
                db.UserScopeGrants.Add(new UserScopeGrant
                {
                    TenantId = tenantId,
                    SchoolId = schoolId,
                    BranchId = branchId,
                    UserId = domainUser.Id,
                    Role = role,
                    IsActive = true
                });
            }
            await db.SaveChangesAsync();
        }

        return email;
    }

    [Fact]
    public async Task ScenarioA_SingleTier_AutoRelease_AndTeacherAcknowledgement_PreservesScoresAndHistory()
    {
        var principalToken = await GetPrincipalTokenAsync();
        var coordToken = await GetCoordinatorTokenAsync();
        var teacherToken = await GetTeacherTokenAsync();

        await SetSchoolPoliciesAsync(principalToken, "SingleTier", "AutoOnApproval");
        var (_, instanceId, _) = await CreateAndSubmitTeacherObservationAsync(principalToken, coordToken);

        // Before approval: teacher cannot see observation
        var beforeList = await SendGetAsync<List<ObservationSummaryDto>>("/api/v1/observations", teacherToken);
        Assert.DoesNotContain(beforeList, o => o.AssessmentInstanceId == instanceId);
        var beforeDetailResp = await SendGetRawAsync($"/api/v1/observations/{instanceId}", teacherToken);
        Assert.Equal(HttpStatusCode.NotFound, beforeDetailResp.StatusCode);

        // Principal approves -> automatically released
        var approveResp = await SendPostAsync($"/api/v1/assessment-reviews/{instanceId}/approve", principalToken, new ApproveAssessmentRequest
        {
            Remarks = "Great instructional clarity."
        });
        approveResp.EnsureSuccessStatusCode();
        var approved = (await approveResp.Content.ReadFromJsonAsync<ApiResponse<AssessmentInstanceDto>>())!.Data!;
        Assert.Equal("Approved", approved.Status);
        var originalScore = approved.NormalizedPercentage;

        // Target teacher sees it
        var teacherList = await SendGetAsync<List<ObservationSummaryDto>>("/api/v1/observations", teacherToken);
        var summary = teacherList.FirstOrDefault(o => o.AssessmentInstanceId == instanceId);
        Assert.NotNull(summary);
        Assert.True(summary!.IsReleased);
        Assert.False(summary.IsAcknowledged);
        Assert.True(summary.CanAcknowledge);

        // Teacher reads detail and acknowledges with reflection
        var detail = await SendGetAsync<ObservationDetailDto>($"/api/v1/observations/{instanceId}", teacherToken);
        Assert.Equal("Approved", detail.Status);
        Assert.NotEmpty(detail.CriteriaTree);

        var ackResp = await SendPostAsync($"/api/v1/observations/{instanceId}/acknowledge", teacherToken, new AcknowledgeObservationRequest
        {
            ReflectionNotes = "Thank you. I will add more wait time after analytical questions."
        });
        ackResp.EnsureSuccessStatusCode();
        var ackDetail = (await ackResp.Content.ReadFromJsonAsync<ApiResponse<ObservationDetailDto>>())!.Data!;
        Assert.True(ackDetail.IsAcknowledged);
        Assert.NotNull(ackDetail.AcknowledgedAtUtc);
        Assert.Equal("Thank you. I will add more wait time after analytical questions.", ackDetail.TeacherReflectionNotes);
        Assert.False(ackDetail.CanAcknowledge);

        // Supervisor sees acknowledgement & reflection; scores and approval history remain unchanged
        var supList = await SendGetAsync<List<ObservationSummaryDto>>("/api/v1/observations/supervisory?status=acknowledged", principalToken);
        var supItem = supList.FirstOrDefault(o => o.AssessmentInstanceId == instanceId);
        Assert.NotNull(supItem);
        Assert.True(supItem!.IsAcknowledged);
        Assert.Equal("Thank you. I will add more wait time after analytical questions.", supItem.TeacherReflectionNotes);

        var supDetail = await SendGetAsync<ObservationDetailDto>($"/api/v1/observations/{instanceId}", principalToken);
        Assert.Equal(originalScore, supDetail.NormalizedPercentage);
        Assert.Single(supDetail.ApprovalHistory);
    }

    [Fact]
    public async Task ScenarioB_And_D_TwoTier_AutoRelease_AndReturnResubmission_StaysHiddenUntilFinalTier2Approval()
    {
        var principalToken = await GetPrincipalTokenAsync();
        var seniorToken = await GetSeniorCoordinatorTokenAsync();
        var coordToken = await GetCoordinatorTokenAsync();
        var teacherToken = await GetTeacherTokenAsync();

        await SetSchoolPoliciesAsync(principalToken, "TwoTier", "AutoOnApproval");
        try
        {
            var (taskId, instanceId, criterionId) = await CreateAndSubmitTeacherObservationAsync(principalToken, coordToken);

            // Tier 1 returns -> hidden from teacher
            var ret1 = await SendPostAsync($"/api/v1/assessment-reviews/{instanceId}/return", seniorToken, new ReturnAssessmentRequest
            {
                ReturnReason = "Add evidence note for criterion 1."
            });
            ret1.EnsureSuccessStatusCode();
            Assert.Equal(HttpStatusCode.NotFound, (await SendGetRawAsync($"/api/v1/observations/{instanceId}", teacherToken)).StatusCode);

            // Coordinator resubmits
            var responses = new List<SaveResponseInput>
            {
                new() { CriterionId = criterionId, NumericScore = 5, Remarks = "Updated with evidence" }
            };
            (await SendPostAsync($"/api/v1/assessments/{instanceId}/submit", coordToken, new SubmitAssessmentRequest
            {
                EvaluatorRemarks = "Updated with evidence",
                Responses = responses
            })).EnsureSuccessStatusCode();

            // Tier 1 approves -> UnderReview Tier 2, STILL hidden from teacher
            (await SendPostAsync($"/api/v1/assessment-reviews/{instanceId}/approve", seniorToken, new ApproveAssessmentRequest
            {
                Remarks = "Tier 1 looks good."
            })).EnsureSuccessStatusCode();

            var afterTier1List = await SendGetAsync<List<ObservationSummaryDto>>("/api/v1/observations", teacherToken);
            Assert.DoesNotContain(afterTier1List, o => o.AssessmentInstanceId == instanceId);
            Assert.Equal(HttpStatusCode.NotFound, (await SendGetRawAsync($"/api/v1/observations/{instanceId}", teacherToken)).StatusCode);

            // Tier 2 returns -> still hidden
            (await SendPostAsync($"/api/v1/assessment-reviews/{instanceId}/return", principalToken, new ReturnAssessmentRequest
            {
                ReturnReason = "Clarify closing summary."
            })).EnsureSuccessStatusCode();
            Assert.Equal(HttpStatusCode.NotFound, (await SendGetRawAsync($"/api/v1/observations/{instanceId}", teacherToken)).StatusCode);

            // Resubmit -> Tier 1 approve -> Tier 2 approve -> NOW released!
            (await SendPostAsync($"/api/v1/assessments/{instanceId}/submit", coordToken, new SubmitAssessmentRequest
            {
                EvaluatorRemarks = "Finalized remarks",
                Responses = responses
            })).EnsureSuccessStatusCode();
            (await SendPostAsync($"/api/v1/assessment-reviews/{instanceId}/approve", seniorToken, new ApproveAssessmentRequest
            {
                Remarks = "Tier 1 re-approved."
            })).EnsureSuccessStatusCode();
            (await SendPostAsync($"/api/v1/assessment-reviews/{instanceId}/approve", principalToken, new ApproveAssessmentRequest
            {
                Remarks = "Tier 2 final approval."
            })).EnsureSuccessStatusCode();

            var afterTier2List = await SendGetAsync<List<ObservationSummaryDto>>("/api/v1/observations", teacherToken);
            Assert.Contains(afterTier2List, o => o.AssessmentInstanceId == instanceId && o.IsReleased);
        }
        finally
        {
            await SetSchoolPoliciesAsync(principalToken, "SingleTier", "AutoOnApproval");
        }
    }

    [Fact]
    public async Task ScenarioC_ManualRelease_HidesUntilReleased_AndRepeatedReleaseIsIdempotent()
    {
        var principalToken = await GetPrincipalTokenAsync();
        var coordToken = await GetCoordinatorTokenAsync();
        var teacherToken = await GetTeacherTokenAsync();

        await SetSchoolPoliciesAsync(principalToken, "SingleTier", "ManualRelease");
        try
        {
            var (_, instanceId, _) = await CreateAndSubmitTeacherObservationAsync(principalToken, coordToken);

            // Final approval under ManualRelease -> Approved, but NOT released
            (await SendPostAsync($"/api/v1/assessment-reviews/{instanceId}/approve", principalToken, new ApproveAssessmentRequest
            {
                Remarks = "Approved for manual release check."
            })).EnsureSuccessStatusCode();

            // Teacher must NOT see it via /observations or /assessments
            var teacherObs = await SendGetAsync<List<ObservationSummaryDto>>("/api/v1/observations", teacherToken);
            Assert.DoesNotContain(teacherObs, o => o.AssessmentInstanceId == instanceId);
            Assert.Equal(HttpStatusCode.NotFound, (await SendGetRawAsync($"/api/v1/observations/{instanceId}", teacherToken)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await SendGetRawAsync($"/api/v1/assessments/{instanceId}", teacherToken)).StatusCode);

            // Supervisor sees it under Awaiting Release
            var awaiting = await SendGetAsync<List<ObservationSummaryDto>>("/api/v1/observations/awaiting-release", principalToken);
            var item = awaiting.FirstOrDefault(o => o.AssessmentInstanceId == instanceId);
            Assert.NotNull(item);
            Assert.False(item!.IsReleased);
            Assert.True(item.CanRelease);

            // Supervisor releases it
            var relResp1 = await SendPostAsync($"/api/v1/observations/{instanceId}/release", principalToken);
            relResp1.EnsureSuccessStatusCode();
            var rel1 = (await relResp1.Content.ReadFromJsonAsync<ApiResponse<ObservationSummaryDto>>())!.Data!;
            Assert.True(rel1.IsReleased);
            Assert.NotNull(rel1.ReleasedAtUtc);
            var firstReleaseTs = rel1.ReleasedAtUtc;

            // Repeated release is idempotent and does not duplicate AuditLog or rewrite timestamp
            var relResp2 = await SendPostAsync($"/api/v1/observations/{instanceId}/release", principalToken);
            relResp2.EnsureSuccessStatusCode();
            var rel2 = (await relResp2.Content.ReadFromJsonAsync<ApiResponse<ObservationSummaryDto>>())!.Data!;
            Assert.Equal(firstReleaseTs, rel2.ReleasedAtUtc);

            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
                var releaseAudits = await db.AuditLogs
                    .CountAsync(a => a.Action == "Observation.Released" && a.EntityId == instanceId.ToString());
                Assert.Equal(1, releaseAudits);
            }

            // Teacher now sees it and can acknowledge
            var teacherObsAfter = await SendGetAsync<List<ObservationSummaryDto>>("/api/v1/observations", teacherToken);
            Assert.Contains(teacherObsAfter, o => o.AssessmentInstanceId == instanceId);
            var ackResp = await SendPostAsync($"/api/v1/observations/{instanceId}/acknowledge", teacherToken, new AcknowledgeObservationRequest());
            ackResp.EnsureSuccessStatusCode();
        }
        finally
        {
            await SetSchoolPoliciesAsync(principalToken, "SingleTier", "AutoOnApproval");
        }
    }

    [Fact]
    public async Task ScenarioE_ThreeTeacherIsolation_AndCrossTenantCrossBranch_AndForgedGuids()
    {
        var principalToken = await GetPrincipalTokenAsync();
        var coordToken = await GetCoordinatorTokenAsync();
        var teacher1Token = await GetTeacherTokenAsync();

        var schools = await SendGetAsync<List<SchoolDto>>("/api/v1/schools", principalToken);
        var school = schools.First();
        var branches = await SendGetAsync<List<BranchDto>>("/api/v1/branches", principalToken);
        var branch = branches.First();

        var teacher2Email = await EnsureTestUserAsync(
            $"teacher2.{Guid.NewGuid():N}@greenfield.edu.pk", "Teacher Two",
            school.TenantId, school.Id, branch.Id, false, true, SystemRole.Teacher);
        var teacher3Email = await EnsureTestUserAsync(
            $"teacher3.{Guid.NewGuid():N}@greenfield.edu.pk", "Teacher Three",
            school.TenantId, school.Id, branch.Id, false, true, SystemRole.Teacher);

        var teacher2Token = await GetTokenAsync(teacher2Email);
        var teacher3Token = await GetTokenAsync(teacher3Email);
        var otherTenantToken = await GetOtherTenantCoordTokenAsync();

        await SetSchoolPoliciesAsync(principalToken, "SingleTier", "AutoOnApproval");
        var (_, instanceId, _) = await CreateAndSubmitTeacherObservationAsync(principalToken, coordToken);
        (await SendPostAsync($"/api/v1/assessment-reviews/{instanceId}/approve", principalToken, new ApproveAssessmentRequest())).EnsureSuccessStatusCode();

        // Teacher 1 sees it; Teacher 2, Teacher 3, and Beacon tenant user do NOT
        Assert.Contains(await SendGetAsync<List<ObservationSummaryDto>>("/api/v1/observations", teacher1Token), o => o.AssessmentInstanceId == instanceId);
        Assert.DoesNotContain(await SendGetAsync<List<ObservationSummaryDto>>("/api/v1/observations", teacher2Token), o => o.AssessmentInstanceId == instanceId);
        Assert.DoesNotContain(await SendGetAsync<List<ObservationSummaryDto>>("/api/v1/observations", teacher3Token), o => o.AssessmentInstanceId == instanceId);

        Assert.Equal(HttpStatusCode.NotFound, (await SendGetRawAsync($"/api/v1/observations/{instanceId}", teacher2Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SendGetRawAsync($"/api/v1/observations/{instanceId}", teacher3Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SendGetRawAsync($"/api/v1/observations/{instanceId}", otherTenantToken)).StatusCode);

        // Teacher 2 cannot acknowledge Teacher 1's observation
        var forgedAck = await SendPostAsync($"/api/v1/observations/{instanceId}/acknowledge", teacher2Token, new AcknowledgeObservationRequest { ReflectionNotes = "Forged" });
        Assert.Equal(HttpStatusCode.Forbidden, forgedAck.StatusCode);

        // Forged random GUID returns 404
        Assert.Equal(HttpStatusCode.NotFound, (await SendGetRawAsync($"/api/v1/observations/{Guid.NewGuid()}", teacher1Token)).StatusCode);
    }

    [Fact]
    public async Task ScenarioF_StudentBatchAssessments_AreExcludedFromTeacherObservationsAndCannotBeReleased()
    {
        var principalToken = await GetPrincipalTokenAsync();
        var coordToken = await GetCoordinatorTokenAsync();
        var teacherToken = await GetTeacherTokenAsync();

        var (studentTemplateId, criterionId) = await CreatePublishedTemplateAsync(principalToken, AssessmentTargetType.Student);
        var staff = await SendGetAsync<List<StaffDto>>("/api/v1/staff", principalToken);
        var coord = staff.First(s => s.Email == "sana@greenfield.edu.pk");
        var branches = await SendGetAsync<List<BranchDto>>("/api/v1/branches", principalToken);
        var branch = branches.First();
        var grades = await SendGetAsync<List<GradeClassDto>>($"/api/v1/academic/grades?branchId={branch.Id}", principalToken);
        var grade = grades.First();

        var createPlanResp = await SendPostAsync("/api/v1/assessment-assignments", principalToken, new CreateAssignmentPlanRequest
        {
            Title = $"Batch Exclusion {Guid.NewGuid():N}"[..36],
            TemplateId = studentTemplateId,
            BranchId = branch.Id,
            AssigneeUserId = coord.UserId,
            TargetType = "Student",
            GradeClassId = grade.Id,
            ExecutionMode = "PerStudent",
            Frequency = "OneTime",
            StartDate = SchoolDateTimeHelper.GetLocalToday(branch.TimeZoneId),
            DueDaysOffset = 2,
            GenerateImmediateOccurrence = true
        });
        createPlanResp.EnsureSuccessStatusCode();
        var plan = (await createPlanResp.Content.ReadFromJsonAsync<ApiResponse<AssignmentPlanDto>>())!.Data!;

        var tasks = await SendGetAsync<List<TaskDto>>("/api/v1/tasks/my", coordToken);
        var task = tasks.First(t => t.AssignmentPlanId == plan.Id);
        var detail = await SendGetAsync<TaskDetailDto>($"/api/v1/tasks/{task.Id}/details", coordToken);
        var studentInst = detail.AssessmentInstances.First();

        (await SendPostAsync($"/api/v1/assessments/{studentInst.Id}/submit", coordToken, new SubmitAssessmentRequest
        {
            EvaluatorRemarks = "Student batch item",
            Responses = new List<SaveResponseInput>
            {
                new() { CriterionId = criterionId, NumericScore = 4, Remarks = "Good" }
            }
        })).EnsureSuccessStatusCode();

        (await SendPostAsync($"/api/v1/assessment-reviews/{studentInst.Id}/approve", principalToken, new ApproveAssessmentRequest())).EnsureSuccessStatusCode();

        // Excluded from teacher observations, awaiting-release, and cannot be released
        var teacherObs = await SendGetAsync<List<ObservationSummaryDto>>("/api/v1/observations", teacherToken);
        Assert.DoesNotContain(teacherObs, o => o.AssessmentInstanceId == studentInst.Id);

        var awaiting = await SendGetAsync<List<ObservationSummaryDto>>("/api/v1/observations/awaiting-release", principalToken);
        Assert.DoesNotContain(awaiting, o => o.AssessmentInstanceId == studentInst.Id);

        var releaseAttempt = await SendPostAsync($"/api/v1/observations/{studentInst.Id}/release", principalToken);
        Assert.Equal(HttpStatusCode.BadRequest, releaseAttempt.StatusCode);
    }

    [Fact]
    public async Task ScenarioG_HistoricalUpgradeMigration_PreservesApprovedTeacherVisibility_WithoutFabricatingMetadata()
    {
        var migDbName = $"EduScope_IT_P62_Hist_{DateTime.UtcNow:yyyyMMdd_HHmmss}_{Guid.NewGuid().ToString("N")[..6]}";
        DatabaseSafetyGuard.ValidateTestDatabaseName(migDbName);
        var builder = new SqlConnectionStringBuilder(TestConfiguration.Current.SqlServerConnectionString)
        {
            InitialCatalog = migDbName
        };
        var connStr = builder.ConnectionString;

        var options = new DbContextOptionsBuilder<EduScopeDbContext>()
            .UseSqlServer(connStr)
            .Options;

        Guid approvedTeacherInstId = Guid.NewGuid();
        Guid draftTeacherInstId = Guid.NewGuid();
        Guid approvedStudentInstId = Guid.NewGuid();

        try
        {
            await using (var ctx = new EduScopeDbContext(options))
            {
                var migrator = ctx.GetService<IMigrator>();
                await migrator.MigrateAsync("20261203190722_Phase6MultiTierApproval");

                var tenantId = Guid.NewGuid();
                var schoolId = Guid.NewGuid();
                var branchId = Guid.NewGuid();
                var teacherId = Guid.NewGuid();
                var studentId = Guid.NewGuid();
                var evalId = Guid.NewGuid();
                var tmplId = Guid.NewGuid();
                var verId = Guid.NewGuid();
                var occId = Guid.NewGuid();

                await ctx.Database.ExecuteSqlRawAsync(
                    "INSERT INTO Tenants (Id, Name, Code, Status, TimeZoneId, CreatedAtUtc, CreatedBy, IsDeleted) VALUES ({0}, 'Hist Org', 'HIST', 1, 'Pakistan Standard Time', GETUTCDATE(), 'test', 0)",
                    tenantId);
                await ctx.Database.ExecuteSqlRawAsync(
                    "INSERT INTO Schools (Id, TenantId, Name, Code, IsActive, ApprovalMode, CreatedAtUtc, CreatedBy, IsDeleted) VALUES ({0}, {1}, 'Hist School', 'HS1', 1, 1, GETUTCDATE(), 'test', 0)",
                    schoolId, tenantId);
                await ctx.Database.ExecuteSqlRawAsync(
                    "INSERT INTO Branches (Id, BranchId, TenantId, SchoolId, Name, Code, TimeZoneId, IsActive, CreatedAtUtc, CreatedBy, IsDeleted) VALUES ({0}, {0}, {1}, {2}, 'Main', 'BR1', 'Pakistan Standard Time', 1, GETUTCDATE(), 'test', 0)",
                    branchId, tenantId, schoolId);
                await ctx.Database.ExecuteSqlRawAsync(
                    "INSERT INTO AssessmentTemplates (Id, TenantId, Code, Name, Category, TargetType, TemplateType, IsActive, CreatedAtUtc, CreatedBy, IsDeleted) VALUES ({0}, {1}, 'HT-1', 'Hist Tpl', 'Teacher', 1, 1, 1, GETUTCDATE(), 'test', 0)",
                    tmplId, tenantId);
                await ctx.Database.ExecuteSqlRawAsync(
                    "INSERT INTO TemplateVersions (Id, TenantId, TemplateId, VersionNumber, Status, CreatedAtUtc, CreatedBy, IsDeleted) VALUES ({0}, {1}, {2}, 1, 2, GETUTCDATE(), 'test', 0)",
                    verId, tenantId, tmplId);
                await ctx.Database.ExecuteSqlRawAsync(
                    "INSERT INTO TaskOccurrences (Id, TenantId, SchoolId, BranchId, TemplateVersionId, AssigneeUserId, AssigneeName, TargetId, TargetType, TargetName, Title, GradeName, SubjectName, ExecutionMode, Priority, ScheduledDate, DueDate, Status, IdempotencyKey, CreatedAtUtc, CreatedBy, IsDeleted) VALUES ({0}, {1}, {2}, {3}, {4}, {5}, 'Coord', {6}, 1, 'Hist Teacher', 'Hist Occ', 'G1', 'Eng', 'SingleTarget', 'Normal', GETUTCDATE(), GETUTCDATE(), 5, {7}, GETUTCDATE(), 'test', 0)",
                    occId, tenantId, schoolId, branchId, verId, evalId, teacherId, $"HIST_{occId}");

                // 1. Historical Approved Teacher Observation (Status = 4, TargetType = 1)
                await ctx.Database.ExecuteSqlRawAsync(
                    "INSERT INTO AssessmentInstances (Id, TenantId, SchoolId, BranchId, TaskOccurrenceId, TemplateVersionId, TargetId, TargetType, TargetDisplayName, EvaluatorUserId, Status, ApprovedAtUtc, CreatedAtUtc, CreatedBy, IsDeleted, ApprovalPolicySnapshot, RequiredApprovalTiers, CurrentApprovalTier) VALUES ({0}, {1}, {2}, {3}, {4}, {5}, {6}, 1, 'Hist Teacher', {7}, 4, GETUTCDATE(), GETUTCDATE(), 'test', 0, 1, 1, 1)",
                    approvedTeacherInstId, tenantId, schoolId, branchId, occId, verId, teacherId, evalId);

                // 2. Historical Draft Teacher Assessment (Status = 1, TargetType = 1)
                await ctx.Database.ExecuteSqlRawAsync(
                    "INSERT INTO AssessmentInstances (Id, TenantId, SchoolId, BranchId, TaskOccurrenceId, TemplateVersionId, TargetId, TargetType, TargetDisplayName, EvaluatorUserId, Status, CreatedAtUtc, CreatedBy, IsDeleted, ApprovalPolicySnapshot, RequiredApprovalTiers, CurrentApprovalTier) VALUES ({0}, {1}, {2}, {3}, {4}, {5}, {6}, 1, 'Hist Teacher', {7}, 1, GETUTCDATE(), 'test', 0, 1, 1, 1)",
                    draftTeacherInstId, tenantId, schoolId, branchId, occId, verId, teacherId, evalId);

                // 3. Historical Approved Student Assessment (Status = 4, TargetType = 2)
                await ctx.Database.ExecuteSqlRawAsync(
                    "INSERT INTO AssessmentInstances (Id, TenantId, SchoolId, BranchId, TaskOccurrenceId, TemplateVersionId, TargetId, TargetType, TargetDisplayName, EvaluatorUserId, Status, ApprovedAtUtc, CreatedAtUtc, CreatedBy, IsDeleted, ApprovalPolicySnapshot, RequiredApprovalTiers, CurrentApprovalTier) VALUES ({0}, {1}, {2}, {3}, {4}, {5}, {6}, 2, 'Hist Student', {7}, 4, GETUTCDATE(), GETUTCDATE(), 'test', 0, 1, 1, 1)",
                    approvedStudentInstId, tenantId, schoolId, branchId, occId, verId, studentId, evalId);
            }

            // Upgrade to Phase 6.2 (and run second time for idempotency)
            await using (var upgradeCtx = new EduScopeDbContext(options))
            {
                await upgradeCtx.Database.MigrateAsync();
                await upgradeCtx.Database.MigrateAsync();

                var approvedTeacher = await upgradeCtx.AssessmentInstances.IgnoreQueryFilters().FirstAsync(a => a.Id == approvedTeacherInstId);
                Assert.True(approvedTeacher.IsReleased);
                Assert.Null(approvedTeacher.ReleasedAtUtc);
                Assert.Null(approvedTeacher.ReleasedByUserId);

                var draftTeacher = await upgradeCtx.AssessmentInstances.IgnoreQueryFilters().FirstAsync(a => a.Id == draftTeacherInstId);
                Assert.False(draftTeacher.IsReleased);

                var approvedStudent = await upgradeCtx.AssessmentInstances.IgnoreQueryFilters().FirstAsync(a => a.Id == approvedStudentInstId);
                Assert.False(approvedStudent.IsReleased);

                var school = await upgradeCtx.Schools.IgnoreQueryFilters().FirstAsync();
                Assert.Equal(ObservationReleaseMode.AutoOnApproval, school.ObservationReleaseMode);
            }
        }
        finally
        {
            await using var masterConn = new SqlConnection(new SqlConnectionStringBuilder(TestConfiguration.Current.SqlServerConnectionString) { InitialCatalog = "master" }.ConnectionString);
            await masterConn.OpenAsync();
            await using var cmd = masterConn.CreateCommand();
            cmd.CommandText = $"IF DB_ID('{migDbName}') IS NOT NULL BEGIN ALTER DATABASE [{migDbName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{migDbName}]; END";
            await cmd.ExecuteNonQueryAsync();
        }
    }

    [Fact]
    public async Task ScenarioH_ConcurrentReleaseAndAcknowledge_DoNotDuplicateAuditsOrOverwriteTimestamps()
    {
        var principalToken = await GetPrincipalTokenAsync();
        var coordToken = await GetCoordinatorTokenAsync();
        var teacherToken = await GetTeacherTokenAsync();

        await SetSchoolPoliciesAsync(principalToken, "SingleTier", "ManualRelease");
        try
        {
            var (_, instanceId, _) = await CreateAndSubmitTeacherObservationAsync(principalToken, coordToken);
            (await SendPostAsync($"/api/v1/assessment-reviews/{instanceId}/approve", principalToken, new ApproveAssessmentRequest())).EnsureSuccessStatusCode();

            var relTasks = Enumerable.Range(0, 4)
                .Select(_ => SendPostAsync($"/api/v1/observations/{instanceId}/release", principalToken))
                .ToArray();
            var relResults = await Task.WhenAll(relTasks);
            Assert.All(relResults, r => Assert.True(r.IsSuccessStatusCode || r.StatusCode == HttpStatusCode.Conflict));

            var ackTasks = Enumerable.Range(0, 4)
                .Select(i => SendPostAsync($"/api/v1/observations/{instanceId}/acknowledge", teacherToken, new AcknowledgeObservationRequest
                {
                    ReflectionNotes = $"Concurrent reflection {i}"
                }))
                .ToArray();
            var ackResults = await Task.WhenAll(ackTasks);
            Assert.All(ackResults, r => Assert.True(r.IsSuccessStatusCode || r.StatusCode == HttpStatusCode.Conflict));

            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var relAudits = await db.AuditLogs.CountAsync(a => a.Action == "Observation.Released" && a.EntityId == instanceId.ToString());
            var ackAudits = await db.AuditLogs.CountAsync(a => a.Action == "Observation.Acknowledged" && a.EntityId == instanceId.ToString());
            Assert.Equal(1, relAudits);
            Assert.Equal(1, ackAudits);
        }
        finally
        {
            await SetSchoolPoliciesAsync(principalToken, "SingleTier", "AutoOnApproval");
        }
    }

    [Fact]
    public async Task ScenarioI_And_J_PolicyChange_And_EdgeCases()
    {
        var principalToken = await GetPrincipalTokenAsync();
        var coordToken = await GetCoordinatorTokenAsync();
        var teacherToken = await GetTeacherTokenAsync();

        // Unauthenticated -> 401
        var unauthResp = await _client.GetAsync("/api/v1/observations");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthResp.StatusCode);

        // Policy change isolation: approve under ManualRelease, then switch to AutoOnApproval
        await SetSchoolPoliciesAsync(principalToken, "SingleTier", "ManualRelease");
        var (_, manualInstId, _) = await CreateAndSubmitTeacherObservationAsync(principalToken, coordToken);
        (await SendPostAsync($"/api/v1/assessment-reviews/{manualInstId}/approve", principalToken, new ApproveAssessmentRequest())).EnsureSuccessStatusCode();

        await SetSchoolPoliciesAsync(principalToken, "SingleTier", "AutoOnApproval");
        var teacherList = await SendGetAsync<List<ObservationSummaryDto>>("/api/v1/observations", teacherToken);
        Assert.DoesNotContain(teacherList, o => o.AssessmentInstanceId == manualInstId);

        // Qualitative observation (no score) + multiline + excess reflection + idempotency
        var (_, qualInstId, _) = await CreateAndSubmitTeacherObservationAsync(principalToken, coordToken, qualitativeOnly: true);
        (await SendPostAsync($"/api/v1/assessment-reviews/{qualInstId}/approve", principalToken, new ApproveAssessmentRequest())).EnsureSuccessStatusCode();

        var qualDetail = await SendGetAsync<ObservationDetailDto>($"/api/v1/observations/{qualInstId}", teacherToken);
        Assert.Null(qualDetail.NormalizedPercentage);

        var tooLong = new string('A', 2001);
        var longResp = await SendPostAsync($"/api/v1/observations/{qualInstId}/acknowledge", teacherToken, new AcknowledgeObservationRequest
        {
            ReflectionNotes = tooLong
        });
        Assert.Equal(HttpStatusCode.BadRequest, longResp.StatusCode);

        var multiline = "Line 1: Will adjust pacing.\nLine 2: Will add check-for-understanding.";
        var okAck = await SendPostAsync($"/api/v1/observations/{qualInstId}/acknowledge", teacherToken, new AcknowledgeObservationRequest
        {
            ReflectionNotes = multiline
        });
        okAck.EnsureSuccessStatusCode();
        var firstAck = (await okAck.Content.ReadFromJsonAsync<ApiResponse<ObservationDetailDto>>())!.Data!;
        Assert.Equal(multiline, firstAck.TeacherReflectionNotes);

        var secondAck = await SendPostAsync($"/api/v1/observations/{qualInstId}/acknowledge", teacherToken, new AcknowledgeObservationRequest
        {
            ReflectionNotes = "Attempted overwrite"
        });
        secondAck.EnsureSuccessStatusCode();
        var secondDto = (await secondAck.Content.ReadFromJsonAsync<ApiResponse<ObservationDetailDto>>())!.Data!;
        Assert.Equal(multiline, secondDto.TeacherReflectionNotes);
        Assert.Equal(firstAck.AcknowledgedAtUtc, secondDto.AcknowledgedAtUtc);
    }

    [Fact]
    public async Task ScenarioK_AllRoleAuthorizationMatrix_PositiveAndNegativePermissions()
    {
        var principalToken = await GetPrincipalTokenAsync();
        var seniorToken = await GetSeniorCoordinatorTokenAsync();
        var hodToken = await GetHodTokenAsync();
        var coordToken = await GetCoordinatorTokenAsync();
        var teacherToken = await GetTeacherTokenAsync();
        var platformToken = await GetTokenAsync("admin@eduscope.app", "Admin@123!");

        var schools = await SendGetAsync<List<SchoolDto>>("/api/v1/schools", principalToken);
        var school = schools.First();
        var branches = await SendGetAsync<List<BranchDto>>("/api/v1/branches", principalToken);
        var branch = branches.First();

        var vpEmail = await EnsureTestUserAsync($"vp.{Guid.NewGuid():N}@greenfield.edu.pk", "Vice Principal", school.TenantId, school.Id, branch.Id, false, true, SystemRole.Principal);
        var ahEmail = await EnsureTestUserAsync($"ah.{Guid.NewGuid():N}@greenfield.edu.pk", "Academic Head", school.TenantId, school.Id, branch.Id, false, true, SystemRole.AcademicHead);
        var schoolAdminEmail = await EnsureTestUserAsync($"sa.{Guid.NewGuid():N}@greenfield.edu.pk", "School Admin", school.TenantId, school.Id, branch.Id, false, true, SystemRole.SchoolAdmin);
        var ownerEmail = await EnsureTestUserAsync($"owner.{Guid.NewGuid():N}@greenfield.edu.pk", "Org Owner", school.TenantId, school.Id, branch.Id, false, true, SystemRole.Owner);

        var vpToken = await GetTokenAsync(vpEmail);
        var ahToken = await GetTokenAsync(ahEmail);
        var schoolAdminToken = await GetTokenAsync(schoolAdminEmail);
        var ownerToken = await GetTokenAsync(ownerEmail);

        await SetSchoolPoliciesAsync(principalToken, "SingleTier", "ManualRelease");
        try
        {
            var (_, instId1, _) = await CreateAndSubmitTeacherObservationAsync(principalToken, coordToken);
            (await SendPostAsync($"/api/v1/assessment-reviews/{instId1}/approve", principalToken, new ApproveAssessmentRequest())).EnsureSuccessStatusCode();

            Assert.Equal(HttpStatusCode.Forbidden, (await SendPostAsync($"/api/v1/observations/{instId1}/release", teacherToken)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await SendPostAsync($"/api/v1/observations/{instId1}/release", coordToken)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await SendPostAsync($"/api/v1/observations/{instId1}/release", schoolAdminToken)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await SendPostAsync($"/api/v1/observations/{instId1}/release", ownerToken)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await SendPostAsync($"/api/v1/observations/{instId1}/release", platformToken)).StatusCode);

            Assert.Equal(HttpStatusCode.Forbidden, (await SendGetRawAsync("/api/v1/observations/awaiting-release", teacherToken)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await SendGetRawAsync("/api/v1/observations/awaiting-release", coordToken)).StatusCode);

            Assert.Equal(HttpStatusCode.OK, (await SendGetRawAsync("/api/v1/observations/awaiting-release", schoolAdminToken)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await SendGetRawAsync("/api/v1/observations/awaiting-release", ownerToken)).StatusCode);

            (await SendPostAsync($"/api/v1/observations/{instId1}/release", hodToken)).EnsureSuccessStatusCode();

            var (_, instId2, _) = await CreateAndSubmitTeacherObservationAsync(principalToken, coordToken);
            (await SendPostAsync($"/api/v1/assessment-reviews/{instId2}/approve", principalToken, new ApproveAssessmentRequest())).EnsureSuccessStatusCode();
            (await SendPostAsync($"/api/v1/observations/{instId2}/release", seniorToken)).EnsureSuccessStatusCode();

            var (_, instId3, _) = await CreateAndSubmitTeacherObservationAsync(principalToken, coordToken);
            (await SendPostAsync($"/api/v1/assessment-reviews/{instId3}/approve", principalToken, new ApproveAssessmentRequest())).EnsureSuccessStatusCode();
            (await SendPostAsync($"/api/v1/observations/{instId3}/release", ahToken)).EnsureSuccessStatusCode();

            var (_, instId4, _) = await CreateAndSubmitTeacherObservationAsync(principalToken, coordToken);
            (await SendPostAsync($"/api/v1/assessment-reviews/{instId4}/approve", principalToken, new ApproveAssessmentRequest())).EnsureSuccessStatusCode();
            (await SendPostAsync($"/api/v1/observations/{instId4}/release", vpToken)).EnsureSuccessStatusCode();
        }
        finally
        {
            await SetSchoolPoliciesAsync(principalToken, "SingleTier", "AutoOnApproval");
        }
    }

    [Fact]
    public async Task P62_F01_TwoTierStudentBatch_TwoStudents_IndependentProgression_And_FarahNadiaEligibility()
    {
        var principalToken = await GetPrincipalTokenAsync();
        var seniorToken = await GetSeniorCoordinatorTokenAsync();
        var coordToken = await GetCoordinatorTokenAsync();
        var teacherToken = await GetTeacherTokenAsync();

        await SetSchoolPoliciesAsync(principalToken, "TwoTier", "AutoOnApproval");
        try
        {
            var (studentTemplateId, criterionId) = await CreatePublishedTemplateAsync(principalToken, AssessmentTargetType.Student);
            var staff = await SendGetAsync<List<StaffDto>>("/api/v1/staff", principalToken);
            var coord = staff.First(s => s.Email == "sana@greenfield.edu.pk");
            var branches = await SendGetAsync<List<BranchDto>>("/api/v1/branches", principalToken);
            var branch = branches.First();
            var grades = await SendGetAsync<List<GradeClassDto>>($"/api/v1/academic/grades?branchId={branch.Id}", principalToken);
            var grade = grades.First();
            var sections = await SendGetAsync<List<ClassSectionDto>>($"/api/v1/academic/sections?gradeClassId={grade.Id}", principalToken);
            var section = sections.First();
            var sessions = await SendGetAsync<List<AcademicSessionDto>>("/api/v1/academic/sessions", principalToken);
            var currentSession = sessions.First(s => s.IsCurrent);
            var stuTag = Guid.NewGuid().ToString("N")[..4].ToUpper();
            foreach (var (roll, name) in new[] { ($"P62-A-{stuTag}", "Batch Student One"), ($"P62-B-{stuTag}", "Batch Student Two") })
            {
                (await SendPostAsync("/api/v1/students", principalToken, new CreateStudentRequest
                {
                    RollNumber = roll,
                    FullName = name,
                    AcademicSessionId = currentSession.Id,
                    ClassSectionId = section.Id
                })).EnsureSuccessStatusCode();
            }

            var createPlanResp = await SendPostAsync("/api/v1/assessment-assignments", principalToken, new CreateAssignmentPlanRequest
            {
                Title = $"P62F01 Batch {Guid.NewGuid():N}"[..30],
                TemplateId = studentTemplateId,
                BranchId = branch.Id,
                AssigneeUserId = coord.UserId,
                TargetType = "Student",
                GradeClassId = grade.Id,
                ClassSectionId = section.Id,
                ExecutionMode = "PerStudent",
                Frequency = "OneTime",
                StartDate = SchoolDateTimeHelper.GetLocalToday(branch.TimeZoneId),
                DueDaysOffset = 2,
                GenerateImmediateOccurrence = true
            });
            createPlanResp.EnsureSuccessStatusCode();
            var plan = (await createPlanResp.Content.ReadFromJsonAsync<ApiResponse<AssignmentPlanDto>>())!.Data!;

            var tasks = await SendGetAsync<List<TaskDto>>("/api/v1/tasks/my", coordToken);
            var task = tasks.First(t => t.AssignmentPlanId == plan.Id);
            var detail = await SendGetAsync<TaskDetailDto>($"/api/v1/tasks/{task.Id}/details", coordToken);
            Assert.True(detail.AssessmentInstances.Count >= 2, "Expected at least 2 students in batch");

            var s1 = detail.AssessmentInstances[0].Id;
            var s2 = detail.AssessmentInstances[1].Id;

            foreach (var sid in new[] { s1, s2 })
            {
                (await SendPostAsync($"/api/v1/assessments/{sid}/submit", coordToken, new SubmitAssessmentRequest
                {
                    EvaluatorRemarks = "Student batch submission",
                    Responses = new List<SaveResponseInput>
                    {
                        new() { CriterionId = criterionId, NumericScore = 4, Remarks = "Good" }
                    }
                })).EnsureSuccessStatusCode();
            }

            // Tier 1: Farah eligible on /reviews and /tasks/{id}; Nadia ineligible
            var farahReviews = await SendGetAsync<List<PendingReviewDto>>("/api/v1/assessment-reviews/pending", seniorToken);
            Assert.Contains(farahReviews, r => r.AssessmentInstanceId == s1);
            Assert.Contains(farahReviews, r => r.AssessmentInstanceId == s2);

            var farahTaskDetail = await SendGetAsync<TaskDetailDto>($"/api/v1/tasks/{task.Id}/details", seniorToken);
            Assert.True(farahTaskDetail.AssessmentInstances.First(i => i.Id == s1).CanApprove);
            Assert.True(farahTaskDetail.AssessmentInstances.First(i => i.Id == s2).CanApprove);

            var nadiaReviewsTier1 = await SendGetAsync<List<PendingReviewDto>>("/api/v1/assessment-reviews/pending", principalToken);
            Assert.DoesNotContain(nadiaReviewsTier1, r => r.AssessmentInstanceId == s1);
            Assert.Equal(HttpStatusCode.Forbidden, (await SendPostAsync($"/api/v1/assessment-reviews/{s1}/approve", principalToken, new ApproveAssessmentRequest())).StatusCode);

            // Farah approves Tier 1 for s1 ONLY -> s1 moves to Tier 2 (Farah read-only, Nadia eligible), s2 stays Tier 1
            (await SendPostAsync($"/api/v1/assessment-reviews/{s1}/approve", seniorToken, new ApproveAssessmentRequest { Remarks = "Tier 1 s1" })).EnsureSuccessStatusCode();

            var farahAfterS1 = await SendGetAsync<TaskDetailDto>($"/api/v1/tasks/{task.Id}/details", seniorToken);
            Assert.False(farahAfterS1.AssessmentInstances.First(i => i.Id == s1).CanApprove);
            Assert.True(farahAfterS1.AssessmentInstances.First(i => i.Id == s2).CanApprove);
            Assert.Equal(HttpStatusCode.Forbidden, (await SendPostAsync($"/api/v1/assessment-reviews/{s1}/approve", seniorToken, new ApproveAssessmentRequest())).StatusCode);

            // Nadia approves Tier 2 for s1; Farah approves Tier 1 for s2 -> Nadia approves Tier 2 for s2
            (await SendPostAsync($"/api/v1/assessment-reviews/{s1}/approve", principalToken, new ApproveAssessmentRequest { Remarks = "Tier 2 s1" })).EnsureSuccessStatusCode();
            (await SendPostAsync($"/api/v1/assessment-reviews/{s2}/approve", seniorToken, new ApproveAssessmentRequest { Remarks = "Tier 1 s2" })).EnsureSuccessStatusCode();
            (await SendPostAsync($"/api/v1/assessment-reviews/{s2}/approve", principalToken, new ApproveAssessmentRequest { Remarks = "Tier 2 s2" })).EnsureSuccessStatusCode();

            // Excluded from Teacher Observations
            var teacherObs = await SendGetAsync<List<ObservationSummaryDto>>("/api/v1/observations", teacherToken);
            Assert.DoesNotContain(teacherObs, o => o.AssessmentInstanceId == s1 || o.AssessmentInstanceId == s2);
        }
        finally
        {
            await SetSchoolPoliciesAsync(principalToken, "SingleTier", "AutoOnApproval");
        }
    }

    [Fact]
    public async Task P62_F03_StaffScopeGrant_AddsTeacherGrantWithoutModifyingExisting_And_RejectsDuplicate()
    {
        var principalToken = await GetPrincipalTokenAsync();
        var staff = await SendGetAsync<List<StaffDto>>("/api/v1/staff", principalToken);
        var kamran = staff.First(s => s.Email == "kamran@greenfield.edu.pk");
        var branches = await SendGetAsync<List<BranchDto>>("/api/v1/branches", principalToken);
        var branch = branches.First();

        var beforeGrants = await SendGetAsync<List<UserScopeGrantDto>>($"/api/v1/staff/{kamran.UserId}/scopes", principalToken);

        var addResp = await SendPostAsync($"/api/v1/staff/{kamran.UserId}/scopes", principalToken, new CreateScopeGrantRequest
        {
            UserId = kamran.UserId,
            BranchId = branch.Id,
            Role = "Teacher"
        });
        addResp.EnsureSuccessStatusCode();

        var afterGrants = await SendGetAsync<List<UserScopeGrantDto>>($"/api/v1/staff/{kamran.UserId}/scopes", principalToken);
        Assert.Equal(beforeGrants.Count + 1, afterGrants.Count);
        Assert.Contains(afterGrants, g => g.Role == "Teacher" && g.BranchId == branch.Id);
        foreach (var prev in beforeGrants)
        {
            Assert.Contains(afterGrants, g => g.Id == prev.Id && g.Role == prev.Role);
        }

        // Duplicate identical grant is rejected clearly
        var dupResp = await SendPostAsync($"/api/v1/staff/{kamran.UserId}/scopes", principalToken, new CreateScopeGrantRequest
        {
            UserId = kamran.UserId,
            BranchId = branch.Id,
            Role = "Teacher"
        });
        Assert.Equal(HttpStatusCode.BadRequest, dupResp.StatusCode);
    }

    [Fact]
    public async Task P62_F04_AccountRoleVsScopeGrant_DistinctionAndUpdateStaffRoleSync()
    {
        var principalToken = await GetPrincipalTokenAsync();
        var staff = await SendGetAsync<List<StaffDto>>("/api/v1/staff", principalToken);
        var branches = await SendGetAsync<List<BranchDto>>("/api/v1/branches", principalToken);
        var branch = branches.First();

        var email = $"p62f04.{Guid.NewGuid():N}@greenfield.edu.pk";
        var createResp = await SendPostAsync("/api/v1/staff", principalToken, new CreateStaffRequest
        {
            Email = email,
            FullName = "Nosheen Test",
            Role = "Coordinator",
            BranchId = branch.Id,
            Password = "Password123!"
        });
        createResp.EnsureSuccessStatusCode();
        var created = (await createResp.Content.ReadFromJsonAsync<ApiResponse<StaffDto>>())!.Data!;

        // 1. Adding a SeniorCoordinator Scope Grant does NOT change Account Role
        (await SendPostAsync($"/api/v1/staff/{created.UserId}/scopes", principalToken, new CreateScopeGrantRequest
        {
            UserId = created.UserId,
            BranchId = branch.Id,
            Role = "SeniorCoordinator",
            ScopedGrade = "Grade 8"
        })).EnsureSuccessStatusCode();

        var listAfterScope = await SendGetAsync<List<StaffDto>>("/api/v1/staff", principalToken);
        var dtoAfterScope = listAfterScope.First(s => s.UserId == created.UserId);
        Assert.Equal("Coordinator", dtoAfterScope.Role);
        Assert.Contains("SeniorCoordinator", dtoAfterScope.ActiveScopeRoles);

        // 2. Updating Account Role via PUT /api/v1/staff/{id} syncs PrimaryRole & IdentityRole
        var updateResp = await SendPutAsync($"/api/v1/staff/{created.UserId}", principalToken, new UpdateStaffRequest
        {
            FullName = "Nosheen Test",
            Role = "SeniorCoordinator",
            IsActive = true
        });
        updateResp.EnsureSuccessStatusCode();
        var updatedDto = (await updateResp.Content.ReadFromJsonAsync<ApiResponse<StaffDto>>())!.Data!;
        Assert.Equal("SeniorCoordinator", updatedDto.Role);

        // Newly authenticated session reflects SeniorCoordinator permissions
        var newToken = await GetTokenAsync(email, "Password123!");
        var awaitingResp = await SendGetRawAsync("/api/v1/observations/awaiting-release", newToken);
        Assert.Equal(HttpStatusCode.OK, awaitingResp.StatusCode);
    }
}
