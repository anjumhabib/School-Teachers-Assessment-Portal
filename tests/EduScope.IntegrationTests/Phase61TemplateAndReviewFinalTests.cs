using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using EduScope.Application.Common.Helpers;
using EduScope.Contracts.Academic;
using EduScope.Contracts.Auth;
using EduScope.Contracts.Common;
using EduScope.Contracts.Staff;
using EduScope.Contracts.Tasks;
using EduScope.Contracts.Templates;
using EduScope.Contracts.Tenancy;
using EduScope.Domain.Entities.Identity;
using EduScope.Domain.Enums;
using EduScope.Infrastructure.Identity;
using EduScope.Infrastructure.Persistence;
using EduScope.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EduScope.IntegrationTests;

[Collection(EduScopeTestCollection.Name)]
public class Phase61TemplateAndReviewFinalTests : IClassFixture<EduScopeApiTestFactory>
{
    private readonly EduScopeApiTestFactory _factory;
    private readonly HttpClient _client;

    public Phase61TemplateAndReviewFinalTests(EduScopeApiTestFactory factory)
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
        var code = $"T61F-{Guid.NewGuid().ToString("N")[..5].ToUpper()}";
        var createTpl = await SendPostAsync("/api/v1/assessment-templates", principalToken, new CreateTemplateRequest
        {
            Code = code,
            Name = $"Phase 6.1 Final Rubric {code}",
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

    private async Task<(string TaskId, Guid InstanceId)> CreateAndSubmitTeacherTaskAsync(string principalToken, string evaluatorToken, string evaluatorEmail = "sana@greenfield.edu.pk")
    {
        var (tplId, critId) = await CreatePublishedTemplateAsync(principalToken, AssessmentTargetType.Teacher);
        var schools = await SendGetAsync<List<SchoolDto>>("/api/v1/schools", principalToken);
        var school = schools.First();
        var branch = school.Branches.First();
        var staff = await SendGetAsync<List<StaffDto>>("/api/v1/staff", principalToken);
        var assignee = staff.First(s => s.Email.Equals(evaluatorEmail, StringComparison.OrdinalIgnoreCase));
        var teacher = staff.First(s => s.Email.Equals("ayesha@greenfield.edu.pk", StringComparison.OrdinalIgnoreCase));
        var today = SchoolDateTimeHelper.GetLocalToday(branch.TimeZoneId);

        var planResp = await SendPostAsync("/api/v1/assessment-assignments", principalToken, new CreateAssignmentPlanRequest
        {
            Title = $"P61 Final {Guid.NewGuid().ToString("N")[..5]}",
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
            EvaluatorRemarks = "Submitted for P61 final test",
            Responses = new List<SaveResponseInput> { new() { CriterionId = critId, NumericScore = 4 } }
        })).EnsureSuccessStatusCode();

        return (task.Id, instId);
    }

    [Fact]
    public async Task ReturnAttribution_And_FullPageApprovalHistory_WorkForTier1Tier2SingleTierAndBatchIsolation()
    {
        var principalToken = await GetTokenAsync("nadia@greenfield.edu.pk");
        var seniorCoordToken = await GetTokenAsync("farah@greenfield.edu.pk");
        var hodToken = await GetTokenAsync("kamran@greenfield.edu.pk");
        var coordToken = await GetTokenAsync("sana@greenfield.edu.pk");

        var schools = await SendGetAsync<List<SchoolDto>>("/api/v1/schools", principalToken);
        var school = schools.First();
        var branch = school.Branches.First();
        var acadHeadToken = await EnsureTestUserAsync("acadhead.final61@greenfield.edu.pk", "Dr. Tariq AcademicHead", school.TenantId, school.Id, branch.Id, false, SystemRole.AcademicHead);

        try
        {
            // 1. TwoTier: Tier 1 Return by HOD -> ReturnedByName/Role must reflect HOD, never Principal
            (await SendPutAsync($"/api/v1/schools/{school.Id}/approval-policy", principalToken, new UpdateSchoolApprovalPolicyRequest("TwoTier"))).EnsureSuccessStatusCode();
            var (t1TaskId, t1InstId) = await CreateAndSubmitTeacherTaskAsync(principalToken, coordToken);
            var t1Return = await SendPostAsync($"/api/v1/assessment-reviews/{t1InstId}/return", hodToken, new ReturnAssessmentRequest { ReturnReason = "Need rubric evidence" });
            t1Return.EnsureSuccessStatusCode();

            var t1Detail = await SendGetAsync<TaskDetailDto>($"/api/v1/tasks/{t1TaskId}/details?instanceId={t1InstId}", coordToken);
            var t1Inst = t1Detail.AssessmentInstances.Single();
            Assert.Equal("Returned", t1Inst.Status);
            Assert.NotNull(t1Inst.ReturnedByName);
            Assert.Equal("HOD", t1Inst.ReturnedByRole);
            Assert.Contains(t1Inst.ApprovalHistory, h => h.Decision == "Returned" && h.ApprovalTier == 1);

            // 2. TwoTier: Tier 1 Approve by SeniorCoordinator -> Tier 2 Return by AcademicHead
            var (t2TaskId, t2InstId) = await CreateAndSubmitTeacherTaskAsync(principalToken, coordToken);
            (await SendPostAsync($"/api/v1/assessment-reviews/{t2InstId}/approve", seniorCoordToken, new ApproveAssessmentRequest { Remarks = "Tier 1 ok" })).EnsureSuccessStatusCode();
            (await SendPostAsync($"/api/v1/assessment-reviews/{t2InstId}/return", acadHeadToken, new ReturnAssessmentRequest { ReturnReason = "Tier 2 revision" })).EnsureSuccessStatusCode();

            var t2Detail = await SendGetAsync<TaskDetailDto>($"/api/v1/tasks/{t2TaskId}/details?instanceId={t2InstId}", coordToken);
            var t2Inst = t2Detail.AssessmentInstances.Single();
            Assert.Equal("Returned", t2Inst.Status);
            Assert.Equal("Dr. Tariq AcademicHead", t2Inst.ReturnedByName);
            Assert.Equal("Academic Head", t2Inst.ReturnedByRole);
            Assert.Equal(2, t2Inst.ApprovalHistory.Count);

            // 3. SingleTier: Return by Principal -> ReturnedByRole == "Principal"
            (await SendPutAsync($"/api/v1/schools/{school.Id}/approval-policy", principalToken, new UpdateSchoolApprovalPolicyRequest("SingleTier"))).EnsureSuccessStatusCode();
            var (stTaskId, stInstId) = await CreateAndSubmitTeacherTaskAsync(principalToken, coordToken);
            (await SendPostAsync($"/api/v1/assessment-reviews/{stInstId}/return", principalToken, new ReturnAssessmentRequest { ReturnReason = "Single-tier return" })).EnsureSuccessStatusCode();
            var stDetail = await SendGetAsync<TaskDetailDto>($"/api/v1/tasks/{stTaskId}/details?instanceId={stInstId}", coordToken);
            var stInst = stDetail.AssessmentInstances.Single();
            Assert.Equal("Principal", stInst.ReturnedByRole);

            // 4. Historical fallback: instance with Status=Returned and zero ApprovalHistory has null ReturnedByName/Role
            var (histTaskId, histInstId) = await CreateAndSubmitTeacherTaskAsync(principalToken, coordToken);
            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
                var inst = await db.AssessmentInstances.IgnoreQueryFilters().FirstAsync(x => x.Id == histInstId);
                inst.Status = AssessmentStatus.Returned;
                inst.ReturnReason = "Legacy return";
                await db.SaveChangesAsync();
            }
            var histDetail = await SendGetAsync<TaskDetailDto>($"/api/v1/tasks/{histTaskId}/details?instanceId={histInstId}", coordToken);
            var histInst = histDetail.AssessmentInstances.Single();
            Assert.Null(histInst.ReturnedByName);
            Assert.Null(histInst.ReturnedByRole);

            // 5. Batch Student isolation: returning student A's instance must not leak into student B's ApprovalHistory or ReturnedByName
            var (stuTplId, stuCritId) = await CreatePublishedTemplateAsync(principalToken, AssessmentTargetType.Student);
            var grades = await SendGetAsync<List<GradeClassDto>>("/api/v1/academic/grades", principalToken);
            var grade8 = grades.First(g => g.Name.Contains("8"));
            var staff = await SendGetAsync<List<StaffDto>>("/api/v1/staff?role=Coordinator", principalToken);
            var sana = staff.First(c => c.Email == "sana@greenfield.edu.pk");

            var batchPlanResp = await SendPostAsync("/api/v1/assessment-assignments", principalToken, new CreateAssignmentPlanRequest
            {
                Title = $"P61 Batch Isolation {Guid.NewGuid():N}"[..36],
                TemplateId = stuTplId,
                BranchId = branch.Id,
                AssigneeUserId = sana.UserId,
                GradeClassId = grade8.Id,
                TargetType = "Student",
                ExecutionMode = "PerStudent",
                Frequency = "OneTime",
                StartDate = SchoolDateTimeHelper.GetLocalToday(branch.TimeZoneId),
                DueDaysOffset = 3,
                GenerateImmediateOccurrence = true
            });
            batchPlanResp.EnsureSuccessStatusCode();
            var batchPlan = (await batchPlanResp.Content.ReadFromJsonAsync<ApiResponse<AssignmentPlanDto>>())!.Data!;
            var myTasks = await SendGetAsync<List<TaskDto>>("/api/v1/tasks/my", coordToken);
            var batchTask = myTasks.First(t => t.AssignmentPlanId == batchPlan.Id);

            var batchDetail = await SendGetAsync<TaskDetailDto>($"/api/v1/tasks/{batchTask.Id}/details", coordToken);
            Assert.True(batchDetail.AssessmentInstances.Count >= 2);
            var stuA = batchDetail.AssessmentInstances[0];
            var stuB = batchDetail.AssessmentInstances[1];

            (await SendPostAsync($"/api/v1/assessments/{stuA.Id}/submit", coordToken, new SubmitAssessmentRequest
            {
                EvaluatorRemarks = "Student A",
                Responses = new List<SaveResponseInput> { new() { CriterionId = stuCritId, NumericScore = 3 } }
            })).EnsureSuccessStatusCode();
            (await SendPostAsync($"/api/v1/assessment-reviews/{stuA.Id}/return", principalToken, new ReturnAssessmentRequest { ReturnReason = "Fix student A" })).EnsureSuccessStatusCode();

            var afterReturnBatch = await SendGetAsync<TaskDetailDto>($"/api/v1/tasks/{batchTask.Id}/details", coordToken);
            var updatedA = afterReturnBatch.AssessmentInstances.First(s => s.Id == stuA.Id);
            var updatedB = afterReturnBatch.AssessmentInstances.First(s => s.Id == stuB.Id);
            Assert.Equal("Returned", updatedA.Status);
            Assert.Equal("Principal", updatedA.ReturnedByRole);
            Assert.Single(updatedA.ApprovalHistory);
            Assert.NotEqual("Returned", updatedB.Status);
            Assert.Null(updatedB.ReturnedByName);
            Assert.Empty(updatedB.ApprovalHistory);
        }
        finally
        {
            await SendPutAsync($"/api/v1/schools/{school.Id}/approval-policy", principalToken, new UpdateSchoolApprovalPolicyRequest("SingleTier"));
        }
    }

