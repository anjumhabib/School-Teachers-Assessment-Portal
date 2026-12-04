using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using EduScope.Application.Common.Helpers;
using EduScope.Contracts.Academic;
using EduScope.Contracts.Auth;
using EduScope.Contracts.Common;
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
public class Phase61RoleSecurityAndMigrationTests : IClassFixture<EduScopeApiTestFactory>
{
    private readonly EduScopeApiTestFactory _factory;
    private readonly HttpClient _client;

    public Phase61RoleSecurityAndMigrationTests(EduScopeApiTestFactory factory)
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

    private async Task<T> SendGetAsync<T>(string url, string token)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var resp = await _client.SendAsync(req);
        resp.EnsureSuccessStatusCode();
        var body = await resp.Content.ReadFromJsonAsync<ApiResponse<T>>();
        return body!.Data!;
    }

    private async Task<HttpResponseMessage> SendPostAsync(string url, string token, object payload)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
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

    private async Task<string> EnsureTestUserAsync(string email, string fullName, Guid tenantId, Guid schoolId, Guid branchId, bool isPlatformAdmin = false, params SystemRole[] roles)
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
                IsActive = true
            };
            db.DomainUsers.Add(domainUser);
            db.UserTenantMemberships.Add(new UserTenantMembership
            {
                UserId = domainUser.Id,
                TenantId = tenantId,
                PrimaryRole = roles[0],
                IsActive = true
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
                IsActive = true
            };
            var res = await userManager.CreateAsync(appUser, "Password123!");
            Assert.True(res.Succeeded, string.Join("; ", res.Errors.Select(e => e.Description)));

            foreach (var role in roles)
            {
                await userManager.AddToRoleAsync(appUser, role.ToString());
                db.UserScopeGrants.Add(new UserScopeGrant
                {
                    TenantId = tenantId,
                    UserId = domainUser.Id,
                    SchoolId = schoolId,
                    BranchId = branchId,
                    Role = role,
                    IsActive = true
                });
            }
            await db.SaveChangesAsync();
        }

        return await GetTokenAsync(email);
    }

    private async Task<(Guid TemplateId, Guid CritId)> CreatePublishedTemplateAsync(string principalToken, AssessmentTargetType targetType = AssessmentTargetType.Teacher)
    {
        var code = $"T61S-{Guid.NewGuid().ToString("N")[..5].ToUpper()}";
        var createTpl = await SendPostAsync("/api/v1/assessment-templates", principalToken, new CreateTemplateRequest
        {
            Code = code,
            Name = $"Phase 6.1 Sec Rubric {code}",
            Category = targetType == AssessmentTargetType.Student ? "Student" : "Teacher",
            TargetType = targetType,
            TemplateType = TemplateType.Assessment
        });
        createTpl.EnsureSuccessStatusCode();
        var tpl = (await createTpl.Content.ReadFromJsonAsync<ApiResponse<AssessmentTemplateDto>>())!.Data!;
        var versions = await SendGetAsync<List<TemplateVersionDto>>($"/api/v1/assessment-templates/{tpl.Id}/versions", principalToken);
        var verId = versions.First().Id;

        var critResp = await SendPostAsync($"/api/v1/assessment-templates/{tpl.Id}/versions/{verId}/criteria", principalToken, new CreateCriterionRequest
        {
            Code = "CR-1",
            Title = "Pedagogical Standard",
            ResponseType = CriterionResponseType.Rating1To5,
            ScoringMode = CriterionScoringMode.Direct,
            MaxScore = 5,
            Weight = 1,
            IsRequired = true,
            DisplayOrder = 1
        });
        critResp.EnsureSuccessStatusCode();
        var crit = (await critResp.Content.ReadFromJsonAsync<ApiResponse<TemplateCriterionDto>>())!.Data!;

        (await SendPostAsync($"/api/v1/assessment-templates/{tpl.Id}/versions/{verId}/publish", principalToken, new { })).EnsureSuccessStatusCode();
        return (tpl.Id, crit.Id);
    }

    private async Task<(Guid InstanceId, Guid CritId, SchoolDto School, BranchDto Branch)> CreateAndSubmitTeacherAsync(
        string principalToken, string evaluatorToken, string evaluatorEmail = "sana@greenfield.edu.pk")
    {
        var (tplId, critId) = await CreatePublishedTemplateAsync(principalToken);
        var schools = await SendGetAsync<List<SchoolDto>>("/api/v1/schools", principalToken);
        var school = schools.First();
        var branch = school.Branches.First();
        var staff = await SendGetAsync<List<StaffDto>>("/api/v1/staff", principalToken);
        var assignee = staff.First(s => s.Email.Equals(evaluatorEmail, StringComparison.OrdinalIgnoreCase));
        var teacher = staff.First(s => s.Email.Equals("ayesha@greenfield.edu.pk", StringComparison.OrdinalIgnoreCase));
        var today = SchoolDateTimeHelper.GetLocalToday(branch.TimeZoneId);

        var planResp = await SendPostAsync("/api/v1/assessment-assignments", principalToken, new CreateAssignmentPlanRequest
        {
            Title = $"P61 Sec {Guid.NewGuid().ToString("N")[..4]}",
            TemplateId = tplId,
            BranchId = branch.Id,
            AssigneeUserId = assignee.UserId,
            TargetType = "Teacher",
            TargetTeacherUserId = teacher.UserId,
            ExecutionMode = "SingleTarget",
            Frequency = "OneTime",
            StartDate = today,
            DueDaysOffset = 2,
            GenerateImmediateOccurrence = true
        });
        planResp.EnsureSuccessStatusCode();
        var plan = (await planResp.Content.ReadFromJsonAsync<ApiResponse<AssignmentPlanDto>>())!.Data!;

        var tasks = await SendGetAsync<List<TaskDto>>("/api/v1/tasks/my", evaluatorToken);
        var task = tasks.First(t => t.AssignmentPlanId == plan.Id);
        var detail = await SendGetAsync<TaskDetailDto>($"/api/v1/tasks/{task.Id}/details", evaluatorToken);
        var instId = detail.AssessmentInstances.Single().Id;

        (await SendPostAsync($"/api/v1/assessments/{instId}/submit", evaluatorToken, new SubmitAssessmentRequest
        {
            EvaluatorRemarks = "Submitted for security test.",
            Responses = new List<SaveResponseInput> { new() { CriterionId = critId, NumericScore = 4 } }
        })).EnsureSuccessStatusCode();

        return (instId, critId, school, branch);
    }

    [Fact]
    public async Task AllRoles_And_SeparationOfDuties_And_PrivilegedTierEnforcement()
    {
        var principalToken = await GetTokenAsync("nadia@greenfield.edu.pk");
        var seniorCoordToken = await GetTokenAsync("farah@greenfield.edu.pk");
        var coordToken = await GetTokenAsync("sana@greenfield.edu.pk");
        var teacherToken = await GetTokenAsync("ayesha@greenfield.edu.pk");
        var platformAdminToken = await GetTokenAsync("admin@eduscope.app", "Admin@123!");
        var schools = await SendGetAsync<List<SchoolDto>>("/api/v1/schools", principalToken);
        var school = schools.First();
        var branch = school.Branches.First();

        var ownerToken = await EnsureTestUserAsync("owner.p61@greenfield.edu.pk", "Owner P61", school.TenantId, school.Id, branch.Id, false, SystemRole.Owner);
        var academicHeadToken = await EnsureTestUserAsync("acadhead.p61@greenfield.edu.pk", "Academic Head P61", school.TenantId, school.Id, branch.Id, false, SystemRole.AcademicHead);
        var schoolAdminToken = await EnsureTestUserAsync("schooladmin.p61@greenfield.edu.pk", "School Admin P61", school.TenantId, school.Id, branch.Id, false, SystemRole.SchoolAdmin);
        var multiRoleToken = await EnsureTestUserAsync("multirole.p61@greenfield.edu.pk", "Multi Role P61", school.TenantId, school.Id, branch.Id, false, SystemRole.SeniorCoordinator, SystemRole.Principal);
        var paEvaluatorToken = await EnsureTestUserAsync("pa.eval.p61@greenfield.edu.pk", "PA Eval P61", school.TenantId, school.Id, branch.Id, true, SystemRole.PlatformAdmin);

        try
        {
            // Enable TwoTier
            (await SendPutAsync($"/api/v1/schools/{school.Id}/approval-policy", principalToken, new UpdateSchoolApprovalPolicyRequest("TwoTier"))).EnsureSuccessStatusCode();

            var (instId, _, _, _) = await CreateAndSubmitTeacherAsync(principalToken, coordToken);

            // At Tier 1: Coordinator, Teacher, Principal, AcademicHead, SchoolAdmin, Owner, PlatformAdmin CANNOT approve Tier 1
            foreach (var blockedToken in new[] { coordToken, teacherToken, principalToken, academicHeadToken, schoolAdminToken, ownerToken, platformAdminToken })
            {
                var resp = await SendPostAsync($"/api/v1/assessment-reviews/{instId}/approve", blockedToken, new ApproveAssessmentRequest { Remarks = "Bypass attempt" });
                Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
            }

            // Multi-role user (SeniorCoordinator + Principal) approves Tier 1 -> must ONLY advance to Tier 2, NEVER finalize
            var multiT1 = await SendPostAsync($"/api/v1/assessment-reviews/{instId}/approve", multiRoleToken, new ApproveAssessmentRequest { Remarks = "Multi-role T1" });
            multiT1.EnsureSuccessStatusCode();
            var afterT1 = (await multiT1.Content.ReadFromJsonAsync<ApiResponse<AssessmentInstanceDto>>())!.Data!;
            Assert.Equal("UnderReview", afterT1.Status);
            Assert.Equal(2, afterT1.CurrentApprovalTier);

            // Separation of duties: same multi-role user CANNOT approve Tier 2!
            var multiT2Same = await SendPostAsync($"/api/v1/assessment-reviews/{instId}/approve", multiRoleToken, new ApproveAssessmentRequest { Remarks = "Same user T2" });
            Assert.Equal(HttpStatusCode.Forbidden, multiT2Same.StatusCode);

            // At Tier 2: SeniorCoordinator & SchoolAdmin CANNOT approve Tier 2
            Assert.Equal(HttpStatusCode.Forbidden, (await SendPostAsync($"/api/v1/assessment-reviews/{instId}/approve", seniorCoordToken, new ApproveAssessmentRequest())).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await SendPostAsync($"/api/v1/assessment-reviews/{instId}/approve", schoolAdminToken, new ApproveAssessmentRequest())).StatusCode);

            // AcademicHead CAN approve Tier 2
            var acadApprove = await SendPostAsync($"/api/v1/assessment-reviews/{instId}/approve", academicHeadToken, new ApproveAssessmentRequest { Remarks = "AcademicHead T2" });
            acadApprove.EnsureSuccessStatusCode();
            var finalDto = (await acadApprove.Content.ReadFromJsonAsync<ApiResponse<AssessmentInstanceDto>>())!.Data!;
            Assert.Equal("Approved", finalDto.Status);
            Assert.Equal(2, finalDto.ApprovalHistory.Count);

            // Oversight roles (Owner, PlatformAdmin, SchoolAdmin) are read-only under SingleTier as well
            (await SendPutAsync($"/api/v1/schools/{school.Id}/approval-policy", principalToken, new UpdateSchoolApprovalPolicyRequest("SingleTier"))).EnsureSuccessStatusCode();
            var (stInstId, _, _, _) = await CreateAndSubmitTeacherAsync(principalToken, coordToken);
            foreach (var oversightToken in new[] { ownerToken, platformAdminToken, paEvaluatorToken, schoolAdminToken })
            {
                var stApprove = await SendPostAsync($"/api/v1/assessment-reviews/{stInstId}/approve", oversightToken, new ApproveAssessmentRequest());
                Assert.Equal(HttpStatusCode.Forbidden, stApprove.StatusCode);
                var stReturn = await SendPostAsync($"/api/v1/assessment-reviews/{stInstId}/return", oversightToken, new ReturnAssessmentRequest { ReturnReason = "Oversight return attempt" });
                Assert.Equal(HttpStatusCode.Forbidden, stReturn.StatusCode);
            }

            // No Self-Approval / No Self-Return check for an academic reviewer who submitted the assessment
            var (selfInstId, _, _, _) = await CreateAndSubmitTeacherAsync(principalToken, principalToken, "nadia@greenfield.edu.pk");
            var selfApprove = await SendPostAsync($"/api/v1/assessment-reviews/{selfInstId}/approve", principalToken, new ApproveAssessmentRequest());
            Assert.Equal(HttpStatusCode.BadRequest, selfApprove.StatusCode);
            var selfReturn = await SendPostAsync($"/api/v1/assessment-reviews/{selfInstId}/return", principalToken, new ReturnAssessmentRequest { ReturnReason = "Self return" });
            Assert.Equal(HttpStatusCode.BadRequest, selfReturn.StatusCode);
        }
        finally
        {
            await SendPutAsync($"/api/v1/schools/{school.Id}/approval-policy", principalToken, new UpdateSchoolApprovalPolicyRequest("SingleTier"));
        }
    }

    [Fact]
    public async Task SchoolSettingsPolicyApi_AllRoles_InvalidEnum_MissingSchool_And_CrossTenant()
    {
        var principalToken = await GetTokenAsync("nadia@greenfield.edu.pk");
        var platformAdminToken = await GetTokenAsync("admin@eduscope.app", "Admin@123!");
        var seniorCoordToken = await GetTokenAsync("farah@greenfield.edu.pk");
        var hodToken = await GetTokenAsync("kamran@greenfield.edu.pk");
        var coordToken = await GetTokenAsync("sana@greenfield.edu.pk");
        var teacherToken = await GetTokenAsync("ayesha@greenfield.edu.pk");
        var otherTenantToken = await GetTokenAsync("coordinator@beacon.edu.pk");

        var schools = await SendGetAsync<List<SchoolDto>>("/api/v1/schools", principalToken);
        var school = schools.First();
        var branch = school.Branches.First();
        var ownerToken = await EnsureTestUserAsync("owner.p61@greenfield.edu.pk", "Owner P61", school.TenantId, school.Id, branch.Id, false, SystemRole.Owner);
        var schoolAdminToken = await EnsureTestUserAsync("schooladmin.p61@greenfield.edu.pk", "School Admin P61", school.TenantId, school.Id, branch.Id, false, SystemRole.SchoolAdmin);

        try
        {
            // Unauthorized roles get 403
            foreach (var denied in new[] { schoolAdminToken, seniorCoordToken, hodToken, coordToken, teacherToken, otherTenantToken })
            {
                var r = await SendPutAsync($"/api/v1/schools/{school.Id}/approval-policy", denied, new UpdateSchoolApprovalPolicyRequest("TwoTier"));
                Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
            }

            // Unauthenticated gets 401
            var unauth = await _client.PutAsJsonAsync($"/api/v1/schools/{school.Id}/approval-policy", new UpdateSchoolApprovalPolicyRequest("TwoTier"));
            Assert.Equal(HttpStatusCode.Unauthorized, unauth.StatusCode);

            // Invalid enum -> 400; missing/forged school ID -> 404
            Assert.Equal(HttpStatusCode.BadRequest, (await SendPutAsync($"/api/v1/schools/{school.Id}/approval-policy", principalToken, new UpdateSchoolApprovalPolicyRequest("ThreeTier"))).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await SendPutAsync($"/api/v1/schools/{Guid.NewGuid()}/approval-policy", principalToken, new UpdateSchoolApprovalPolicyRequest("TwoTier"))).StatusCode);

            // Owner & PlatformAdmin can update
            (await SendPutAsync($"/api/v1/schools/{school.Id}/approval-policy", ownerToken, new UpdateSchoolApprovalPolicyRequest("TwoTier"))).EnsureSuccessStatusCode();
            var fetched = await SendGetAsync<SchoolDto>($"/api/v1/schools/{school.Id}", principalToken);
            Assert.Equal("TwoTier", fetched.ApprovalMode);

            (await SendPutAsync($"/api/v1/schools/{school.Id}/approval-policy", platformAdminToken, new UpdateSchoolApprovalPolicyRequest("SingleTier"))).EnsureSuccessStatusCode();
            var fetched2 = await SendGetAsync<SchoolDto>($"/api/v1/schools/{school.Id}", principalToken);
            Assert.Equal("SingleTier", fetched2.ApprovalMode);
        }
        finally
        {
            await SendPutAsync($"/api/v1/schools/{school.Id}/approval-policy", principalToken, new UpdateSchoolApprovalPolicyRequest("SingleTier"));
        }
    }

    [Fact]
    public async Task Partial3StudentBatch_And_WeeklyRecurrenceIndependence_And_RealConcurrency()
    {
        var principalToken = await GetTokenAsync("nadia@greenfield.edu.pk");
        var seniorCoordToken = await GetTokenAsync("farah@greenfield.edu.pk");
        var hodToken = await GetTokenAsync("kamran@greenfield.edu.pk");
        var coordToken = await GetTokenAsync("sana@greenfield.edu.pk");

        var schools = await SendGetAsync<List<SchoolDto>>("/api/v1/schools", principalToken);
        var school = schools.First();
        var branch = school.Branches.First();

        try
        {
            (await SendPutAsync($"/api/v1/schools/{school.Id}/approval-policy", principalToken, new UpdateSchoolApprovalPolicyRequest("TwoTier"))).EnsureSuccessStatusCode();

            // 1. Partial 3-student batch: A=Tier2 pending, B=Returned, C=Draft
            var (stuTplId, stuCritId) = await CreatePublishedTemplateAsync(principalToken, AssessmentTargetType.Student);
            var staff = await SendGetAsync<List<StaffDto>>("/api/v1/staff", principalToken);
            var sana = staff.First(s => s.Email == "sana@greenfield.edu.pk");
            var grades = await SendGetAsync<List<GradeClassDto>>("/api/v1/academic/grades", principalToken);
            var grade = grades.First();
            var sections = await SendGetAsync<List<ClassSectionDto>>($"/api/v1/academic/sections?gradeClassId={grade.Id}", principalToken);
            var section = sections.First();
            var sessions = await SendGetAsync<List<AcademicSessionDto>>("/api/v1/academic/sessions", principalToken);
            var curSession = sessions.First(s => s.IsCurrent);

            var tag = Guid.NewGuid().ToString("N")[..4].ToUpper();
            foreach (var (r, n) in new[] { ($"P61-1-{tag}", "Batch A"), ($"P61-2-{tag}", "Batch B"), ($"P61-3-{tag}", "Batch C") })
            {
                (await SendPostAsync("/api/v1/students", principalToken, new CreateStudentRequest
                {
                    RollNumber = r,
                    FullName = n,
                    AcademicSessionId = curSession.Id,
                    ClassSectionId = section.Id
                })).EnsureSuccessStatusCode();
            }

            var today = SchoolDateTimeHelper.GetLocalToday(branch.TimeZoneId);
            var batchPlanResp = await SendPostAsync("/api/v1/assessment-assignments", principalToken, new CreateAssignmentPlanRequest
            {
                Title = $"P61 3Stu {tag}",
                TemplateId = stuTplId,
                BranchId = branch.Id,
                AssigneeUserId = sana.UserId,
                TargetType = "Student",
                GradeClassId = grade.Id,
                ClassSectionId = section.Id,
                ExecutionMode = "PerStudent",
                Frequency = "OneTime",
                StartDate = today,
                DueDaysOffset = 2,
                GenerateImmediateOccurrence = true
            });
            batchPlanResp.EnsureSuccessStatusCode();
            var batchPlan = (await batchPlanResp.Content.ReadFromJsonAsync<ApiResponse<AssignmentPlanDto>>())!.Data!;
            var batchTask = (await SendGetAsync<List<TaskDto>>("/api/v1/tasks/my", coordToken)).First(t => t.AssignmentPlanId == batchPlan.Id);
            var batchDetail = await SendGetAsync<TaskDetailDto>($"/api/v1/tasks/{batchTask.Id}/details", coordToken);
            Assert.True(batchDetail.AssessmentInstances.Count >= 3);

            var stuA = batchDetail.AssessmentInstances[0];
            var stuB = batchDetail.AssessmentInstances[1];
            var stuC = batchDetail.AssessmentInstances[2];

            // Submit A and B; leave C as Draft
            (await SendPostAsync($"/api/v1/assessments/{stuA.Id}/submit", coordToken, new SubmitAssessmentRequest { Responses = new() { new() { CriterionId = stuCritId, NumericScore = 5 } } })).EnsureSuccessStatusCode();
            (await SendPostAsync($"/api/v1/assessments/{stuB.Id}/submit", coordToken, new SubmitAssessmentRequest { Responses = new() { new() { CriterionId = stuCritId, NumericScore = 3 } } })).EnsureSuccessStatusCode();

            // Tier 1 approves A (moves to Tier 2), Tier 1 returns B
            (await SendPostAsync($"/api/v1/assessment-reviews/{stuA.Id}/approve", seniorCoordToken, new ApproveAssessmentRequest { Remarks = "A T1" })).EnsureSuccessStatusCode();
            (await SendPostAsync($"/api/v1/assessment-reviews/{stuB.Id}/return", seniorCoordToken, new ReturnAssessmentRequest { ReturnReason = "B fix" })).EnsureSuccessStatusCode();

            var refreshedBatch = await SendGetAsync<TaskDetailDto>($"/api/v1/tasks/{batchTask.Id}/details", coordToken);
            Assert.Equal("Returned", refreshedBatch.Task.Status);
            Assert.Equal("UnderReview", refreshedBatch.AssessmentInstances.First(i => i.Id == stuA.Id).Status);
            Assert.Equal("Returned", refreshedBatch.AssessmentInstances.First(i => i.Id == stuB.Id).Status);
            Assert.Equal("Draft", refreshedBatch.AssessmentInstances.First(i => i.Id == stuC.Id).Status);

            // 2. Real Concurrency Test: two simultaneous Tier 1 approvals on a single instance
            var (concInstId, _, _, _) = await CreateAndSubmitTeacherAsync(principalToken, coordToken);
            var t1CallA = SendPostAsync($"/api/v1/assessment-reviews/{concInstId}/approve", seniorCoordToken, new ApproveAssessmentRequest { Remarks = "Concurrent A" });
            var t1CallB = SendPostAsync($"/api/v1/assessment-reviews/{concInstId}/approve", hodToken, new ApproveAssessmentRequest { Remarks = "Concurrent B" });
            var results = await Task.WhenAll(t1CallA, t1CallB);

            Assert.Equal(1, results.Count(r => r.StatusCode == HttpStatusCode.OK));
            Assert.Equal(1, results.Count(r => r.StatusCode != HttpStatusCode.OK));

            var concDetail = await SendGetAsync<ReviewDetailDto>($"/api/v1/assessment-reviews/{concInstId}", principalToken);
            Assert.Single(concDetail.ApprovalHistory);
            Assert.Equal("UnderReview", concDetail.Status);
            Assert.Equal(2, concDetail.CurrentApprovalTier);

            // 3. Weekly recurrence independence: Week 1 approved does not affect Week 2
            var (wkTplId, wkCritId) = await CreatePublishedTemplateAsync(principalToken, AssessmentTargetType.Teacher);
            var ayesha = staff.First(s => s.Email == "ayesha@greenfield.edu.pk");
            var wkPlanResp = await SendPostAsync("/api/v1/assessment-assignments", principalToken, new CreateAssignmentPlanRequest
            {
                Title = $"P61 Weekly {tag}",
                TemplateId = wkTplId,
                BranchId = branch.Id,
                AssigneeUserId = sana.UserId,
                TargetType = "Teacher",
                TargetTeacherUserId = ayesha.UserId,
                ExecutionMode = "SingleTarget",
                Frequency = "Weekly",
                StartDate = today,
                DueDaysOffset = 2,
                GenerateImmediateOccurrence = true
            });
            wkPlanResp.EnsureSuccessStatusCode();
            var wkPlan = (await wkPlanResp.Content.ReadFromJsonAsync<ApiResponse<AssignmentPlanDto>>())!.Data!;
            (await SendPostAsync("/api/v1/assessment-assignments/generate-due", principalToken, new GenerateDueOccurrencesRequest { UpToDate = today.AddDays(10) })).EnsureSuccessStatusCode();

            var wkTasks = (await SendGetAsync<List<TaskDto>>("/api/v1/tasks/my", coordToken)).Where(t => t.AssignmentPlanId == wkPlan.Id).OrderBy(t => t.ScheduledDate).ToList();
            Assert.True(wkTasks.Count >= 2);
            var w1Inst = (await SendGetAsync<TaskDetailDto>($"/api/v1/tasks/{wkTasks[0].Id}/details", coordToken)).AssessmentInstances.Single();
            var w2Inst = (await SendGetAsync<TaskDetailDto>($"/api/v1/tasks/{wkTasks[1].Id}/details", coordToken)).AssessmentInstances.Single();

            (await SendPostAsync($"/api/v1/assessments/{w1Inst.Id}/submit", coordToken, new SubmitAssessmentRequest { Responses = new() { new() { CriterionId = wkCritId, NumericScore = 5 } } })).EnsureSuccessStatusCode();
            (await SendPostAsync($"/api/v1/assessment-reviews/{w1Inst.Id}/approve", seniorCoordToken, new ApproveAssessmentRequest { Remarks = "W1 T1" })).EnsureSuccessStatusCode();
            (await SendPostAsync($"/api/v1/assessment-reviews/{w1Inst.Id}/approve", principalToken, new ApproveAssessmentRequest { Remarks = "W1 T2" })).EnsureSuccessStatusCode();

            var w2Detail = await SendGetAsync<TaskDetailDto>($"/api/v1/tasks/{wkTasks[1].Id}/details", coordToken);
            Assert.Equal("Draft", w2Detail.AssessmentInstances.Single().Status);
            Assert.Equal(1, w2Detail.AssessmentInstances.Single().CurrentApprovalTier);
        }
        finally
        {
            await SendPutAsync($"/api/v1/schools/{school.Id}/approval-policy", principalToken, new UpdateSchoolApprovalPolicyRequest("SingleTier"));
        }
    }

    [Fact]
    public async Task PreMigrationUpgrade_PreservesHistoricalRecordsAsSingleTier_And_Idempotent()
    {
        var migDbName = $"EduScope_IT_MigTest_{DateTime.UtcNow:yyyyMMdd_HHmmss}_{Guid.NewGuid().ToString("N")[..6]}";
        DatabaseSafetyGuard.ValidateTestDatabaseName(migDbName);
        var builder = new SqlConnectionStringBuilder(TestConfiguration.Current.SqlServerConnectionString)
        {
            InitialCatalog = migDbName
        };
        var connStr = builder.ConnectionString;

        try
        {
            var options = new DbContextOptionsBuilder<EduScopeDbContext>()
                .UseSqlServer(connStr)
                .Options;

            await using var ctx = new EduScopeDbContext(options);
            var migrator = ctx.GetService<IMigrator>();

            // 1. Migrate ONLY up to pre-Phase-6.1 migration
            await migrator.MigrateAsync("20261119045647_Phase5AssignmentPlansFix");

            // 2. Seed pre-Phase-6.1 Tenant, School, Branch, Template, Plan, Occurrence, and historical AssessmentInstance
            var tenantId = Guid.NewGuid();
            var schoolId = Guid.NewGuid();
            var branchId = Guid.NewGuid();
            var tplId = Guid.NewGuid();
            var verId = Guid.NewGuid();
            var occId = Guid.NewGuid();
            var instId = Guid.NewGuid();
            var userId = Guid.NewGuid();

            await ctx.Database.ExecuteSqlRawAsync(
                "INSERT INTO Tenants (Id, Name, Code, Status, TimeZoneId, CreatedAtUtc, CreatedBy, IsDeleted) VALUES ({0}, 'Hist Org', 'HIST', 1, 'Pakistan Standard Time', GETUTCDATE(), 'test', 0)",
                tenantId);
            await ctx.Database.ExecuteSqlRawAsync(
                "INSERT INTO Schools (Id, TenantId, Name, Code, IsActive, CreatedAtUtc, CreatedBy, IsDeleted) VALUES ({0}, {1}, 'Hist School', 'HS1', 1, GETUTCDATE(), 'test', 0)",
                schoolId, tenantId);
            await ctx.Database.ExecuteSqlRawAsync(
                "INSERT INTO Branches (Id, BranchId, TenantId, SchoolId, Name, Code, TimeZoneId, IsActive, CreatedAtUtc, CreatedBy, IsDeleted) VALUES ({0}, {0}, {1}, {2}, 'Main', 'BR1', 'Pakistan Standard Time', 1, GETUTCDATE(), 'test', 0)",
                branchId, tenantId, schoolId);
            await ctx.Database.ExecuteSqlRawAsync(
                "INSERT INTO AssessmentTemplates (Id, TenantId, Code, Name, Category, TargetType, TemplateType, IsActive, CreatedAtUtc, CreatedBy, IsDeleted) VALUES ({0}, {1}, 'HT-1', 'Hist Tpl', 'Teacher', 1, 1, 1, GETUTCDATE(), 'test', 0)",
                tplId, tenantId);
            await ctx.Database.ExecuteSqlRawAsync(
                "INSERT INTO TemplateVersions (Id, TenantId, TemplateId, VersionNumber, Status, CreatedAtUtc, CreatedBy, IsDeleted) VALUES ({0}, {1}, {2}, 1, 2, GETUTCDATE(), 'test', 0)",
                verId, tenantId, tplId);
            await ctx.Database.ExecuteSqlRawAsync(
                "INSERT INTO TaskOccurrences (Id, TenantId, SchoolId, BranchId, TemplateVersionId, AssigneeUserId, AssigneeName, TargetId, TargetType, TargetName, Title, GradeName, SubjectName, ExecutionMode, Priority, ScheduledDate, DueDate, Status, IdempotencyKey, CreatedAtUtc, CreatedBy, IsDeleted) VALUES ({0}, {1}, {2}, {3}, {4}, {5}, 'Coord', {5}, 1, 'Teacher', 'Hist Task', 'G1', 'Eng', 'SingleTarget', 'Normal', GETUTCDATE(), GETUTCDATE(), 3, {6}, GETUTCDATE(), 'test', 0)",
                occId, tenantId, schoolId, branchId, verId, userId, $"HIST_{occId}");
            await ctx.Database.ExecuteSqlRawAsync(
                "INSERT INTO AssessmentInstances (Id, TenantId, SchoolId, BranchId, TaskOccurrenceId, TemplateVersionId, TargetId, TargetType, TargetDisplayName, EvaluatorUserId, Status, SubmittedAtUtc, CreatedAtUtc, CreatedBy, IsDeleted) VALUES ({0}, {1}, {2}, {3}, {4}, {5}, {6}, 1, 'Historical Teacher', {6}, 2, GETUTCDATE(), GETUTCDATE(), 'test', 0)",
                instId, tenantId, schoolId, branchId, occId, verId, userId);

            // 3. Upgrade to Phase 6.1 and run a second time for idempotency
            await ctx.Database.MigrateAsync();
            await ctx.Database.MigrateAsync();

            var upgradedSchool = await ctx.Schools.IgnoreQueryFilters().FirstAsync(s => s.Id == schoolId);
            Assert.Equal(ApprovalMode.SingleTier, upgradedSchool.ApprovalMode);

            var upgradedInst = await ctx.AssessmentInstances.IgnoreQueryFilters().FirstAsync(a => a.Id == instId);
            Assert.Equal(ApprovalMode.SingleTier, upgradedInst.ApprovalPolicySnapshot);
            Assert.Equal(1, upgradedInst.RequiredApprovalTiers);
            Assert.Equal(1, upgradedInst.CurrentApprovalTier);
            Assert.Equal(AssessmentStatus.Submitted, upgradedInst.Status);
            Assert.Equal("Historical Teacher", upgradedInst.TargetDisplayName);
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
}
