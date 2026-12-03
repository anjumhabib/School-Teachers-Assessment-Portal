using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using EduScope.Application.Common.Helpers;
using EduScope.Contracts.Academic;
using EduScope.Contracts.Auth;
using EduScope.Contracts.Common;
using EduScope.Contracts.Dashboard;
using EduScope.Contracts.Staff;
using EduScope.Contracts.Students;
using EduScope.Contracts.Tasks;
using EduScope.Contracts.Templates;
using EduScope.Contracts.Tenancy;
using EduScope.Domain.Enums;
using EduScope.IntegrationTests.Infrastructure;
using Xunit;

namespace EduScope.IntegrationTests;

[Collection(EduScopeTestCollection.Name)]
public class Phase61MultiTierApprovalIntegrationTests : IClassFixture<EduScopeApiTestFactory>
{
    private readonly HttpClient _client;

    public Phase61MultiTierApprovalIntegrationTests(EduScopeApiTestFactory factory)
    {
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

    private async Task SetSchoolApprovalModeAsync(string principalToken, string mode)
    {
        var schools = await SendGetAsync<List<SchoolDto>>("/api/v1/schools", principalToken);
        var school = schools.First();
        var resp = await SendPutAsync($"/api/v1/schools/{school.Id}/approval-policy", principalToken, new UpdateSchoolApprovalPolicyRequest(mode));
        resp.EnsureSuccessStatusCode();
    }

    private async Task<(Guid TemplateId, Guid CritId)> CreatePublishedSimpleTemplateAsync(string principalToken, AssessmentTargetType targetType)
    {
        var code = $"T61-{Guid.NewGuid().ToString("N")[..5].ToUpper()}";
        var createTpl = await SendPostAsync("/api/v1/assessment-templates", principalToken, new CreateTemplateRequest
        {
            Code = code,
            Name = $"Phase 6.1 Rubric {code}",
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
            Title = "Instructional Clarity",
            ResponseType = CriterionResponseType.Rating1To5,
            ScoringMode = CriterionScoringMode.Direct,
            MaxScore = 5,
            Weight = 1,
            IsRequired = true,
            DisplayOrder = 1
        });
        critResp.EnsureSuccessStatusCode();
        var crit = (await critResp.Content.ReadFromJsonAsync<ApiResponse<TemplateCriterionDto>>())!.Data!;

        var pubResp = await SendPostAsync($"/api/v1/assessment-templates/{tpl.Id}/versions/{verId}/publish", principalToken, new { });
        pubResp.EnsureSuccessStatusCode();

        return (tpl.Id, crit.Id);
    }

    private async Task<(Guid TaskOccurrenceId, Guid InstanceId, Guid CritId)> CreateAndSubmitTeacherAssessmentAsync(
        string principalToken,
        string evaluatorToken,
        string? assigneeEmail = "sana@greenfield.edu.pk")
    {
        var (tplId, critId) = await CreatePublishedSimpleTemplateAsync(principalToken, AssessmentTargetType.Teacher);

        var branches = await SendGetAsync<List<BranchDto>>("/api/v1/branches", principalToken);
        var staff = await SendGetAsync<List<StaffDto>>("/api/v1/staff", principalToken);

        var assignee = staff.First(s => s.Email.Equals(assigneeEmail, StringComparison.OrdinalIgnoreCase));
        var teacher = staff.First(s => s.Email.Equals("ayesha@greenfield.edu.pk", StringComparison.OrdinalIgnoreCase));
        var today = SchoolDateTimeHelper.GetLocalToday(branches.First().TimeZoneId);

        var planResp = await SendPostAsync("/api/v1/assessment-assignments", principalToken, new CreateAssignmentPlanRequest
        {
            Title = $"P61 Eval {Guid.NewGuid().ToString("N")[..4]}",
            TemplateId = tplId,
            BranchId = branches.First().Id,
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
        var createdTask = tasks.First(t => t.AssignmentPlanId == plan.Id);
        var detail = await SendGetAsync<TaskDetailDto>($"/api/v1/tasks/{createdTask.Id}/details", evaluatorToken);

        var instId = detail.AssessmentInstances.First().Id;
        var submitResp = await SendPostAsync($"/api/v1/assessments/{instId}/submit", evaluatorToken, new SubmitAssessmentRequest
        {
            EvaluatorRemarks = "Submitted for Phase 6.1 review.",
            Responses = new List<SaveResponseInput>
            {
                new() { CriterionId = critId, NumericScore = 4, Remarks = "Clear explanation" }
            }
        });
        submitResp.EnsureSuccessStatusCode();

        return (Guid.Parse(detail.Task.Id), instId, critId);
    }

    [Fact]
    public async Task Scenario01_SingleTier_RemainsUnchanged_AndDefault()
    {
        var principalToken = await GetPrincipalTokenAsync();
        var coordToken = await GetCoordinatorTokenAsync();

        await SetSchoolApprovalModeAsync(principalToken, "SingleTier");
        var (_, instId, _) = await CreateAndSubmitTeacherAssessmentAsync(principalToken, coordToken);

        var detail = await SendGetAsync<ReviewDetailDto>($"/api/v1/assessment-reviews/{instId}", principalToken);
        Assert.Equal("SingleTier", detail.ApprovalPolicySnapshot);
        Assert.Equal(1, detail.RequiredApprovalTiers);
        Assert.Equal(1, detail.CurrentApprovalTier);
        Assert.True(detail.CanApproveOrReturn);

        var appResp = await SendPostAsync($"/api/v1/assessment-reviews/{instId}/approve", principalToken,
            new ApproveAssessmentRequest { Remarks = "Single-tier approved." });
        appResp.EnsureSuccessStatusCode();

        var approved = (await appResp.Content.ReadFromJsonAsync<ApiResponse<AssessmentInstanceDto>>())!.Data!;
        Assert.Equal("Approved", approved.Status);
        Assert.NotNull(approved.ApprovedAtUtc);
        Assert.Single(approved.ApprovalHistory);
        Assert.Equal("Approved", approved.ApprovalHistory[0].Decision);
        Assert.Equal(1, approved.ApprovalHistory[0].ApprovalTier);
    }

    [Fact]
    public async Task Scenario02_TwoTier_Tier1Approval_AdvancesToTier2_WithoutFinalizing()
    {
        var principalToken = await GetPrincipalTokenAsync();
        var seniorCoordToken = await GetSeniorCoordinatorTokenAsync();
        var coordToken = await GetCoordinatorTokenAsync();

        try
        {
            await SetSchoolApprovalModeAsync(principalToken, "TwoTier");
            var (_, instId, _) = await CreateAndSubmitTeacherAssessmentAsync(principalToken, coordToken);

            // Tier 1 queue shows item for SeniorCoordinator; Principal does NOT see it as actionable yet
            var tier1Queue = await SendGetAsync<List<PendingReviewDto>>("/api/v1/assessment-reviews", seniorCoordToken);
            var tier1Item = tier1Queue.FirstOrDefault(r => r.AssessmentInstanceId == instId);
            Assert.NotNull(tier1Item);
            Assert.Equal("Awaiting Tier 1 Review", tier1Item!.ApprovalStatusLabel);

            var principalQueueBefore = await SendGetAsync<List<PendingReviewDto>>("/api/v1/assessment-reviews", principalToken);
            Assert.DoesNotContain(principalQueueBefore, r => r.AssessmentInstanceId == instId);

            // Tier 1 approves
            var tier1ApproveResp = await SendPostAsync($"/api/v1/assessment-reviews/{instId}/approve", seniorCoordToken,
                new ApproveAssessmentRequest { Remarks = "Tier 1 looks good." });
            tier1ApproveResp.EnsureSuccessStatusCode();

            var afterTier1 = (await tier1ApproveResp.Content.ReadFromJsonAsync<ApiResponse<AssessmentInstanceDto>>())!.Data!;
            Assert.Equal("UnderReview", afterTier1.Status);
            Assert.Null(afterTier1.ApprovedAtUtc);
            Assert.Equal(2, afterTier1.RequiredApprovalTiers);
            Assert.Equal(2, afterTier1.CurrentApprovalTier);
            Assert.Equal("Awaiting Principal Approval", afterTier1.ApprovalStatusLabel);

            // Now Principal sees it in actionable queue
            var principalQueueAfter = await SendGetAsync<List<PendingReviewDto>>("/api/v1/assessment-reviews", principalToken);
            var tier2Item = principalQueueAfter.FirstOrDefault(r => r.AssessmentInstanceId == instId);
            Assert.NotNull(tier2Item);
            Assert.Equal("Awaiting Principal Approval", tier2Item!.ApprovalStatusLabel);
        }
        finally
        {
            await SetSchoolApprovalModeAsync(principalToken, "SingleTier");
        }
    }

    [Fact]
    public async Task Scenario03_TwoTier_Tier2Approval_FinalizesAssessment()
    {
        var principalToken = await GetPrincipalTokenAsync();
        var hodToken = await GetHodTokenAsync();
        var coordToken = await GetCoordinatorTokenAsync();

        try
        {
            await SetSchoolApprovalModeAsync(principalToken, "TwoTier");
            var (_, instId, _) = await CreateAndSubmitTeacherAssessmentAsync(principalToken, coordToken);

            var t1 = await SendPostAsync($"/api/v1/assessment-reviews/{instId}/approve", hodToken,
                new ApproveAssessmentRequest { Remarks = "HOD Tier 1 sign-off." });
            t1.EnsureSuccessStatusCode();

            var t2 = await SendPostAsync($"/api/v1/assessment-reviews/{instId}/approve", principalToken,
                new ApproveAssessmentRequest { Remarks = "Principal final sign-off." });
            t2.EnsureSuccessStatusCode();

            var finalized = (await t2.Content.ReadFromJsonAsync<ApiResponse<AssessmentInstanceDto>>())!.Data!;
            Assert.Equal("Approved", finalized.Status);
            Assert.NotNull(finalized.ApprovedAtUtc);
            Assert.Equal(2, finalized.ApprovalHistory.Count);
            Assert.Equal(1, finalized.ApprovalHistory[0].ApprovalTier);
            Assert.Equal(2, finalized.ApprovalHistory[1].ApprovalTier);
        }
        finally
        {
            await SetSchoolApprovalModeAsync(principalToken, "SingleTier");
        }
    }

    [Fact]
    public async Task Scenario04_And_05_And_06_And_07_ReturnResubmit_RestartsTiers_And_PreservesAppendOnlyHistory()
    {
        var principalToken = await GetPrincipalTokenAsync();
        var seniorCoordToken = await GetSeniorCoordinatorTokenAsync();
        var coordToken = await GetCoordinatorTokenAsync();

        try
        {
            await SetSchoolApprovalModeAsync(principalToken, "TwoTier");
            var (_, instId, critId) = await CreateAndSubmitTeacherAssessmentAsync(principalToken, coordToken);

            // Cycle 1: Tier 1 Return
            var r1 = await SendPostAsync($"/api/v1/assessment-reviews/{instId}/return", seniorCoordToken,
                new ReturnAssessmentRequest { ReturnReason = "Tier 1: Add more evidence." });
            r1.EnsureSuccessStatusCode();
            var ret1 = (await r1.Content.ReadFromJsonAsync<ApiResponse<AssessmentInstanceDto>>())!.Data!;
            Assert.Equal("Returned", ret1.Status);
            Assert.Equal(1, ret1.CurrentApprovalTier);

            // Coordinator resubmits -> restarts at Tier 1
            var resub1 = await SendPostAsync($"/api/v1/assessments/{instId}/submit", coordToken, new SubmitAssessmentRequest
            {
                EvaluatorRemarks = "Added evidence for Tier 1.",
                Responses = new List<SaveResponseInput> { new() { CriterionId = critId, NumericScore = 5, Remarks = "Updated evidence" } }
            });
            resub1.EnsureSuccessStatusCode();

            // Cycle 2: Tier 1 Approve -> Tier 2 Return
            var a1 = await SendPostAsync($"/api/v1/assessment-reviews/{instId}/approve", seniorCoordToken,
                new ApproveAssessmentRequest { Remarks = "Tier 1 accepted." });
            a1.EnsureSuccessStatusCode();

            var r2 = await SendPostAsync($"/api/v1/assessment-reviews/{instId}/return", principalToken,
                new ReturnAssessmentRequest { ReturnReason = "Tier 2: Clarify score 5." });
            r2.EnsureSuccessStatusCode();
            var ret2 = (await r2.Content.ReadFromJsonAsync<ApiResponse<AssessmentInstanceDto>>())!.Data!;
            Assert.Equal("Returned", ret2.Status);
            Assert.Equal(1, ret2.CurrentApprovalTier);

            // Coordinator resubmits again -> restarts at Tier 1 (Principal cannot skip Tier 1!)
            var resub2 = await SendPostAsync($"/api/v1/assessments/{instId}/submit", coordToken, new SubmitAssessmentRequest
            {
                EvaluatorRemarks = "Clarified score 5.",
                Responses = new List<SaveResponseInput> { new() { CriterionId = critId, NumericScore = 5, Remarks = "Clarified" } }
            });
            resub2.EnsureSuccessStatusCode();

            var skipAttempt = await SendPostAsync($"/api/v1/assessment-reviews/{instId}/approve", principalToken,
                new ApproveAssessmentRequest { Remarks = "Attempted skip" });
            Assert.Equal(HttpStatusCode.Forbidden, skipAttempt.StatusCode);

            // Cycle 3: Tier 1 Approve -> Tier 2 Approve
            (await SendPostAsync($"/api/v1/assessment-reviews/{instId}/approve", seniorCoordToken,
                new ApproveAssessmentRequest { Remarks = "Tier 1 final." })).EnsureSuccessStatusCode();
            (await SendPostAsync($"/api/v1/assessment-reviews/{instId}/approve", principalToken,
                new ApproveAssessmentRequest { Remarks = "Tier 2 final." })).EnsureSuccessStatusCode();

            var finalDetail = await SendGetAsync<ReviewDetailDto>($"/api/v1/assessment-reviews/{instId}", principalToken);
            Assert.Equal("Approved", finalDetail.Status);
            // History: Tier1 Return, Tier1 Approve, Tier2 Return, Tier1 Approve, Tier2 Approve = 5 entries
            Assert.Equal(5, finalDetail.ApprovalHistory.Count);
            Assert.Equal("Returned", finalDetail.ApprovalHistory[0].Decision);
            Assert.Equal("Approved", finalDetail.ApprovalHistory[1].Decision);
            Assert.Equal("Returned", finalDetail.ApprovalHistory[2].Decision);
            Assert.Equal("Approved", finalDetail.ApprovalHistory[3].Decision);
            Assert.Equal("Approved", finalDetail.ApprovalHistory[4].Decision);
        }
        finally
        {
            await SetSchoolApprovalModeAsync(principalToken, "SingleTier");
        }
    }

    [Fact]
    public async Task Scenario08_And_09_PolicySnapshot_ProtectsInProgressAssessments_OnPolicyChange()
    {
        var principalToken = await GetPrincipalTokenAsync();
        var seniorCoordToken = await GetSeniorCoordinatorTokenAsync();
        var coordToken = await GetCoordinatorTokenAsync();

        try
        {
            // Submit under SingleTier, then switch school to TwoTier
            await SetSchoolApprovalModeAsync(principalToken, "SingleTier");
            var (_, singleInstId, _) = await CreateAndSubmitTeacherAssessmentAsync(principalToken, coordToken);

            await SetSchoolApprovalModeAsync(principalToken, "TwoTier");
            var singleDetail = await SendGetAsync<ReviewDetailDto>($"/api/v1/assessment-reviews/{singleInstId}", principalToken);
            Assert.Equal("SingleTier", singleDetail.ApprovalPolicySnapshot);
            Assert.Equal(1, singleDetail.RequiredApprovalTiers);
            Assert.True(singleDetail.CanApproveOrReturn);

            // Submit under TwoTier, return it, switch school to SingleTier, resubmit -> must remain TwoTier!
            var (_, twoTierInstId, critId) = await CreateAndSubmitTeacherAssessmentAsync(principalToken, coordToken);
            (await SendPostAsync($"/api/v1/assessment-reviews/{twoTierInstId}/return", seniorCoordToken,
                new ReturnAssessmentRequest { ReturnReason = "Fix something" })).EnsureSuccessStatusCode();

            await SetSchoolApprovalModeAsync(principalToken, "SingleTier");

            (await SendPostAsync($"/api/v1/assessments/{twoTierInstId}/submit", coordToken, new SubmitAssessmentRequest
            {
                EvaluatorRemarks = "Fixed",
                Responses = new List<SaveResponseInput> { new() { CriterionId = critId, NumericScore = 4 } }
            })).EnsureSuccessStatusCode();

            var twoTierDetail = await SendGetAsync<ReviewDetailDto>($"/api/v1/assessment-reviews/{twoTierInstId}", principalToken);
            Assert.Equal("TwoTier", twoTierDetail.ApprovalPolicySnapshot);
            Assert.Equal(2, twoTierDetail.RequiredApprovalTiers);
            Assert.False(twoTierDetail.CanApproveOrReturn); // Still awaiting Tier 1!
        }
        finally
        {
            await SetSchoolApprovalModeAsync(principalToken, "SingleTier");
        }
    }

    [Fact]
    public async Task Scenario10_And_11_InvalidTierSkipping_And_DuplicateApproval_Rejected()
    {
        var principalToken = await GetPrincipalTokenAsync();
        var seniorCoordToken = await GetSeniorCoordinatorTokenAsync();
        var coordToken = await GetCoordinatorTokenAsync();

        try
        {
            await SetSchoolApprovalModeAsync(principalToken, "TwoTier");
            var (_, instId, _) = await CreateAndSubmitTeacherAssessmentAsync(principalToken, coordToken);

            // Principal cannot approve or return at Tier 1
            var principalSkip = await SendPostAsync($"/api/v1/assessment-reviews/{instId}/approve", principalToken,
                new ApproveAssessmentRequest { Remarks = "Skip" });
            Assert.Equal(HttpStatusCode.Forbidden, principalSkip.StatusCode);

            // Tier 1 approves -> moves to Tier 2
            (await SendPostAsync($"/api/v1/assessment-reviews/{instId}/approve", seniorCoordToken,
                new ApproveAssessmentRequest { Remarks = "T1" })).EnsureSuccessStatusCode();

            // Duplicate Tier 1 approval by SeniorCoordinator is rejected (403 because now at Tier 2)
            var dupTier1 = await SendPostAsync($"/api/v1/assessment-reviews/{instId}/approve", seniorCoordToken,
                new ApproveAssessmentRequest { Remarks = "Dup T1" });
            Assert.Equal(HttpStatusCode.Forbidden, dupTier1.StatusCode);

            // Tier 2 approves -> Final Approved
            (await SendPostAsync($"/api/v1/assessment-reviews/{instId}/approve", principalToken,
                new ApproveAssessmentRequest { Remarks = "T2" })).EnsureSuccessStatusCode();

            // Duplicate Tier 2 approval is rejected (400 BadRequest)
            var dupTier2 = await SendPostAsync($"/api/v1/assessment-reviews/{instId}/approve", principalToken,
                new ApproveAssessmentRequest { Remarks = "Dup T2" });
            Assert.Equal(HttpStatusCode.BadRequest, dupTier2.StatusCode);
        }
        finally
        {
            await SetSchoolApprovalModeAsync(principalToken, "SingleTier");
        }
    }

    [Fact]
    public async Task Scenario12_And_13_NoSelfApproval_And_CrossTenantDenial()
    {
        var principalToken = await GetPrincipalTokenAsync();
        var seniorCoordToken = await GetSeniorCoordinatorTokenAsync();
        var otherTenantToken = await GetOtherTenantCoordTokenAsync();

        try
        {
            await SetSchoolApprovalModeAsync(principalToken, "TwoTier");
            // Assign to Farah (SeniorCoordinator) so she is the evaluator
            var (_, instId, _) = await CreateAndSubmitTeacherAssessmentAsync(principalToken, seniorCoordToken, "farah@greenfield.edu.pk");

            // Farah cannot self-approve Tier 1
            var selfApp = await SendPostAsync($"/api/v1/assessment-reviews/{instId}/approve", seniorCoordToken,
                new ApproveAssessmentRequest { Remarks = "Self" });
            Assert.Equal(HttpStatusCode.BadRequest, selfApp.StatusCode);

            // Cross-tenant user cannot view or approve
            var crossGet = await SendGetRawAsync($"/api/v1/assessment-reviews/{instId}", otherTenantToken);
            Assert.True(crossGet.StatusCode == HttpStatusCode.Forbidden || crossGet.StatusCode == HttpStatusCode.NotFound);
        }
        finally
        {
            await SetSchoolApprovalModeAsync(principalToken, "SingleTier");
        }
    }

    [Fact]
    public async Task Scenario14_StudentBatch_RemainsIndependent_PerStudentInstance()
    {
        var principalToken = await GetPrincipalTokenAsync();
        var seniorCoordToken = await GetSeniorCoordinatorTokenAsync();
        var coordToken = await GetCoordinatorTokenAsync();

        try
        {
            await SetSchoolApprovalModeAsync(principalToken, "TwoTier");
            var (tplId, critId) = await CreatePublishedSimpleTemplateAsync(principalToken, AssessmentTargetType.Student);

            var branches = await SendGetAsync<List<BranchDto>>("/api/v1/branches", principalToken);
            var staff = await SendGetAsync<List<StaffDto>>("/api/v1/staff", principalToken);
            var assignee = staff.First(s => s.Email.Equals("sana@greenfield.edu.pk", StringComparison.OrdinalIgnoreCase));

            var grades = await SendGetAsync<List<GradeClassDto>>("/api/v1/academic/grades", principalToken);
            var grade = grades.First();
            var sections = await SendGetAsync<List<ClassSectionDto>>($"/api/v1/academic/sections?gradeClassId={grade.Id}", principalToken);
            var section = sections.First();
            var sessions = await SendGetAsync<List<AcademicSessionDto>>("/api/v1/academic/sessions", principalToken);
            var currentSession = sessions.First(s => s.IsCurrent);

            var tag = Guid.NewGuid().ToString("N")[..4].ToUpper();
            foreach (var (roll, name) in new[] { ($"P61-A-{tag}", "Batch Student One"), ($"P61-B-{tag}", "Batch Student Two") })
            {
                var stuResp = await SendPostAsync("/api/v1/students", principalToken, new CreateStudentRequest
                {
                    RollNumber = roll,
                    FullName = name,
                    AcademicSessionId = currentSession.Id,
                    ClassSectionId = section.Id
                });
                stuResp.EnsureSuccessStatusCode();
            }

            var today = SchoolDateTimeHelper.GetLocalToday(branches.First().TimeZoneId);

            var planResp = await SendPostAsync("/api/v1/assessment-assignments", principalToken, new CreateAssignmentPlanRequest
            {
                Title = $"P61 Batch {tag}",
                TemplateId = tplId,
                BranchId = branches.First().Id,
                AssigneeUserId = assignee.UserId,
                TargetType = "Student",
                GradeClassId = grade.Id,
                ClassSectionId = section.Id,
                ExecutionMode = "PerStudent",
                Frequency = "OneTime",
                StartDate = today,
                DueDaysOffset = 2,
                GenerateImmediateOccurrence = true
            });
            planResp.EnsureSuccessStatusCode();
            var plan = (await planResp.Content.ReadFromJsonAsync<ApiResponse<AssignmentPlanDto>>())!.Data!;

            var tasks = await SendGetAsync<List<TaskDto>>("/api/v1/tasks/my", coordToken);
            var createdTask = tasks.First(t => t.AssignmentPlanId == plan.Id);
            var detail = await SendGetAsync<TaskDetailDto>($"/api/v1/tasks/{createdTask.Id}/details", coordToken);
            Assert.NotNull(detail);
            Assert.True(detail!.AssessmentInstances.Count >= 2);

            var s1 = detail.AssessmentInstances[0];
            var s2 = detail.AssessmentInstances[1];

            // Submit both students
            (await SendPostAsync($"/api/v1/assessments/{s1.Id}/submit", coordToken, new SubmitAssessmentRequest
            {
                Responses = new List<SaveResponseInput> { new() { CriterionId = critId, NumericScore = 5 } }
            })).EnsureSuccessStatusCode();
            (await SendPostAsync($"/api/v1/assessments/{s2.Id}/submit", coordToken, new SubmitAssessmentRequest
            {
                Responses = new List<SaveResponseInput> { new() { CriterionId = critId, NumericScore = 3 } }
            })).EnsureSuccessStatusCode();

            // Tier 1 approves Student 1 only -> Student 1 moves to Tier 2, Student 2 stays Tier 1
            (await SendPostAsync($"/api/v1/assessment-reviews/{s1.Id}/approve", seniorCoordToken,
                new ApproveAssessmentRequest { Remarks = "S1 Tier 1 OK" })).EnsureSuccessStatusCode();

            var d1 = await SendGetAsync<ReviewDetailDto>($"/api/v1/assessment-reviews/{s1.Id}", principalToken);
            var d2 = await SendGetAsync<ReviewDetailDto>($"/api/v1/assessment-reviews/{s2.Id}", seniorCoordToken);
            Assert.Equal("UnderReview", d1.Status);
            Assert.Equal(2, d1.CurrentApprovalTier);
            Assert.Equal("Submitted", d2.Status);
            Assert.Equal(1, d2.CurrentApprovalTier);

            // Principal approves Student 1 -> Final Approved; Tier 1 returns Student 2 -> Returned
            (await SendPostAsync($"/api/v1/assessment-reviews/{s1.Id}/approve", principalToken,
                new ApproveAssessmentRequest { Remarks = "S1 Final OK" })).EnsureSuccessStatusCode();
            (await SendPostAsync($"/api/v1/assessment-reviews/{s2.Id}/return", seniorCoordToken,
                new ReturnAssessmentRequest { ReturnReason = "S2 needs correction" })).EnsureSuccessStatusCode();

            var d1Final = await SendGetAsync<ReviewDetailDto>($"/api/v1/assessment-reviews/{s1.Id}", principalToken);
            var d2Final = await SendGetAsync<ReviewDetailDto>($"/api/v1/assessment-reviews/{s2.Id}", principalToken);
            Assert.Equal("Approved", d1Final.Status);
            Assert.Equal("Returned", d2Final.Status);
        }
        finally
        {
            await SetSchoolApprovalModeAsync(principalToken, "SingleTier");
        }
    }

    [Fact]
    public async Task Scenario15_And_16_DashboardCounts_And_TeacherIsolation_IgnoreTier1IntermediateApproval()
    {
        var principalToken = await GetPrincipalTokenAsync();
        var seniorCoordToken = await GetSeniorCoordinatorTokenAsync();
        var coordToken = await GetCoordinatorTokenAsync();
        var teacherToken = await GetTeacherTokenAsync();

        try
        {
            var dashBefore = await SendGetAsync<DashboardSummaryDto>("/api/v1/dashboard/summary", principalToken);
            int approvedBefore = dashBefore.PrincipalMetrics!.ApprovedAssessmentsCount;

            await SetSchoolApprovalModeAsync(principalToken, "TwoTier");
            var (_, instId, _) = await CreateAndSubmitTeacherAssessmentAsync(principalToken, coordToken);

            // Tier 1 approves -> UnderReview (Tier 2), NOT Approved
            (await SendPostAsync($"/api/v1/assessment-reviews/{instId}/approve", seniorCoordToken,
                new ApproveAssessmentRequest { Remarks = "Tier 1 OK" })).EnsureSuccessStatusCode();

            // Principal approved count must NOT increment on Tier 1 approval
            var dashMid = await SendGetAsync<DashboardSummaryDto>("/api/v1/dashboard/summary", principalToken);
            Assert.Equal(approvedBefore, dashMid.PrincipalMetrics!.ApprovedAssessmentsCount);

            // Teacher must NOT see intermediate Tier 1 approval as an approved observation
            var teacherObsMid = await SendGetAsync<List<AssessmentInstanceDto>>("/api/v1/assessments", teacherToken);
            Assert.DoesNotContain(teacherObsMid, a => a.Id == instId);

            // Principal approves Tier 2 -> Approved
            (await SendPostAsync($"/api/v1/assessment-reviews/{instId}/approve", principalToken,
                new ApproveAssessmentRequest { Remarks = "Tier 2 Final" })).EnsureSuccessStatusCode();

            var dashAfter = await SendGetAsync<DashboardSummaryDto>("/api/v1/dashboard/summary", principalToken);
            Assert.Equal(approvedBefore + 1, dashAfter.PrincipalMetrics!.ApprovedAssessmentsCount);

            var teacherObsAfter = await SendGetAsync<List<AssessmentInstanceDto>>("/api/v1/assessments", teacherToken);
            Assert.Contains(teacherObsAfter, a => a.Id == instId && a.Status == "Approved");
        }
        finally
        {
            await SetSchoolApprovalModeAsync(principalToken, "SingleTier");
        }
    }
}