    [Fact]
    public async Task TemplateBuilder_Checkboxes_ParentPreservation_ScoringModes_HierarchySave_Immutability_And_Permissions()
    {
        var principalToken = await GetTokenAsync("nadia@greenfield.edu.pk");
        var platformAdminToken = await GetTokenAsync("admin@eduscope.app", "Admin@123!");
        var seniorCoordToken = await GetTokenAsync("farah@greenfield.edu.pk");
        var hodToken = await GetTokenAsync("kamran@greenfield.edu.pk");
        var coordToken = await GetTokenAsync("sana@greenfield.edu.pk");
        var teacherToken = await GetTokenAsync("ayesha@greenfield.edu.pk");

        var schools = await SendGetAsync<List<SchoolDto>>("/api/v1/schools", principalToken);
        var school = schools.First();
        var branch = school.Branches.First();
        var ownerToken = await EnsureTestUserAsync("owner.final61@greenfield.edu.pk", "Owner Final61", school.TenantId, school.Id, branch.Id, false, SystemRole.Owner);
        var acadHeadToken = await EnsureTestUserAsync("acadhead.final61@greenfield.edu.pk", "Dr. Tariq AcademicHead", school.TenantId, school.Id, branch.Id, false, SystemRole.AcademicHead);
        var schoolAdminToken = await EnsureTestUserAsync("schooladmin.final61@greenfield.edu.pk", "SchoolAdmin Final61", school.TenantId, school.Id, branch.Id, false, SystemRole.SchoolAdmin);

        // Create template
        var tplResp = await SendPostAsync("/api/v1/assessment-templates", principalToken, new CreateTemplateRequest
        {
            Code = $"TPL-F61-{Guid.NewGuid():N}"[..16],
            Name = "Phase 6.1 Final Template Verification",
            Category = "Academic",
            TargetType = AssessmentTargetType.Teacher,
            TemplateType = TemplateType.Assessment,
            SchoolId = school.Id
        });
        tplResp.EnsureSuccessStatusCode();
        var tpl = (await tplResp.Content.ReadFromJsonAsync<ApiResponse<AssessmentTemplateDto>>())!.Data!;

        var versions = await SendGetAsync<List<TemplateVersionDto>>($"/api/v1/assessment-templates/{tpl.Id}/versions", principalToken);
        var v1 = versions.Single();

        // TPL-03: Create Root Group (NoneGroup) with Informational response type
        var grpResp = await SendPostAsync($"/api/v1/assessment-templates/{tpl.Id}/versions/{v1.Id}/criteria", principalToken, new CreateCriterionRequest
        {
            Code = "G1",
            Title = "Domain Group 1",
            ResponseType = CriterionResponseType.Informational,
            ScoringMode = CriterionScoringMode.Direct, // Must normalize to NoneGroup
            MinScore = 1,
            MaxScore = 5,
            Weight = 2,
            IsRequired = true, // Must normalize to false
            AllowNotApplicable = true,
            RequireRemarks = true,
            RequireEvidence = true
        });
        grpResp.EnsureSuccessStatusCode();
        var grp = (await grpResp.Content.ReadFromJsonAsync<ApiResponse<TemplateCriterionDto>>())!.Data!;
        Assert.Equal(CriterionScoringMode.NoneGroup, grp.ScoringMode);
        Assert.Equal(0m, grp.MinScore);
        Assert.Equal(0m, grp.MaxScore);
        Assert.Equal(0m, grp.Weight);
        Assert.False(grp.IsRequired);

        // TPL-01: Create Root Criterion 2 with IsRequired = false
        var optResp = await SendPostAsync($"/api/v1/assessment-templates/{tpl.Id}/versions/{v1.Id}/criteria", principalToken, new CreateCriterionRequest
        {
            Code = "C2",
            Title = "Optional Direct Criterion",
            ResponseType = CriterionResponseType.Rating1To5,
            ScoringMode = CriterionScoringMode.Direct,
            MinScore = 0,
            MaxScore = 5,
            Weight = 1,
            IsRequired = false,
            AllowNotApplicable = false,
            AllowRemarks = true,
            RequireRemarks = false,
            AllowEvidence = false,
            RequireEvidence = false
        });
        optResp.EnsureSuccessStatusCode();
        var opt = (await optResp.Content.ReadFromJsonAsync<ApiResponse<TemplateCriterionDto>>())!.Data!;
        Assert.False(opt.IsRequired);

        // TPL-02: Create Child under G1 and Grandchild under Child, then edit Child without UpdateParent
        var childResp = await SendPostAsync($"/api/v1/assessment-templates/{tpl.Id}/versions/{v1.Id}/criteria", principalToken, new CreateCriterionRequest
        {
            ParentId = grp.Id,
            Code = "G1.1",
            Title = "Child Criterion",
            ResponseType = CriterionResponseType.Rating1To5,
            ScoringMode = CriterionScoringMode.Direct,
            MinScore = 0,
            MaxScore = 5,
            Weight = 1,
            IsRequired = true
        });
        childResp.EnsureSuccessStatusCode();
        var child = (await childResp.Content.ReadFromJsonAsync<ApiResponse<TemplateCriterionDto>>())!.Data!;
        Assert.Equal(grp.Id, child.ParentId);

        var grandchildResp = await SendPostAsync($"/api/v1/assessment-templates/{tpl.Id}/versions/{v1.Id}/criteria", principalToken, new CreateCriterionRequest
        {
            ParentId = child.Id,
            Code = "G1.1.1",
            Title = "Grandchild Criterion",
            ResponseType = CriterionResponseType.YesNo,
            ScoringMode = CriterionScoringMode.Direct,
            MinScore = 0,
            MaxScore = 1,
            Weight = 1,
            IsRequired = false
        });
        grandchildResp.EnsureSuccessStatusCode();
        var grandchild = (await grandchildResp.Content.ReadFromJsonAsync<ApiResponse<TemplateCriterionDto>>())!.Data!;
        Assert.Equal(child.Id, grandchild.ParentId);

        // Edit Child with ParentId = null and UpdateParent = false (default) -> MUST preserve grp.Id!
        var editChildResp = await SendPutAsync($"/api/v1/assessment-templates/{tpl.Id}/versions/{v1.Id}/criteria/{child.Id}", principalToken, new UpdateCriterionRequest
        {
            ParentId = null,
            UpdateParent = false,
            Code = "G1.1",
            Title = "Child Criterion Edited",
            ResponseType = CriterionResponseType.Rating1To5,
            ScoringMode = CriterionScoringMode.Direct,
            MinScore = 0,
            MaxScore = 5,
            Weight = 1.5m,
            IsRequired = false, // Uncheck Required on edit
            AllowNotApplicable = false,
            AllowRemarks = true,
            RequireRemarks = false,
            AllowEvidence = false,
            RequireEvidence = false
        });
        editChildResp.EnsureSuccessStatusCode();
        var editedChild = (await editChildResp.Content.ReadFromJsonAsync<ApiResponse<TemplateCriterionDto>>())!.Data!;
        Assert.Equal(grp.Id, editedChild.ParentId);
        Assert.False(editedChild.IsRequired);
        Assert.Equal("Child Criterion Edited", editedChild.Title);

        // TPL-04: Role permissions on hierarchy save
        var validHierarchy = new SaveTemplateHierarchyRequest
        {
            Nodes = new List<HierarchyNodeInput>
            {
                new() { CriterionId = opt.Id, ParentId = null, DisplayOrder = 1 },
                new() { CriterionId = grp.Id, ParentId = null, DisplayOrder = 2 },
                new() { CriterionId = child.Id, ParentId = grp.Id, DisplayOrder = 1 },
                new() { CriterionId = grandchild.Id, ParentId = opt.Id, DisplayOrder = 1 } // reparented under opt
            }
        };

        // Non-template roles get 403
        foreach (var denied in new[] { seniorCoordToken, hodToken, coordToken, teacherToken })
        {
            var r = await SendPutAsync($"/api/v1/assessment-templates/{tpl.Id}/versions/{v1.Id}/hierarchy", denied, validHierarchy);
            Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
        }

        // Cycle attempt (making grp child of child) -> 400
        var cycleReq = new SaveTemplateHierarchyRequest
        {
            Nodes = new List<HierarchyNodeInput>
            {
                new() { CriterionId = grp.Id, ParentId = child.Id, DisplayOrder = 1 },
                new() { CriterionId = child.Id, ParentId = grp.Id, DisplayOrder = 1 },
                new() { CriterionId = opt.Id, ParentId = null, DisplayOrder = 2 },
                new() { CriterionId = grandchild.Id, ParentId = child.Id, DisplayOrder = 1 }
            }
        };
        Assert.Equal(HttpStatusCode.BadRequest, (await SendPutAsync($"/api/v1/assessment-templates/{tpl.Id}/versions/{v1.Id}/hierarchy", principalToken, cycleReq)).StatusCode);

        // Valid hierarchy save by AcademicHead -> 200
        var saveOk = await SendPutAsync($"/api/v1/assessment-templates/{tpl.Id}/versions/{v1.Id}/hierarchy", acadHeadToken, validHierarchy);
        saveOk.EnsureSuccessStatusCode();
        var updatedV1 = (await saveOk.Content.ReadFromJsonAsync<ApiResponse<TemplateVersionDto>>())!.Data!;
        Assert.Equal(2, updatedV1.Criteria.Count);
        Assert.Equal(opt.Id, updatedV1.Criteria[0].Id);
        Assert.Equal(grp.Id, updatedV1.Criteria[1].Id);
        Assert.Single(updatedV1.Criteria[0].Children);
        Assert.Equal(grandchild.Id, updatedV1.Criteria[0].Children[0].Id);

        // Publish V1 -> immutable; hierarchy save on published version returns 400
        (await SendPostAsync($"/api/v1/assessment-templates/{tpl.Id}/versions/{v1.Id}/publish", ownerToken, new PublishTemplateVersionRequest { ChangeSummary = "Initial publish" })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.BadRequest, (await SendPutAsync($"/api/v1/assessment-templates/{tpl.Id}/versions/{v1.Id}/hierarchy", schoolAdminToken, validHierarchy)).StatusCode);

        // New Draft V2 can be created and rearranged by PlatformAdmin
        var v2Resp = await SendPostAsync($"/api/v1/assessment-templates/{tpl.Id}/versions/new-version", platformAdminToken, new CreateNewVersionRequest { VersionNotes = "Draft v2" });
        v2Resp.EnsureSuccessStatusCode();
        var v2 = (await v2Resp.Content.ReadFromJsonAsync<ApiResponse<TemplateVersionDto>>())!.Data!;
        Assert.Equal(2, v2.VersionNumber);
        Assert.Equal(TemplateStatus.Draft, v2.Status);
    }
}
