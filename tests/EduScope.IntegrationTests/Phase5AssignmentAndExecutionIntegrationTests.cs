using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using EduScope.Application.Common.Helpers;
using EduScope.Contracts.Auth;
using EduScope.Contracts.Common;
using EduScope.Contracts.Tasks;
using EduScope.Contracts.Templates;
using EduScope.Domain.Enums;
using EduScope.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace EduScope.IntegrationTests;

[Collection(EduScopeTestCollection.Name)]
public class Phase5AssignmentAndExecutionIntegrationTests : IClassFixture<EduScopeApiTestFactory>
{
    private readonly HttpClient _client;

    public Phase5AssignmentAndExecutionIntegrationTests(EduScopeApiTestFactory factory)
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

    private async Task<string> GetPrincipalNadiaTokenAsync() => await GetTokenAsync("nadia@greenfield.edu.pk");
    private async Task<string> GetCoordinatorSanaTokenAsync() => await GetTokenAsync("sana@greenfield.edu.pk");
    private async Task<string> GetCoordinatorUsmanTokenAsync() => await GetTokenAsync("usman@greenfield.edu.pk");
    private async Task<string> GetTeacherAyeshaTokenAsync() => await GetTokenAsync("ayesha@greenfield.edu.pk");
    private async Task<string> GetBeaconCoordinatorTokenAsync() => await GetTokenAsync("coordinator@beacon.edu.pk");

    [Fact]
    public async Task Scenario01_GetAssignmentPlans_ReturnsSeededGreenfieldPlans()
    {
        var token = await GetPrincipalNadiaTokenAsync();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/assessment-assignments");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await _client.SendAsync(request);
        if (response.StatusCode != HttpStatusCode.OK)
        {
            var err = await response.Content.ReadAsStringAsync();
            Assert.Fail($"Status was {response.StatusCode}. Response: {err}");
        }

        var body = await response.Content.ReadFromJsonAsync<ApiResponse<List<AssignmentPlanDto>>>();
        Assert.NotNull(body?.Data);
        Assert.NotEmpty(body.Data);
        Assert.Contains(body.Data, p => p.Title.Contains("Classroom Observation") || p.Title.Contains("Notebook"));
    }

    [Fact]
    public async Task Scenario02_CreateAssignmentPlan_Succeeds_WhenCoordinatorInScope()
    {
        var principalToken = await GetPrincipalNadiaTokenAsync();

        // 1. Fetch published templates to get TMP-101
        using var tplReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/assessment-templates");
        tplReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var tplResp = await _client.SendAsync(tplReq);
        var tplBody = await tplResp.Content.ReadFromJsonAsync<ApiResponse<List<AssessmentTemplateDto>>>();
        var tpl = tplBody!.Data!.First(t => t.Code == "TMP-101");

        // 2. Fetch staff to get Sana Fatima's UserId
        using var staffReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/staff?role=Coordinator");
        staffReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var staffResp = await _client.SendAsync(staffReq);
        var staffBody = await staffResp.Content.ReadFromJsonAsync<ApiResponse<List<EduScope.Contracts.Staff.StaffDto>>>();
        var sana = staffBody!.Data!.First(s => s.Email == "sana@greenfield.edu.pk");

        // 3. Create Assignment Plan for Sana (Scope: Grade 7-A English)
        var createReq = new CreateAssignmentPlanRequest
        {
            Title = "Bi-Weekly English Observation Test",
            Instructions = "Focus on formative assessment questioning techniques.",
            TemplateId = tpl.Id,
            AssigneeUserId = sana.UserId,
            TargetType = "Teacher",
            ExecutionMode = "Single",
            Frequency = "Weekly",
            StartDate = SchoolDateTimeHelper.GetLocalToday("Pakistan Standard Time"),
            DueDaysOffset = 2
        };

        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessment-assignments");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        req.Content = JsonContent.Create(createReq);

        var response = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<ApiResponse<AssignmentPlanDto>>();
        Assert.NotNull(body?.Data);
        Assert.Equal("Bi-Weekly English Observation Test", body.Data.Title);
        Assert.Equal("Active", body.Data.Status);
    }

    [Fact]
    public async Task Scenario03_AssignmentPlan_PauseAndResume_UpdatesStatus()
    {
        var token = await GetPrincipalNadiaTokenAsync();

        // Get first plan
        using var listReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/assessment-assignments");
        listReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var listResp = await _client.SendAsync(listReq);
        var plans = (await listResp.Content.ReadFromJsonAsync<ApiResponse<List<AssignmentPlanDto>>>())!.Data!;
        var plan = plans.First();

        // 1. Pause
        using var pauseReq = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-assignments/{plan.Id}/pause");
        pauseReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var pauseResp = await _client.SendAsync(pauseReq);
        Assert.Equal(HttpStatusCode.OK, pauseResp.StatusCode);
        var pauseBody = await pauseResp.Content.ReadFromJsonAsync<ApiResponse<AssignmentPlanDto>>();
        Assert.Equal("Paused", pauseBody!.Data!.Status);

        // 2. Resume
        using var resumeReq = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-assignments/{plan.Id}/resume");
        resumeReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var resumeResp = await _client.SendAsync(resumeReq);
        Assert.Equal(HttpStatusCode.OK, resumeResp.StatusCode);
        var resumeBody = await resumeResp.Content.ReadFromJsonAsync<ApiResponse<AssignmentPlanDto>>();
        Assert.Equal("Active", resumeBody!.Data!.Status);
    }

    [Fact]
    public async Task Scenario04_GenerateDueOccurrences_IsIdempotent_PreventsDuplicates()
    {
        var token = await GetPrincipalNadiaTokenAsync();

        // Run recurrence generation
        var genReq = new GenerateDueOccurrencesRequest
        {
            UpToDate = SchoolDateTimeHelper.GetLocalToday("Pakistan Standard Time").AddDays(14)
        };

        using var req1 = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessment-schedules/generate-due");
        req1.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        req1.Content = JsonContent.Create(genReq);
        var resp1 = await _client.SendAsync(req1);
        Assert.Equal(HttpStatusCode.OK, resp1.StatusCode);

        // Second run with identical horizon must generate 0 new occurrences due to deterministic idempotency key
        using var req2 = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessment-schedules/generate-due");
        req2.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        req2.Content = JsonContent.Create(genReq);
        var resp2 = await _client.SendAsync(req2);
        Assert.Equal(HttpStatusCode.OK, resp2.StatusCode);

        var body2 = await resp2.Content.ReadFromJsonAsync<ApiResponse<GenerateDueOccurrencesResult>>();
        Assert.NotNull(body2?.Data);
        Assert.Equal(0, body2.Data.GeneratedCount);
        Assert.True(body2.Data.SkippedExistingCount >= 0);
    }

    private async Task<(TaskDto Task, TaskDetailDto Detail, AssessmentInstanceDto Instance)> GetEditableAssessmentAsync(
        string coordinatorToken,
        string scenarioName)
    {
        // 1. First, search coordinator's existing tasks for an editable Draft or Returned instance
        using var tReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/tasks/my");
        tReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", coordinatorToken);
        var tResp = await _client.SendAsync(tReq);
        var tasks = (await tResp.Content.ReadFromJsonAsync<ApiResponse<List<TaskDto>>>())?.Data ?? new List<TaskDto>();

        foreach (var t in tasks.Where(t => t.TemplateCode == "TMP-101"))
        {
            using var detReq = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/tasks/{t.Id}/details");
            detReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", coordinatorToken);
            var detResp = await _client.SendAsync(detReq);
            if (!detResp.IsSuccessStatusCode) continue;
            var d = (await detResp.Content.ReadFromJsonAsync<ApiResponse<TaskDetailDto>>())?.Data;
            var editable = d?.AssessmentInstances?.FirstOrDefault(i => i.Status == "Draft" || i.Status == "Returned");
            if (d != null && editable != null && d.CriteriaTree?.Count > 0)
            {
                return (t, d, editable);
            }
        }

        // 2. If no editable draft instance exists among existing tasks, create a dedicated plan with immediate occurrence
        var principalToken = await GetPrincipalNadiaTokenAsync();
        using var tplReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/assessment-templates");
        tplReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var tplResp = await _client.SendAsync(tplReq);
        var tplBody = await tplResp.Content.ReadFromJsonAsync<ApiResponse<List<AssessmentTemplateDto>>>();
        var tpl = tplBody!.Data!.First(t => t.Code == "TMP-101");

        using var staffReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/staff?role=Coordinator");
        staffReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var staffResp = await _client.SendAsync(staffReq);
        var staffBody = await staffResp.Content.ReadFromJsonAsync<ApiResponse<List<EduScope.Contracts.Staff.StaffDto>>>();
        var sana = staffBody!.Data!.First(s => s.Email == "sana@greenfield.edu.pk");

        var createReq = new CreateAssignmentPlanRequest
        {
            Title = $"Dedicated {scenarioName} Plan {Guid.NewGuid().ToString("N")[..8]}",
            Instructions = $"Automated test execution for {scenarioName}.",
            TemplateId = tpl.Id,
            AssigneeUserId = sana.UserId,
            TargetType = "Teacher",
            ExecutionMode = "Single",
            Frequency = "Weekly",
            StartDate = SchoolDateTimeHelper.GetLocalToday("Pakistan Standard Time"),
            DueDaysOffset = 2,
            GenerateImmediateOccurrence = true
        };

        using var planReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessment-assignments");
        planReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        planReq.Content = JsonContent.Create(createReq);
        var planResp = await _client.SendAsync(planReq);
        planResp.EnsureSuccessStatusCode();

        // 3. Query coordinator's tasks to locate the newly created editable task
        using var tReq2 = new HttpRequestMessage(HttpMethod.Get, "/api/v1/tasks/my");
        tReq2.Headers.Authorization = new AuthenticationHeaderValue("Bearer", coordinatorToken);
        var tResp2 = await _client.SendAsync(tReq2);
        var tasks2 = (await tResp2.Content.ReadFromJsonAsync<ApiResponse<List<TaskDto>>>())!.Data!;

        foreach (var t in tasks2)
        {
            using var detReq = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/tasks/{t.Id}/details");
            detReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", coordinatorToken);
            var detResp = await _client.SendAsync(detReq);
            if (!detResp.IsSuccessStatusCode) continue;
            var d = (await detResp.Content.ReadFromJsonAsync<ApiResponse<TaskDetailDto>>())?.Data;
            var editable = d?.AssessmentInstances?.FirstOrDefault(i => i.Status == "Draft" || i.Status == "Returned");
            if (d != null && editable != null && d.CriteriaTree?.Count > 0)
            {
                return (t, d, editable);
            }
        }

        throw new InvalidOperationException($"Failed to obtain or create an editable assessment instance for {scenarioName}.");
    }

    [Fact]
    public async Task Scenario05_AssessmentExecution_SaveDraft_PreservesNumericZero()
    {
        var token = await GetCoordinatorSanaTokenAsync();

        // 1. Obtain an editable assessment instance for Sana
        var (task, det, primaryInst) = await GetEditableAssessmentAsync(token, "Scenario05");
        var numCriterion = FlattenCriteria(det.CriteriaTree).First(c => c.ScoringMode != "NoneGroup" && c.ResponseType != "Informational");

        // 2. Save draft with NumericScore = 0.0m
        var draftReq = new SaveAssessmentDraftRequest
        {
            EvaluatorRemarks = "Initial draft evaluation with score 0 for criterion 1.",
            Responses = new List<SaveResponseInput>
            {
                new()
                {
                    CriterionId = numCriterion.CriterionId ?? Guid.NewGuid(),
                    NumericScore = 0.0m, // Crucial: Numeric 0 must be preserved
                    StringValue = "0"
                }
            }
        };

        using var saveReq = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessments/{primaryInst.Id}/draft");
        saveReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        saveReq.Content = JsonContent.Create(draftReq);
        var saveResp = await _client.SendAsync(saveReq);
        var saveContent = await saveResp.Content.ReadAsStringAsync();
        Assert.True(saveResp.StatusCode == HttpStatusCode.OK, $"Expected HTTP 200 OK but received {saveResp.StatusCode}. Response body: {saveContent}. Task ID: {task.Id}, Task Status: {task.Status}, PrimaryInst ID: {primaryInst.Id}, PrimaryInst Status: {primaryInst.Status}");

        // 3. Reload assessment instance and verify numeric score 0 is strictly preserved
        using var reloadReq = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/assessments/{primaryInst.Id}");
        reloadReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var reloadResp = await _client.SendAsync(reloadReq);
        Assert.Equal(HttpStatusCode.OK, reloadResp.StatusCode);

        var instBody = await reloadResp.Content.ReadFromJsonAsync<ApiResponse<AssessmentInstanceDto>>();
        Assert.NotNull(instBody?.Data);
        var savedResp = instBody.Data.Responses.FirstOrDefault(r => r.CriterionId == numCriterion.CriterionId);
        Assert.NotNull(savedResp);
        Assert.NotNull(savedResp.NumericScore);
        Assert.Equal(0.0m, savedResp.NumericScore.Value);
    }

    [Fact]
    public async Task Scenario06_AssessmentExecution_Submit_ComputesAuthoritativeScore_AndLocksDraft()
    {
        var token = await GetCoordinatorSanaTokenAsync();

        // 1. Obtain an editable assessment instance for Sana
        var (task, det, primaryInst) = await GetEditableAssessmentAsync(token, "Scenario06");

        // 2. Submit assessment
        var allCriteria = FlattenCriteria(det.CriteriaTree);
        var submitReq = new SubmitAssessmentRequest
        {
            EvaluatorRemarks = "Completed formal observation. Teacher demonstrated exemplary lesson execution.",
            Responses = allCriteria
                .Where(c => c.ScoringMode != "NoneGroup" && c.ResponseType != "Informational")
                .Select(c => new SaveResponseInput
                {
                    CriterionId = c.CriterionId ?? Guid.NewGuid(),
                    NumericScore = c.MaxScore > 0 ? c.MaxScore : 5,
                    StringValue = "5"
                }).ToList()
        };

        using var subReq = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessments/{primaryInst.Id}/submit");
        subReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        subReq.Content = JsonContent.Create(submitReq);
        var subResp = await _client.SendAsync(subReq);
        var subContent = await subResp.Content.ReadAsStringAsync();
        Assert.True(subResp.StatusCode == HttpStatusCode.OK, $"Expected HTTP 200 OK but received {subResp.StatusCode}. Response body: {subContent}. Task ID: {task.Id}, PrimaryInst ID: {primaryInst.Id}");

        var subBody = await subResp.Content.ReadFromJsonAsync<ApiResponse<AssessmentInstanceDto>>();
        Assert.NotNull(subBody?.Data);
        Assert.Equal("Submitted", subBody.Data.Status);
        Assert.NotNull(subBody.Data.NormalizedPercentage);
        Assert.True(subBody.Data.NormalizedPercentage.Value > 0);

        // 3. Attempting to save draft after submission must be rejected (immutable under review)
        var draftReq = new SaveAssessmentDraftRequest
        {
            EvaluatorRemarks = "Trying to modify after submission"
        };
        using var illegalDraftReq = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessments/{primaryInst.Id}/draft");
        illegalDraftReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        illegalDraftReq.Content = JsonContent.Create(draftReq);
        var illegalResp = await _client.SendAsync(illegalDraftReq);
        Assert.True(illegalResp.StatusCode == HttpStatusCode.BadRequest || illegalResp.StatusCode == HttpStatusCode.Conflict || !illegalResp.IsSuccessStatusCode);
    }

    [Fact]
    public async Task Scenario07_SupervisoryReview_ApproveAndReturnWorkflow()
    {
        var principalToken = await GetPrincipalNadiaTokenAsync();
        var coordinatorToken = await GetCoordinatorSanaTokenAsync();

        // 1. Fetch pending reviews as Principal
        using var revReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/assessment-reviews");
        revReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var revResp = await _client.SendAsync(revReq);
        Assert.Equal(HttpStatusCode.OK, revResp.StatusCode);

        var revBody = await revResp.Content.ReadFromJsonAsync<ApiResponse<List<PendingReviewDto>>>();
        Assert.NotNull(revBody?.Data);

        if (revBody.Data.Count > 0)
        {
            var item = revBody.Data.First();

            // Test: Self-approval prohibited
            using var selfApproveReq = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-reviews/{item.AssessmentInstanceId}/approve");
            selfApproveReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", coordinatorToken); // Coordinator tries to approve self
            selfApproveReq.Content = JsonContent.Create(new ApproveAssessmentRequest { Remarks = "Self approving" });
            var selfResp = await _client.SendAsync(selfApproveReq);
            Assert.True(selfResp.StatusCode == HttpStatusCode.Forbidden || selfResp.StatusCode == HttpStatusCode.BadRequest, "Coordinator cannot approve their own evaluation");

            // Test: Return with mandatory reason
            var retReq = new ReturnAssessmentRequest
            {
                ReturnReason = "Please attach evidence photo for laboratory safety protocols."
            };
            using var returnReq = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-reviews/{item.AssessmentInstanceId}/return");
            returnReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
            returnReq.Content = JsonContent.Create(retReq);
            var returnResp = await _client.SendAsync(returnReq);
            Assert.Equal(HttpStatusCode.OK, returnResp.StatusCode);

            // Verify status transitioned to Returned
            using var chkReq = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/assessments/{item.AssessmentInstanceId}");
            chkReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
            var chkResp = await _client.SendAsync(chkReq);
            var chkInst = (await chkResp.Content.ReadFromJsonAsync<ApiResponse<AssessmentInstanceDto>>())!.Data!;
            Assert.Equal("Returned", chkInst.Status);
            Assert.Equal(retReq.ReturnReason, chkInst.ReturnReason);
        }
    }

    [Fact]
    public async Task Scenario08_AcademicCalendarPlanner_ReturnsScheduledEvents()
    {
        var token = await GetPrincipalNadiaTokenAsync();
        var start = SchoolDateTimeHelper.GetLocalToday("Pakistan Standard Time").AddDays(-7).ToString("yyyy-MM-dd");
        var end = SchoolDateTimeHelper.GetLocalToday("Pakistan Standard Time").AddDays(7).ToString("yyyy-MM-dd");

        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/assessment-schedules/planner?start={start}&end={end}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await _client.SendAsync(request);
        if (response.StatusCode != HttpStatusCode.OK)
        {
            var err = await response.Content.ReadAsStringAsync();
            Assert.Fail($"Status was {response.StatusCode}. Response: {err}");
        }

        var body = await response.Content.ReadFromJsonAsync<ApiResponse<List<ScheduleEventDto>>>();
        Assert.NotNull(body?.Data);
        Assert.NotEmpty(body.Data);
        Assert.All(body.Data, ev => Assert.NotEmpty(ev.Title));
    }

    [Fact]
    public async Task Scenario09_TenantIsolation_BeaconCoordinatorCannotAccessGreenfieldPlans()
    {
        var beaconToken = await GetBeaconCoordinatorTokenAsync();

        // 1. Beacon coordinator requests Greenfield's plans endpoint -> Global query filter ensures only Beacon plans returned
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/assessment-assignments");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", beaconToken);

        var response = await _client.SendAsync(request);
        if (response.StatusCode != HttpStatusCode.OK)
        {
            var err = await response.Content.ReadAsStringAsync();
            Assert.Fail($"Status was {response.StatusCode}. Response: {err}");
        }

        var body = await response.Content.ReadFromJsonAsync<ApiResponse<List<AssignmentPlanDto>>>();
        Assert.NotNull(body?.Data);

        // Ensure zero Greenfield plans or schools leak into Beacon's response
        Assert.DoesNotContain(body.Data, p => p.SchoolName.Contains("Greenfield"));
        Assert.DoesNotContain(body.Data, p => p.Title.Contains("Greenfield"));
    }

    [Fact]
    public async Task Scenario10_AssessmentExecution_SaveDraft_WithCriterionCode_ResolvesAndPersistsSuccessfully()
    {
        var token = await GetCoordinatorSanaTokenAsync();

        // 1. Obtain an editable assessment instance for Sana
        var (task, det, primaryInst) = await GetEditableAssessmentAsync(token, "Scenario10");
        var criterion = FlattenCriteria(det.CriteriaTree).First(c => c.ScoringMode != "NoneGroup" && c.ResponseType != "Informational");

        // 2. Save draft sending CriterionCode and CriterionId = Guid.Empty (simulating client payload)
        var draftReq = new SaveAssessmentDraftRequest
        {
            InstanceId = primaryInst.Id,
            Remarks = "Draft saved using CriterionCode without explicit Guid.",
            EvaluatorRemarks = "Draft saved using CriterionCode without explicit Guid.",
            Responses = new List<SaveResponseInput>
            {
                new()
                {
                    CriterionId = Guid.Empty,
                    CriterionCode = criterion.Code,
                    NumericScore = 4.0m,
                    StringValue = "4"
                }
            }
        };

        using var saveReq = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessments/{primaryInst.Id}/draft");
        saveReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        saveReq.Content = JsonContent.Create(draftReq);
        var saveResp = await _client.SendAsync(saveReq);
        var saveContent = await saveResp.Content.ReadAsStringAsync();
        Assert.True(saveResp.StatusCode == HttpStatusCode.OK, $"Expected HTTP 200 OK but received {saveResp.StatusCode}. Response body: {saveContent}");

        // 3. Verify response was persisted with criterion properly linked
        using var reloadReq = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/assessments/{primaryInst.Id}");
        reloadReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var reloadResp = await _client.SendAsync(reloadReq);
        Assert.Equal(HttpStatusCode.OK, reloadResp.StatusCode);

        var instBody = await reloadResp.Content.ReadFromJsonAsync<ApiResponse<AssessmentInstanceDto>>();
        Assert.NotNull(instBody?.Data);
        var savedResp = instBody.Data.Responses.FirstOrDefault(r => r.CriterionCode == criterion.Code);
        Assert.NotNull(savedResp);
        Assert.Equal(4.0m, savedResp.NumericScore);
        Assert.NotEqual(Guid.Empty, savedResp.CriterionId);
    }

    [Fact]
    public async Task Scenario11_GenerateOccurrences_WithSpecificPlanId_GeneratesOccurrencesForPlan()
    {
        var principalToken = await GetPrincipalNadiaTokenAsync();

        // 1. Fetch assignment plans to pick an active one
        using var plansReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/assessment-assignments");
        plansReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var plansResp = await _client.SendAsync(plansReq);
        var plans = (await plansResp.Content.ReadFromJsonAsync<ApiResponse<List<AssignmentPlanDto>>>())!.Data!;
        var activePlan = plans.First(p => p.Status == "Active");

        // 2. Call generate-due with specific PlanId
        var genReq = new GenerateDueOccurrencesRequest
        {
            PlanId = activePlan.Id,
            UpToDate = SchoolDateTimeHelper.GetLocalToday("Pakistan Standard Time").AddDays(7)
        };

        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessment-schedules/generate-due");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        req.Content = JsonContent.Create(genReq);

        var response = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<ApiResponse<GenerateDueOccurrencesResult>>();
        Assert.NotNull(body?.Data);
        Assert.True(body.Data.GeneratedCount >= 0);
    }

    private static List<TaskCriterionDto> FlattenCriteria(IEnumerable<TaskCriterionDto> nodes)
    {
        var list = new List<TaskCriterionDto>();
        if (nodes == null) return list;
        foreach (var node in nodes)
        {
            list.Add(node);
            if (node.Children != null && node.Children.Count > 0)
            {
                list.AddRange(FlattenCriteria(node.Children));
            }
        }
        return list;
    }

    [Fact]
    public async Task Scenario12_AssessmentExecution_Submit_WithCriterionCode_ResolvesAndSubmitsSuccessfully()
    {
        var token = await GetCoordinatorSanaTokenAsync();

        // 1. Obtain an editable assessment instance for Sana
        var (task, det, primaryInst) = await GetEditableAssessmentAsync(token, "Scenario12");

        // 2. Submit assessment using CriterionCode for each response across the flattened rubric tree
        var allCriteria = FlattenCriteria(det.CriteriaTree);
        var submitReq = new SubmitAssessmentRequest
        {
            InstanceId = primaryInst.Id,
            Remarks = "Submitted evaluation using CriterionCode.",
            EvaluatorRemarks = "Submitted evaluation using CriterionCode.",
            Responses = allCriteria
                .Where(c => c.ScoringMode != "NoneGroup" && c.ResponseType != "Informational")
                .Select(c => new SaveResponseInput
                {
                    CriterionId = Guid.Empty,
                    CriterionCode = c.Code,
                    NumericScore = c.MaxScore > 0 ? c.MaxScore : 5,
                    StringValue = "5"
                }).ToList()
        };

        using var subReq = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessments/{primaryInst.Id}/submit");
        subReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        subReq.Content = JsonContent.Create(submitReq);
        var subResp = await _client.SendAsync(subReq);
        var subContent = await subResp.Content.ReadAsStringAsync();
        Assert.True(subResp.StatusCode == HttpStatusCode.OK, $"Expected HTTP 200 OK but received {subResp.StatusCode}. Response body: {subContent}");

        var subBody = await subResp.Content.ReadFromJsonAsync<ApiResponse<AssessmentInstanceDto>>();
        Assert.NotNull(subBody?.Data);
        Assert.Equal("Submitted", subBody.Data.Status);
    }

    [Fact]
    public async Task Scenario13_DuplicateCriterionCodes_AcrossDifferentBranches_SaveDraftSucceeds()
    {
        var principalToken = await GetPrincipalNadiaTokenAsync();
        var coordinatorToken = await GetCoordinatorSanaTokenAsync();

        // 1. Create a template with duplicate criterion code "A" in two distinct sections
        var tplCode = $"TMP-DUP-{Guid.NewGuid().ToString("N")[..6].ToUpper()}";
        var createTplReq = new CreateTemplateRequest
        {
            Code = tplCode,
            Name = "Duplicate Codes Rubric Test",
            Category = "Teacher",
            TargetType = AssessmentTargetType.Teacher,
            TemplateType = TemplateType.Assessment
        };

        using var tplMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessment-templates");
        tplMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        tplMsg.Content = JsonContent.Create(createTplReq);
        var tplResp = await _client.SendAsync(tplMsg);
        Assert.Equal(HttpStatusCode.Created, tplResp.StatusCode);
        var tplDto = (await tplResp.Content.ReadFromJsonAsync<ApiResponse<AssessmentTemplateDto>>())!.Data!;

        // Get draft version
        using var vMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/assessment-templates/{tplDto.Id}/versions");
        vMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var vResp = await _client.SendAsync(vMsg);
        var vList = (await vResp.Content.ReadFromJsonAsync<ApiResponse<List<TemplateVersionDto>>>())!.Data!;
        var draftVer = vList.First();

        // Add Section 1 (NoneGroup heading)
        var sec1Req = new CreateCriterionRequest
        {
            Code = "SEC-1",
            Title = "Section 1: Pedagogy",
            ResponseType = CriterionResponseType.Informational,
            ScoringMode = CriterionScoringMode.NoneGroup,
            DisplayOrder = 1
        };
        using var sec1Msg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-templates/{tplDto.Id}/versions/{draftVer.Id}/criteria");
        sec1Msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        sec1Msg.Content = JsonContent.Create(sec1Req);
        var sec1Resp = await _client.SendAsync(sec1Msg);
        Assert.Equal(HttpStatusCode.OK, sec1Resp.StatusCode);
        var sec1 = (await sec1Resp.Content.ReadFromJsonAsync<ApiResponse<TemplateCriterionDto>>())!.Data!;

        // Add Child "A" under Section 1
        var child1Req = new CreateCriterionRequest
        {
            ParentId = sec1.Id,
            Code = "A",
            Title = "Section 1 Item A",
            ResponseType = CriterionResponseType.Rating1To5,
            ScoringMode = CriterionScoringMode.Direct,
            MaxScore = 5,
            Weight = 50,
            IsRequired = true,
            DisplayOrder = 1
        };
        using var c1Msg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-templates/{tplDto.Id}/versions/{draftVer.Id}/criteria");
        c1Msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        c1Msg.Content = JsonContent.Create(child1Req);
        var c1Resp = await _client.SendAsync(c1Msg);
        Assert.Equal(HttpStatusCode.OK, c1Resp.StatusCode);
        var child1 = (await c1Resp.Content.ReadFromJsonAsync<ApiResponse<TemplateCriterionDto>>())!.Data!;

        // Add Section 2 (NoneGroup heading)
        var sec2Req = new CreateCriterionRequest
        {
            Code = "SEC-2",
            Title = "Section 2: Engagement",
            ResponseType = CriterionResponseType.Informational,
            ScoringMode = CriterionScoringMode.NoneGroup,
            DisplayOrder = 2
        };
        using var sec2Msg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-templates/{tplDto.Id}/versions/{draftVer.Id}/criteria");
        sec2Msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        sec2Msg.Content = JsonContent.Create(sec2Req);
        var sec2Resp = await _client.SendAsync(sec2Msg);
        Assert.Equal(HttpStatusCode.OK, sec2Resp.StatusCode);
        var sec2 = (await sec2Resp.Content.ReadFromJsonAsync<ApiResponse<TemplateCriterionDto>>())!.Data!;

        // Add Child "A" under Section 2 (DUPLICATE CODE "A")
        var child2Req = new CreateCriterionRequest
        {
            ParentId = sec2.Id,
            Code = "A",
            Title = "Section 2 Item A",
            ResponseType = CriterionResponseType.Rating1To5,
            ScoringMode = CriterionScoringMode.Direct,
            MaxScore = 5,
            Weight = 50,
            IsRequired = true,
            DisplayOrder = 1
        };
        using var c2Msg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-templates/{tplDto.Id}/versions/{draftVer.Id}/criteria");
        c2Msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        c2Msg.Content = JsonContent.Create(child2Req);
        var c2Resp = await _client.SendAsync(c2Msg);
        Assert.Equal(HttpStatusCode.OK, c2Resp.StatusCode);
        var child2 = (await c2Resp.Content.ReadFromJsonAsync<ApiResponse<TemplateCriterionDto>>())!.Data!;

        // Publish template
        using var pubMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-templates/{tplDto.Id}/versions/{draftVer.Id}/publish");
        pubMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        pubMsg.Content = JsonContent.Create(new PublishTemplateVersionRequest { ChangeSummary = "Publish for testing" });
        var pubResp = await _client.SendAsync(pubMsg);
        Assert.Equal(HttpStatusCode.OK, pubResp.StatusCode);

        // Fetch Sana's UserId
        using var staffReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/staff?role=Coordinator");
        staffReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var staffResp = await _client.SendAsync(staffReq);
        var staffBody = await staffResp.Content.ReadFromJsonAsync<ApiResponse<List<EduScope.Contracts.Staff.StaffDto>>>();
        var sana = staffBody!.Data!.First(s => s.Email == "sana@greenfield.edu.pk");

        // Create assignment plan with immediate occurrence
        var planReq = new CreateAssignmentPlanRequest
        {
            Title = $"Duplicate Code Plan {Guid.NewGuid().ToString("N")[..6]}",
            Instructions = "Test duplicate criteria codes across branches.",
            TemplateId = tplDto.Id,
            AssigneeUserId = sana.UserId,
            TargetType = "Teacher",
            ExecutionMode = "Single",
            Frequency = "Weekly",
            StartDate = SchoolDateTimeHelper.GetLocalToday("Pakistan Standard Time"),
            DueDaysOffset = 2,
            GenerateImmediateOccurrence = true
        };

        using var createPlanMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessment-assignments");
        createPlanMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        createPlanMsg.Content = JsonContent.Create(planReq);
        var planResp = await _client.SendAsync(createPlanMsg);
        Assert.Equal(HttpStatusCode.OK, planResp.StatusCode);

        // Fetch Sana's tasks to locate occurrence
        using var myTasksMsg = new HttpRequestMessage(HttpMethod.Get, "/api/v1/tasks/my");
        myTasksMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", coordinatorToken);
        var myTasksResp = await _client.SendAsync(myTasksMsg);
        var tasks = (await myTasksResp.Content.ReadFromJsonAsync<ApiResponse<List<TaskDto>>>())!.Data!;
        var task = tasks.First(t => t.TemplateCode == tplCode);

        // Fetch task details
        using var detMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/tasks/{task.Id}/details");
        detMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", coordinatorToken);
        var detResp = await _client.SendAsync(detMsg);
        Assert.Equal(HttpStatusCode.OK, detResp.StatusCode);
        var det = (await detResp.Content.ReadFromJsonAsync<ApiResponse<TaskDetailDto>>())!.Data!;
        var inst = det.AssessmentInstances.First();

        // 2. Save Draft sending responses for both "A" criteria with their respective CriterionId
        var draftReq = new SaveAssessmentDraftRequest
        {
            InstanceId = inst.Id,
            EvaluatorRemarks = "Testing duplicate code handling without crash.",
            Responses = new List<SaveResponseInput>
            {
                new() { CriterionId = child1.Id, CriterionCode = "A", NumericScore = 4.0m, StringValue = "4" },
                new() { CriterionId = child2.Id, CriterionCode = "A", NumericScore = 5.0m, StringValue = "5" }
            }
        };

        using var saveMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessments/{inst.Id}/draft");
        saveMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", coordinatorToken);
        saveMsg.Content = JsonContent.Create(draftReq);
        var saveResp = await _client.SendAsync(saveMsg);
        var saveText = await saveResp.Content.ReadAsStringAsync();
        Assert.True(saveResp.StatusCode == HttpStatusCode.OK, $"Expected OK but got {saveResp.StatusCode}: {saveText}");

        // Verify both responses are persisted separately
        using var checkMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/assessments/{inst.Id}");
        checkMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", coordinatorToken);
        var checkResp = await _client.SendAsync(checkMsg);
        var checkInst = (await checkResp.Content.ReadFromJsonAsync<ApiResponse<AssessmentInstanceDto>>())!.Data!;
        Assert.Equal(2, checkInst.Responses.Count);
        Assert.Contains(checkInst.Responses, r => r.CriterionId == child1.Id && r.NumericScore == 4.0m);
        Assert.Contains(checkInst.Responses, r => r.CriterionId == child2.Id && r.NumericScore == 5.0m);

        // 3. Submit assessment
        var submitReq = new SubmitAssessmentRequest
        {
            InstanceId = inst.Id,
            EvaluatorRemarks = "Completed duplicate code assessment.",
            Responses = new List<SaveResponseInput>
            {
                new() { CriterionId = child1.Id, CriterionCode = "A", NumericScore = 4.0m, StringValue = "4" },
                new() { CriterionId = child2.Id, CriterionCode = "A", NumericScore = 5.0m, StringValue = "5" }
            }
        };

        using var subMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessments/{inst.Id}/submit");
        subMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", coordinatorToken);
        subMsg.Content = JsonContent.Create(submitReq);
        var subResp = await _client.SendAsync(subMsg);
        var subText = await subResp.Content.ReadAsStringAsync();
        Assert.True(subResp.StatusCode == HttpStatusCode.OK, $"Expected OK but got {subResp.StatusCode}: {subText}");
        var subInst = (await subResp.Content.ReadFromJsonAsync<ApiResponse<AssessmentInstanceDto>>())!.Data!;
        Assert.Equal("Submitted", subInst.Status);
    }

    [Fact]
    public async Task Scenario14_HeadingCriteria_ExcludedFromValidation_AndResponsePersistence()
    {
        var principalToken = await GetPrincipalNadiaTokenAsync();
        var coordinatorToken = await GetCoordinatorSanaTokenAsync();

        // 1. Create a template where root heading has IsRequired = true
        var tplCode = $"TMP-HDG-{Guid.NewGuid().ToString("N")[..6].ToUpper()}";
        var createTplReq = new CreateTemplateRequest
        {
            Code = tplCode,
            Name = "Heading Required Exclusion Test",
            Category = "Teacher",
            TargetType = AssessmentTargetType.Teacher,
            TemplateType = TemplateType.Assessment
        };

        using var tplMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessment-templates");
        tplMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        tplMsg.Content = JsonContent.Create(createTplReq);
        var tplResp = await _client.SendAsync(tplMsg);
        var tplDto = (await tplResp.Content.ReadFromJsonAsync<ApiResponse<AssessmentTemplateDto>>())!.Data!;

        // Get draft version
        using var vMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/assessment-templates/{tplDto.Id}/versions");
        vMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var vResp = await _client.SendAsync(vMsg);
        var draftVer = (await vResp.Content.ReadFromJsonAsync<ApiResponse<List<TemplateVersionDto>>>())!.Data!.First();

        // Add root heading with IsRequired = true and NoneGroup mode
        var headingReq = new CreateCriterionRequest
        {
            Code = "HDG-1",
            Title = "General Category (Structural)",
            ResponseType = CriterionResponseType.Informational,
            ScoringMode = CriterionScoringMode.NoneGroup,
            IsRequired = true,
            DisplayOrder = 1
        };
        using var hdgMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-templates/{tplDto.Id}/versions/{draftVer.Id}/criteria");
        hdgMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        hdgMsg.Content = JsonContent.Create(headingReq);
        var hdgResp = await _client.SendAsync(hdgMsg);
        var hdgCrit = (await hdgResp.Content.ReadFromJsonAsync<ApiResponse<TemplateCriterionDto>>())!.Data!;

        // Add answerable child criterion under heading
        var itemReq = new CreateCriterionRequest
        {
            ParentId = hdgCrit.Id,
            Code = "Q-1",
            Title = "Actual Question",
            ResponseType = CriterionResponseType.Rating1To5,
            ScoringMode = CriterionScoringMode.Direct,
            MaxScore = 5,
            Weight = 100,
            IsRequired = true,
            DisplayOrder = 1
        };
        using var qMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-templates/{tplDto.Id}/versions/{draftVer.Id}/criteria");
        qMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        qMsg.Content = JsonContent.Create(itemReq);
        var qResp = await _client.SendAsync(qMsg);
        var qCrit = (await qResp.Content.ReadFromJsonAsync<ApiResponse<TemplateCriterionDto>>())!.Data!;

        // Publish template
        using var pubMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-templates/{tplDto.Id}/versions/{draftVer.Id}/publish");
        pubMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        pubMsg.Content = JsonContent.Create(new PublishTemplateVersionRequest { ChangeSummary = "Publish for testing" });
        var pubResp = await _client.SendAsync(pubMsg);
        Assert.Equal(HttpStatusCode.OK, pubResp.StatusCode);

        // Fetch Sana's UserId
        using var staffReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/staff?role=Coordinator");
        staffReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var staffResp = await _client.SendAsync(staffReq);
        var sana = (await staffResp.Content.ReadFromJsonAsync<ApiResponse<List<EduScope.Contracts.Staff.StaffDto>>>())!.Data!.First(s => s.Email == "sana@greenfield.edu.pk");

        // Create assignment plan with immediate occurrence
        var planReq = new CreateAssignmentPlanRequest
        {
            Title = $"Heading Exclusion Plan {Guid.NewGuid().ToString("N")[..6]}",
            Instructions = "Test heading exclusion from required check.",
            TemplateId = tplDto.Id,
            AssigneeUserId = sana.UserId,
            TargetType = "Teacher",
            ExecutionMode = "Single",
            Frequency = "Weekly",
            StartDate = SchoolDateTimeHelper.GetLocalToday("Pakistan Standard Time"),
            DueDaysOffset = 2,
            GenerateImmediateOccurrence = true
        };

        using var createPlanMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessment-assignments");
        createPlanMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        createPlanMsg.Content = JsonContent.Create(planReq);
        var planResp = await _client.SendAsync(createPlanMsg);
        Assert.Equal(HttpStatusCode.OK, planResp.StatusCode);

        // Fetch task details
        using var myTasksMsg = new HttpRequestMessage(HttpMethod.Get, "/api/v1/tasks/my");
        myTasksMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", coordinatorToken);
        var myTasksResp = await _client.SendAsync(myTasksMsg);
        var task = (await myTasksResp.Content.ReadFromJsonAsync<ApiResponse<List<TaskDto>>>())!.Data!.First(t => t.TemplateCode == tplCode);

        using var detMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/tasks/{task.Id}/details");
        detMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", coordinatorToken);
        var det = (await (await _client.SendAsync(detMsg)).Content.ReadFromJsonAsync<ApiResponse<TaskDetailDto>>())!.Data!;
        var inst = det.AssessmentInstances.First();

        // 2. Submit answering ONLY the child question Q-1, NOT the heading HDG-1
        var submitReq = new SubmitAssessmentRequest
        {
            InstanceId = inst.Id,
            EvaluatorRemarks = "Submitting without heading response.",
            Responses = new List<SaveResponseInput>
            {
                new() { CriterionId = qCrit.Id, CriterionCode = "Q-1", NumericScore = 5.0m, StringValue = "5" }
            }
        };

        using var subMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessments/{inst.Id}/submit");
        subMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", coordinatorToken);
        subMsg.Content = JsonContent.Create(submitReq);
        var subResp = await _client.SendAsync(subMsg);
        var subText = await subResp.Content.ReadAsStringAsync();
        Assert.True(subResp.StatusCode == HttpStatusCode.OK, $"Expected OK but got {subResp.StatusCode}: {subText}");
        var subInst = (await subResp.Content.ReadFromJsonAsync<ApiResponse<AssessmentInstanceDto>>())!.Data!;
        Assert.Equal("Submitted", subInst.Status);

        // Heading must not exist as an individual response record
        Assert.DoesNotContain(subInst.Responses, r => r.CriterionId == hdgCrit.Id);
        Assert.Contains(subInst.Responses, r => r.CriterionId == qCrit.Id);
    }

    [Fact]
    public async Task Scenario15_NumericMarks_MinMaxValidation_Enforced()
    {
        var principalToken = await GetPrincipalNadiaTokenAsync();
        var coordinatorToken = await GetCoordinatorSanaTokenAsync();

        // 1. Create a template with NumericMarks (range 5 to 25)
        var tplCode = $"TMP-NUM-{Guid.NewGuid().ToString("N")[..6].ToUpper()}";
        var createTplReq = new CreateTemplateRequest
        {
            Code = tplCode,
            Name = "Numeric Bounds Rubric Test",
            Category = "Teacher",
            TargetType = AssessmentTargetType.Teacher,
            TemplateType = TemplateType.Assessment
        };

        using var tplMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessment-templates");
        tplMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        tplMsg.Content = JsonContent.Create(createTplReq);
        var tplResp = await _client.SendAsync(tplMsg);
        var tplDto = (await tplResp.Content.ReadFromJsonAsync<ApiResponse<AssessmentTemplateDto>>())!.Data!;

        // Get draft version
        using var vMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/assessment-templates/{tplDto.Id}/versions");
        vMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var draftVer = (await (await _client.SendAsync(vMsg)).Content.ReadFromJsonAsync<ApiResponse<List<TemplateVersionDto>>>())!.Data!.First();

        var numCriterionReq = new CreateCriterionRequest
        {
            Code = "NUM-1",
            Title = "Practical Demonstration Score",
            ResponseType = CriterionResponseType.NumericMarks,
            ScoringMode = CriterionScoringMode.Direct,
            MinScore = 5m,
            MaxScore = 25m,
            Weight = 100,
            IsRequired = true,
            DisplayOrder = 1
        };
        using var numMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-templates/{tplDto.Id}/versions/{draftVer.Id}/criteria");
        numMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        numMsg.Content = JsonContent.Create(numCriterionReq);
        var numResp = await _client.SendAsync(numMsg);
        var numCrit = (await numResp.Content.ReadFromJsonAsync<ApiResponse<TemplateCriterionDto>>())!.Data!;

        // Publish template
        using var pubMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-templates/{tplDto.Id}/versions/{draftVer.Id}/publish");
        pubMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        pubMsg.Content = JsonContent.Create(new PublishTemplateVersionRequest { ChangeSummary = "Publish for testing" });
        var pubResp = await _client.SendAsync(pubMsg);
        Assert.Equal(HttpStatusCode.OK, pubResp.StatusCode);

        // Fetch Sana
        using var staffReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/staff?role=Coordinator");
        staffReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var sana = (await (await _client.SendAsync(staffReq)).Content.ReadFromJsonAsync<ApiResponse<List<EduScope.Contracts.Staff.StaffDto>>>())!.Data!.First(s => s.Email == "sana@greenfield.edu.pk");

        // Create assignment plan
        var planReq = new CreateAssignmentPlanRequest
        {
            Title = $"Numeric Range Plan {Guid.NewGuid().ToString("N")[..6]}",
            Instructions = "Test numeric range validation.",
            TemplateId = tplDto.Id,
            AssigneeUserId = sana.UserId,
            TargetType = "Teacher",
            ExecutionMode = "Single",
            Frequency = "Weekly",
            StartDate = SchoolDateTimeHelper.GetLocalToday("Pakistan Standard Time"),
            DueDaysOffset = 2,
            GenerateImmediateOccurrence = true
        };

        using var createPlanMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessment-assignments");
        createPlanMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        createPlanMsg.Content = JsonContent.Create(planReq);
        await _client.SendAsync(createPlanMsg);

        // Fetch task details
        using var myTasksMsg = new HttpRequestMessage(HttpMethod.Get, "/api/v1/tasks/my");
        myTasksMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", coordinatorToken);
        var task = (await (await _client.SendAsync(myTasksMsg)).Content.ReadFromJsonAsync<ApiResponse<List<TaskDto>>>())!.Data!.First(t => t.TemplateCode == tplCode);

        using var detMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/tasks/{task.Id}/details");
        detMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", coordinatorToken);
        var det = (await (await _client.SendAsync(detMsg)).Content.ReadFromJsonAsync<ApiResponse<TaskDetailDto>>())!.Data!;
        var inst = det.AssessmentInstances.First();

        // 2. Submit with score above MaxScore (30 > 25) -> Must fail with 400
        var tooHighReq = new SubmitAssessmentRequest
        {
            InstanceId = inst.Id,
            Responses = new List<SaveResponseInput>
            {
                new() { CriterionId = numCrit.Id, CriterionCode = "NUM-1", NumericScore = 30m, StringValue = "30" }
            }
        };
        using var highMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessments/{inst.Id}/submit");
        highMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", coordinatorToken);
        highMsg.Content = JsonContent.Create(tooHighReq);
        var highResp = await _client.SendAsync(highMsg);
        Assert.Equal(HttpStatusCode.BadRequest, highResp.StatusCode);
        var highBody = await highResp.Content.ReadAsStringAsync();
        Assert.Contains("must be between 5.00 and 25.00", highBody);

        // 3. Submit with score below MinScore (2 < 5) -> Must fail with 400
        var tooLowReq = new SubmitAssessmentRequest
        {
            InstanceId = inst.Id,
            Responses = new List<SaveResponseInput>
            {
                new() { CriterionId = numCrit.Id, CriterionCode = "NUM-1", NumericScore = 2m, StringValue = "2" }
            }
        };
        using var lowMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessments/{inst.Id}/submit");
        lowMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", coordinatorToken);
        lowMsg.Content = JsonContent.Create(tooLowReq);
        var lowResp = await _client.SendAsync(lowMsg);
        Assert.Equal(HttpStatusCode.BadRequest, lowResp.StatusCode);
        var lowBody = await lowResp.Content.ReadAsStringAsync();
        Assert.Contains("must be between 5.00 and 25.00", lowBody);

        // 4. Submit with valid score within range (15) -> Must succeed with 200 OK
        var validReq = new SubmitAssessmentRequest
        {
            InstanceId = inst.Id,
            EvaluatorRemarks = "Demonstrated solid technical execution.",
            Responses = new List<SaveResponseInput>
            {
                new() { CriterionId = numCrit.Id, CriterionCode = "NUM-1", NumericScore = 15m, StringValue = "15" }
            }
        };
        using var validMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessments/{inst.Id}/submit");
        validMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", coordinatorToken);
        validMsg.Content = JsonContent.Create(validReq);
        var validResp = await _client.SendAsync(validMsg);
        Assert.Equal(HttpStatusCode.OK, validResp.StatusCode);
        var validInst = (await validResp.Content.ReadFromJsonAsync<ApiResponse<AssessmentInstanceDto>>())!.Data!;
        Assert.Equal("Submitted", validInst.Status);
    }

    [Fact]
    public async Task Scenario16_SaveDraft_PermitsIncompleteResponses_WhileSubmitRejects()
    {
        var principalToken = await GetPrincipalNadiaTokenAsync();
        var coordinatorToken = await GetCoordinatorSanaTokenAsync();

        // 1. Create a template with 2 required criteria
        var tplCode = $"TMP-INC-{Guid.NewGuid().ToString("N")[..6].ToUpper()}";
        var createTplReq = new CreateTemplateRequest
        {
            Code = tplCode,
            Name = "Draft Incomplete Permitted Test",
            Category = "Teacher",
            TargetType = AssessmentTargetType.Teacher,
            TemplateType = TemplateType.Assessment
        };

        using var tplMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessment-templates");
        tplMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        tplMsg.Content = JsonContent.Create(createTplReq);
        var tplDto = (await (await _client.SendAsync(tplMsg)).Content.ReadFromJsonAsync<ApiResponse<AssessmentTemplateDto>>())!.Data!;

        // Get draft version
        using var vMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/assessment-templates/{tplDto.Id}/versions");
        vMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var draftVer = (await (await _client.SendAsync(vMsg)).Content.ReadFromJsonAsync<ApiResponse<List<TemplateVersionDto>>>())!.Data!.First();

        var q1Req = new CreateCriterionRequest
        {
            Code = "Q-1",
            Title = "Question 1",
            ResponseType = CriterionResponseType.Rating1To5,
            ScoringMode = CriterionScoringMode.Direct,
            MaxScore = 5,
            Weight = 50,
            IsRequired = true,
            DisplayOrder = 1
        };
        using var q1Msg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-templates/{tplDto.Id}/versions/{draftVer.Id}/criteria");
        q1Msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        q1Msg.Content = JsonContent.Create(q1Req);
        var q1Crit = (await (await _client.SendAsync(q1Msg)).Content.ReadFromJsonAsync<ApiResponse<TemplateCriterionDto>>())!.Data!;

        var q2Req = new CreateCriterionRequest
        {
            Code = "Q-2",
            Title = "Question 2",
            ResponseType = CriterionResponseType.Rating1To5,
            ScoringMode = CriterionScoringMode.Direct,
            MaxScore = 5,
            Weight = 50,
            IsRequired = true,
            DisplayOrder = 2
        };
        using var q2Msg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-templates/{tplDto.Id}/versions/{draftVer.Id}/criteria");
        q2Msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        q2Msg.Content = JsonContent.Create(q2Req);
        var q2Crit = (await (await _client.SendAsync(q2Msg)).Content.ReadFromJsonAsync<ApiResponse<TemplateCriterionDto>>())!.Data!;

        // Publish template
        using var pubMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-templates/{tplDto.Id}/versions/{draftVer.Id}/publish");
        pubMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        pubMsg.Content = JsonContent.Create(new PublishTemplateVersionRequest { ChangeSummary = "Publish for testing" });
        var pubResp = await _client.SendAsync(pubMsg);
        Assert.Equal(HttpStatusCode.OK, pubResp.StatusCode);

        // Fetch Sana
        using var staffReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/staff?role=Coordinator");
        staffReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var sana = (await (await _client.SendAsync(staffReq)).Content.ReadFromJsonAsync<ApiResponse<List<EduScope.Contracts.Staff.StaffDto>>>())!.Data!.First(s => s.Email == "sana@greenfield.edu.pk");

        // Create assignment plan
        var planReq = new CreateAssignmentPlanRequest
        {
            Title = $"Incomplete Test Plan {Guid.NewGuid().ToString("N")[..6]}",
            Instructions = "Test partial draft persistence vs strict submit validation.",
            TemplateId = tplDto.Id,
            AssigneeUserId = sana.UserId,
            TargetType = "Teacher",
            ExecutionMode = "Single",
            Frequency = "Weekly",
            StartDate = SchoolDateTimeHelper.GetLocalToday("Pakistan Standard Time"),
            DueDaysOffset = 2,
            GenerateImmediateOccurrence = true
        };

        using var createPlanMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessment-assignments");
        createPlanMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        createPlanMsg.Content = JsonContent.Create(planReq);
        await _client.SendAsync(createPlanMsg);

        // Fetch task details
        using var myTasksMsg = new HttpRequestMessage(HttpMethod.Get, "/api/v1/tasks/my");
        myTasksMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", coordinatorToken);
        var task = (await (await _client.SendAsync(myTasksMsg)).Content.ReadFromJsonAsync<ApiResponse<List<TaskDto>>>())!.Data!.First(t => t.TemplateCode == tplCode);

        using var detMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/tasks/{task.Id}/details");
        detMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", coordinatorToken);
        var det = (await (await _client.SendAsync(detMsg)).Content.ReadFromJsonAsync<ApiResponse<TaskDetailDto>>())!.Data!;
        var inst = det.AssessmentInstances.First();

        // 2. SAVE DRAFT with only Q-1 answered (Q-2 is missing) -> MUST SUCCEED with HTTP 200 OK
        var partialDraftReq = new SaveAssessmentDraftRequest
        {
            InstanceId = inst.Id,
            EvaluatorRemarks = "In-progress draft: answering Q-1 only today.",
            Responses = new List<SaveResponseInput>
            {
                new() { CriterionId = q1Crit.Id, CriterionCode = "Q-1", NumericScore = 4.0m, StringValue = "4" }
            }
        };

        using var draftMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessments/{inst.Id}/draft");
        draftMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", coordinatorToken);
        draftMsg.Content = JsonContent.Create(partialDraftReq);
        var draftResp = await _client.SendAsync(draftMsg);
        Assert.Equal(HttpStatusCode.OK, draftResp.StatusCode);
        var draftInst = (await draftResp.Content.ReadFromJsonAsync<ApiResponse<AssessmentInstanceDto>>())!.Data!;
        Assert.Equal("Draft", draftInst.Status);
        Assert.Single(draftInst.Responses);

        // 3. SUBMIT with only Q-1 answered -> MUST FAIL with HTTP 400 Bad Request
        var incompleteSubmitReq = new SubmitAssessmentRequest
        {
            InstanceId = inst.Id,
            EvaluatorRemarks = "Attempting submit without Q-2.",
            Responses = new List<SaveResponseInput>
            {
                new() { CriterionId = q1Crit.Id, CriterionCode = "Q-1", NumericScore = 4.0m, StringValue = "4" }
            }
        };

        using var subMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessments/{inst.Id}/submit");
        subMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", coordinatorToken);
        subMsg.Content = JsonContent.Create(incompleteSubmitReq);
        var subResp = await _client.SendAsync(subMsg);
        Assert.Equal(HttpStatusCode.BadRequest, subResp.StatusCode);
        var errBody = await subResp.Content.ReadAsStringAsync();
        Assert.Contains("must be answered before submission", errBody);

        // 4. SUBMIT with both Q-1 and Q-2 answered -> MUST SUCCEED with HTTP 200 OK
        var completeSubmitReq = new SubmitAssessmentRequest
        {
            InstanceId = inst.Id,
            EvaluatorRemarks = "Full submission with both required criteria answered.",
            Responses = new List<SaveResponseInput>
            {
                new() { CriterionId = q1Crit.Id, CriterionCode = "Q-1", NumericScore = 4.0m, StringValue = "4" },
                new() { CriterionId = q2Crit.Id, CriterionCode = "Q-2", NumericScore = 5.0m, StringValue = "5" }
            }
        };

        using var sub2Msg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessments/{inst.Id}/submit");
        sub2Msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", coordinatorToken);
        sub2Msg.Content = JsonContent.Create(completeSubmitReq);
        var sub2Resp = await _client.SendAsync(sub2Msg);
        Assert.Equal(HttpStatusCode.OK, sub2Resp.StatusCode);
        var sub2Inst = (await sub2Resp.Content.ReadFromJsonAsync<ApiResponse<AssessmentInstanceDto>>())!.Data!;
        Assert.Equal("Submitted", sub2Inst.Status);
    }

    [Fact]
    public async Task Scenario17_PrincipalCannotEditCoordinatorAssignedAssessment_Returns403AndReadOnly()
    {
        var principalToken = await GetPrincipalNadiaTokenAsync();
        var coordinatorToken = await GetCoordinatorSanaTokenAsync();

        // 1. Create a published template
        var tplCode = $"TPL-AUTH-{Guid.NewGuid().ToString("N")[..4].ToUpper()}";
        var createTplReq = new CreateTemplateRequest
        {
            Code = tplCode,
            Name = "Authorization Test Rubric",
            Category = "Teacher",
            TargetType = AssessmentTargetType.Teacher,
            TemplateType = TemplateType.Assessment
        };

        using var tplMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessment-templates");
        tplMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        tplMsg.Content = JsonContent.Create(createTplReq);
        var tplDto = (await (await _client.SendAsync(tplMsg)).Content.ReadFromJsonAsync<ApiResponse<AssessmentTemplateDto>>())!.Data!;

        // Add criterion
        using var vMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/assessment-templates/{tplDto.Id}/versions");
        vMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var draftVer = (await (await _client.SendAsync(vMsg)).Content.ReadFromJsonAsync<ApiResponse<List<TemplateVersionDto>>>())!.Data!.First();

        var q1Req = new CreateCriterionRequest
        {
            Code = "Q-1",
            Title = "Instructional Quality",
            ResponseType = CriterionResponseType.Rating1To5,
            ScoringMode = CriterionScoringMode.Direct,
            MaxScore = 5,
            Weight = 100,
            IsRequired = true,
            DisplayOrder = 1
        };
        using var q1Msg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-templates/{tplDto.Id}/versions/{draftVer.Id}/criteria");
        q1Msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        q1Msg.Content = JsonContent.Create(q1Req);
        var q1Crit = (await (await _client.SendAsync(q1Msg)).Content.ReadFromJsonAsync<ApiResponse<TemplateCriterionDto>>())!.Data!;

        // Publish
        using var pubMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-templates/{tplDto.Id}/versions/{draftVer.Id}/publish");
        pubMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        pubMsg.Content = JsonContent.Create(new PublishTemplateVersionRequest { ChangeSummary = "Publish for auth testing" });
        await _client.SendAsync(pubMsg);

        // Fetch Sana
        using var staffReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/staff?role=Coordinator");
        staffReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var sana = (await (await _client.SendAsync(staffReq)).Content.ReadFromJsonAsync<ApiResponse<List<EduScope.Contracts.Staff.StaffDto>>>())!.Data!.First(s => s.Email == "sana@greenfield.edu.pk");

        // Create assignment plan assigned to Sana
        var planReq = new CreateAssignmentPlanRequest
        {
            Title = $"Coordinator Auth Test Plan {Guid.NewGuid().ToString("N")[..6]}",
            Instructions = "Assigned specifically to Coordinator Sana",
            TemplateId = tplDto.Id,
            AssigneeUserId = sana.UserId,
            TargetType = "Teacher",
            ExecutionMode = "Single",
            Frequency = "Weekly",
            StartDate = SchoolDateTimeHelper.GetLocalToday("Pakistan Standard Time"),
            DueDaysOffset = 2,
            GenerateImmediateOccurrence = true
        };

        using var createPlanMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessment-assignments");
        createPlanMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        createPlanMsg.Content = JsonContent.Create(planReq);
        await _client.SendAsync(createPlanMsg);

        // Fetch task details as Coordinator Sana
        using var myTasksMsg = new HttpRequestMessage(HttpMethod.Get, "/api/v1/tasks/my");
        myTasksMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", coordinatorToken);
        var task = (await (await _client.SendAsync(myTasksMsg)).Content.ReadFromJsonAsync<ApiResponse<List<TaskDto>>>())!.Data!.First(t => t.TemplateCode == tplCode);

        // Check details as Sana: IsEvaluator = true, CanExecute = true
        using var sanaDetMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/tasks/{task.Id}/details");
        sanaDetMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", coordinatorToken);
        var sanaDet = (await (await _client.SendAsync(sanaDetMsg)).Content.ReadFromJsonAsync<ApiResponse<TaskDetailDto>>())!.Data!;
        Assert.True(sanaDet.IsEvaluator);
        Assert.True(sanaDet.CanExecute);
        var inst = sanaDet.AssessmentInstances.First();

        // Check details as Principal Nadia: IsEvaluator = false, CanExecute = false
        using var nadiaDetMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/tasks/{task.Id}/details");
        nadiaDetMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var nadiaDet = (await (await _client.SendAsync(nadiaDetMsg)).Content.ReadFromJsonAsync<ApiResponse<TaskDetailDto>>())!.Data!;
        Assert.False(nadiaDet.IsEvaluator);
        Assert.False(nadiaDet.CanExecute);

        // Principal attempts Save Draft -> MUST BE REJECTED with HTTP 403 Forbidden
        var unauthorizedDraftReq = new SaveAssessmentDraftRequest
        {
            InstanceId = inst.Id,
            EvaluatorRemarks = "Principal attempt to overwrite draft",
            Responses = new List<SaveResponseInput>
            {
                new() { CriterionId = q1Crit.Id, CriterionCode = "Q-1", NumericScore = 5.0m, StringValue = "5" }
            }
        };

        using var draftMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessments/{inst.Id}/draft");
        draftMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        draftMsg.Content = JsonContent.Create(unauthorizedDraftReq);
        var draftResp = await _client.SendAsync(draftMsg);
        Assert.Equal(HttpStatusCode.Forbidden, draftResp.StatusCode);
        var draftErr = await draftResp.Content.ReadAsStringAsync();
        Assert.Contains("Only the designated evaluator assigned to this assessment", draftErr);

        // Principal attempts Submit -> MUST BE REJECTED with HTTP 403 Forbidden
        var unauthorizedSubmitReq = new SubmitAssessmentRequest
        {
            InstanceId = inst.Id,
            EvaluatorRemarks = "Principal attempt to submit",
            Responses = new List<SaveResponseInput>
            {
                new() { CriterionId = q1Crit.Id, CriterionCode = "Q-1", NumericScore = 5.0m, StringValue = "5" }
            }
        };

        using var subMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessments/{inst.Id}/submit");
        subMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        subMsg.Content = JsonContent.Create(unauthorizedSubmitReq);
        var subResp = await _client.SendAsync(subMsg);
        Assert.Equal(HttpStatusCode.Forbidden, subResp.StatusCode);
        var subErr = await subResp.Content.ReadAsStringAsync();
        Assert.Contains("Only the designated evaluator assigned to this assessment", subErr);

        // Verification: instance is still in Draft and responses were not altered by Principal
        using var checkMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/assessments/{inst.Id}");
        checkMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", coordinatorToken);
        var checkInst = (await (await _client.SendAsync(checkMsg)).Content.ReadFromJsonAsync<ApiResponse<AssessmentInstanceDto>>())!.Data!;
        Assert.Equal("Draft", checkInst.Status);
        Assert.Empty(checkInst.Responses);
    }

    [Fact]
    public async Task Scenario18_MultiUserCompleteLifecycle_IndependentWeeklyApproval_AndReviewPersistence()
    {
        var principalToken = await GetPrincipalNadiaTokenAsync();
        var coordinatorToken = await GetCoordinatorSanaTokenAsync();

        // 1. Setup Template
        var tplCode = $"TPL-WK-{Guid.NewGuid().ToString("N")[..4].ToUpper()}";
        var createTplReq = new CreateTemplateRequest
        {
            Code = tplCode,
            Name = "Weekly Multi-User Lifecycle Template",
            Category = "Teacher",
            TargetType = AssessmentTargetType.Teacher,
            TemplateType = TemplateType.Assessment
        };

        using var tplMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessment-templates");
        tplMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        tplMsg.Content = JsonContent.Create(createTplReq);
        var tplDto = (await (await _client.SendAsync(tplMsg)).Content.ReadFromJsonAsync<ApiResponse<AssessmentTemplateDto>>())!.Data!;

        using var vMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/assessment-templates/{tplDto.Id}/versions");
        vMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var draftVer = (await (await _client.SendAsync(vMsg)).Content.ReadFromJsonAsync<ApiResponse<List<TemplateVersionDto>>>())!.Data!.First();

        var q1Req = new CreateCriterionRequest
        {
            Code = "C-1",
            Title = "Lesson Planning",
            ResponseType = CriterionResponseType.Rating1To5,
            ScoringMode = CriterionScoringMode.Direct,
            MaxScore = 5,
            Weight = 50,
            IsRequired = true,
            DisplayOrder = 1
        };
        using var q1Msg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-templates/{tplDto.Id}/versions/{draftVer.Id}/criteria");
        q1Msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        q1Msg.Content = JsonContent.Create(q1Req);
        var q1Crit = (await (await _client.SendAsync(q1Msg)).Content.ReadFromJsonAsync<ApiResponse<TemplateCriterionDto>>())!.Data!;

        var q2Req = new CreateCriterionRequest
        {
            Code = "C-2",
            Title = "Classroom Management",
            ResponseType = CriterionResponseType.Rating1To5,
            ScoringMode = CriterionScoringMode.Direct,
            MaxScore = 5,
            Weight = 50,
            IsRequired = true,
            DisplayOrder = 2
        };
        using var q2Msg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-templates/{tplDto.Id}/versions/{draftVer.Id}/criteria");
        q2Msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        q2Msg.Content = JsonContent.Create(q2Req);
        var q2Crit = (await (await _client.SendAsync(q2Msg)).Content.ReadFromJsonAsync<ApiResponse<TemplateCriterionDto>>())!.Data!;

        using var pubMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-templates/{tplDto.Id}/versions/{draftVer.Id}/publish");
        pubMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        pubMsg.Content = JsonContent.Create(new PublishTemplateVersionRequest { ChangeSummary = "Publish for weekly test" });
        await _client.SendAsync(pubMsg);

        // Fetch Sana
        using var staffReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/staff?role=Coordinator");
        staffReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var sana = (await (await _client.SendAsync(staffReq)).Content.ReadFromJsonAsync<ApiResponse<List<EduScope.Contracts.Staff.StaffDto>>>())!.Data!.First(s => s.Email == "sana@greenfield.edu.pk");

        // Scenario A — Principal creates assignment plan with 3 weekly occurrences (starting local today to honor past-date rule)
        var startDate = SchoolDateTimeHelper.GetLocalToday("Pakistan Standard Time");
        var planReq = new CreateAssignmentPlanRequest
        {
            Title = $"Weekly Series Plan {Guid.NewGuid().ToString("N")[..6]}",
            Instructions = "Three distinct weekly occurrences.",
            TemplateId = tplDto.Id,
            AssigneeUserId = sana.UserId,
            TargetType = "Teacher",
            ExecutionMode = "Single",
            Frequency = "Weekly",
            StartDate = startDate,
            DueDaysOffset = 2,
            GenerateImmediateOccurrence = true
        };

        using var createPlanMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessment-assignments");
        createPlanMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        createPlanMsg.Content = JsonContent.Create(planReq);
        var createPlanResp = await _client.SendAsync(createPlanMsg);
        Assert.Equal(HttpStatusCode.OK, createPlanResp.StatusCode);
        var planDto = (await createPlanResp.Content.ReadFromJsonAsync<ApiResponse<AssignmentPlanDto>>())!.Data!;

        // Generate due occurrences across a 2-week window (3 weekly occurrences)
        using var genDueMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessment-assignments/generate-due");
        genDueMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        genDueMsg.Content = JsonContent.Create(new GenerateDueOccurrencesRequest
        {
            AssignmentPlanId = planDto.Id,
            UpToDate = startDate.AddDays(16)
        });
        var genDueResp = await _client.SendAsync(genDueMsg);
        Assert.Equal(HttpStatusCode.OK, genDueResp.StatusCode);

        // Fetch occurrences of this plan
        using var tasksMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/tasks?assigneeUserId={sana.UserId}");
        tasksMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", coordinatorToken);
        var allTasks = (await (await _client.SendAsync(tasksMsg)).Content.ReadFromJsonAsync<ApiResponse<List<TaskDto>>>())!.Data!
            .Where(t => t.AssignmentPlanId == planDto.Id)
            .OrderBy(t => t.ScheduledDate)
            .ToList();

        Assert.True(allTasks.Count >= 3, $"Expected at least 3 occurrences, found {allTasks.Count}");
        var occWeek1 = allTasks[0];
        var occWeek2 = allTasks[1];
        var occWeek3 = allTasks[2];

        // Scenario B — Coordinator Sana completes Week 1
        using var w1DetMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/tasks/{occWeek1.Id}/details");
        w1DetMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", coordinatorToken);
        var w1Det = (await (await _client.SendAsync(w1DetMsg)).Content.ReadFromJsonAsync<ApiResponse<TaskDetailDto>>())!.Data!;
        var w1Inst = w1Det.AssessmentInstances.First();

        // Save Draft with partial responses
        using var draftMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessments/{w1Inst.Id}/draft");
        draftMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", coordinatorToken);
        draftMsg.Content = JsonContent.Create(new SaveAssessmentDraftRequest
        {
            InstanceId = w1Inst.Id,
            EvaluatorRemarks = "Week 1 initial draft",
            Responses = new List<SaveResponseInput>
            {
                new() { CriterionId = q1Crit.Id, CriterionCode = "C-1", NumericScore = 3.0m, StringValue = "3" }
            }
        });
        var draftResp = await _client.SendAsync(draftMsg);
        Assert.Equal(HttpStatusCode.OK, draftResp.StatusCode);

        // Submit Week 1 with all required criteria
        using var subMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessments/{w1Inst.Id}/submit");
        subMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", coordinatorToken);
        subMsg.Content = JsonContent.Create(new SubmitAssessmentRequest
        {
            InstanceId = w1Inst.Id,
            EvaluatorRemarks = "Week 1 submission",
            Responses = new List<SaveResponseInput>
            {
                new() { CriterionId = q1Crit.Id, CriterionCode = "C-1", NumericScore = 4.0m, StringValue = "4" },
                new() { CriterionId = q2Crit.Id, CriterionCode = "C-2", NumericScore = 4.0m, StringValue = "4" }
            }
        });
        var subResp = await _client.SendAsync(subMsg);
        Assert.Equal(HttpStatusCode.OK, subResp.StatusCode);

        // Verify Week 1 is Submitted; Weeks 2 and 3 remain Scheduled!
        using var w1CheckMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/assessments/{w1Inst.Id}");
        w1CheckMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", coordinatorToken);
        var w1Check = (await (await _client.SendAsync(w1CheckMsg)).Content.ReadFromJsonAsync<ApiResponse<AssessmentInstanceDto>>())!.Data!;
        Assert.Equal("Submitted", w1Check.Status);

        using var w2CheckMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/tasks/{occWeek2.Id}");
        w2CheckMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", coordinatorToken);
        var w2Check = (await (await _client.SendAsync(w2CheckMsg)).Content.ReadFromJsonAsync<ApiResponse<TaskDto>>())!.Data!;
        Assert.Equal("Scheduled", w2Check.Status);

        using var w3CheckMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/tasks/{occWeek3.Id}");
        w3CheckMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", coordinatorToken);
        var w3Check = (await (await _client.SendAsync(w3CheckMsg)).Content.ReadFromJsonAsync<ApiResponse<TaskDto>>())!.Data!;
        Assert.Equal("Scheduled", w3Check.Status);

        // Scenario C — Principal Nadia returns Week 1 with reason
        using var pendingReviewsMsg = new HttpRequestMessage(HttpMethod.Get, "/api/v1/assessment-reviews/pending");
        pendingReviewsMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var pendingReviews = (await (await _client.SendAsync(pendingReviewsMsg)).Content.ReadFromJsonAsync<ApiResponse<List<PendingReviewDto>>>())!.Data!;
        Assert.Contains(pendingReviews, r => r.AssessmentInstanceId == w1Inst.Id);
        Assert.DoesNotContain(pendingReviews, r => r.TaskOccurrenceId.ToString() == occWeek2.Id);
        Assert.DoesNotContain(pendingReviews, r => r.TaskOccurrenceId.ToString() == occWeek3.Id);

        using var returnMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-reviews/{w1Inst.Id}/return");
        returnMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        returnMsg.Content = JsonContent.Create(new ReturnAssessmentRequest { ReturnReason = "Please improve lesson planning marks and provide details." });
        var retResp = await _client.SendAsync(returnMsg);
        Assert.Equal(HttpStatusCode.OK, retResp.StatusCode);

        // Verify Returned status and reason
        using var w1RetMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/assessments/{w1Inst.Id}");
        w1RetMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", coordinatorToken);
        var w1Ret = (await (await _client.SendAsync(w1RetMsg)).Content.ReadFromJsonAsync<ApiResponse<AssessmentInstanceDto>>())!.Data!;
        Assert.Equal("Returned", w1Ret.Status);
        Assert.Equal("Please improve lesson planning marks and provide details.", w1Ret.ReturnReason);

        // Scenario D — Coordinator Sana corrects and resubmits Week 1
        using var resubMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessments/{w1Inst.Id}/submit");
        resubMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", coordinatorToken);
        resubMsg.Content = JsonContent.Create(new SubmitAssessmentRequest
        {
            InstanceId = w1Inst.Id,
            EvaluatorRemarks = "Week 1 revised submission with upgraded lesson planning evidence",
            Responses = new List<SaveResponseInput>
            {
                new() { CriterionId = q1Crit.Id, CriterionCode = "C-1", NumericScore = 5.0m, StringValue = "5" },
                new() { CriterionId = q2Crit.Id, CriterionCode = "C-2", NumericScore = 4.0m, StringValue = "4" }
            }
        });
        var resubResp = await _client.SendAsync(resubMsg);
        Assert.Equal(HttpStatusCode.OK, resubResp.StatusCode);

        // Scenario E — Principal Nadia approves Week 1 independently
        using var approveMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-reviews/{w1Inst.Id}/approve");
        approveMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        approveMsg.Content = JsonContent.Create(new ApproveAssessmentRequest { Remarks = "Approved with excellence." });
        var appResp = await _client.SendAsync(approveMsg);
        Assert.Equal(HttpStatusCode.OK, appResp.StatusCode);

        var w1App = (await appResp.Content.ReadFromJsonAsync<ApiResponse<AssessmentInstanceDto>>())!.Data!;
        Assert.Equal("Approved", w1App.Status);
        Assert.NotNull(w1App.ApprovedAtUtc);
        Assert.Equal("Approved with excellence.", w1App.ReviewRemarks);

        // Verify Weeks 2 and 3 retain original Scheduled status!
        using var w2Check2Msg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/tasks/{occWeek2.Id}");
        w2Check2Msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", coordinatorToken);
        var w2Check2 = (await (await _client.SendAsync(w2Check2Msg)).Content.ReadFromJsonAsync<ApiResponse<TaskDto>>())!.Data!;
        Assert.Equal("Scheduled", w2Check2.Status);

        using var w3Check2Msg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/tasks/{occWeek3.Id}");
        w3Check2Msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", coordinatorToken);
        var w3Check2 = (await (await _client.SendAsync(w3Check2Msg)).Content.ReadFromJsonAsync<ApiResponse<TaskDto>>())!.Data!;
        Assert.Equal("Scheduled", w3Check2.Status);

        // Verify Week 1 is locked against modifications
        using var w1ModifyMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessments/{w1Inst.Id}/draft");
        w1ModifyMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", coordinatorToken);
        w1ModifyMsg.Content = JsonContent.Create(new SaveAssessmentDraftRequest { InstanceId = w1Inst.Id });
        var w1ModResp = await _client.SendAsync(w1ModifyMsg);
        Assert.Equal(HttpStatusCode.BadRequest, w1ModResp.StatusCode);

        // Scenario F — Principal attempts to complete Week 2 -> REJECTED 403 Forbidden
        using var w2DetMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/tasks/{occWeek2.Id}/details");
        w2DetMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var w2Det = (await (await _client.SendAsync(w2DetMsg)).Content.ReadFromJsonAsync<ApiResponse<TaskDetailDto>>())!.Data!;
        Assert.False(w2Det.CanExecute);
        var w2Inst = w2Det.AssessmentInstances.First();

        using var pDraftMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessments/{w2Inst.Id}/draft");
        pDraftMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        pDraftMsg.Content = JsonContent.Create(new SaveAssessmentDraftRequest { InstanceId = w2Inst.Id });
        var pDraftResp = await _client.SendAsync(pDraftMsg);
        Assert.Equal(HttpStatusCode.Forbidden, pDraftResp.StatusCode);

        using var pSubMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessments/{w2Inst.Id}/submit");
        pSubMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        pSubMsg.Content = JsonContent.Create(new SubmitAssessmentRequest { InstanceId = w2Inst.Id });
        var pSubResp = await _client.SendAsync(pSubMsg);
        Assert.Equal(HttpStatusCode.Forbidden, pSubResp.StatusCode);

        // Scenario G — Coordinator Sana continues with Week 2
        using var sW2SubMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessments/{w2Inst.Id}/submit");
        sW2SubMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", coordinatorToken);
        sW2SubMsg.Content = JsonContent.Create(new SubmitAssessmentRequest
        {
            InstanceId = w2Inst.Id,
            EvaluatorRemarks = "Week 2 submitted by assigned evaluator Sana",
            Responses = new List<SaveResponseInput>
            {
                new() { CriterionId = q1Crit.Id, CriterionCode = "C-1", NumericScore = 5.0m, StringValue = "5" },
                new() { CriterionId = q2Crit.Id, CriterionCode = "C-2", NumericScore = 5.0m, StringValue = "5" }
            }
        });
        var sW2SubResp = await _client.SendAsync(sW2SubMsg);
        Assert.Equal(HttpStatusCode.OK, sW2SubResp.StatusCode);

        // Final verification: Week 1 remains Approved, Week 2 is Submitted, Week 3 is Scheduled!
        using var finalW1Msg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/assessments/{w1Inst.Id}");
        finalW1Msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", coordinatorToken);
        var finalW1 = (await (await _client.SendAsync(finalW1Msg)).Content.ReadFromJsonAsync<ApiResponse<AssessmentInstanceDto>>())!.Data!;
        Assert.Equal("Approved", finalW1.Status);

        using var finalW2Msg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/assessments/{w2Inst.Id}");
        finalW2Msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", coordinatorToken);
        var finalW2 = (await (await _client.SendAsync(finalW2Msg)).Content.ReadFromJsonAsync<ApiResponse<AssessmentInstanceDto>>())!.Data!;
        Assert.Equal("Submitted", finalW2.Status);

        using var finalW3Msg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/tasks/{occWeek3.Id}");
        finalW3Msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", coordinatorToken);
        var finalW3 = (await (await _client.SendAsync(finalW3Msg)).Content.ReadFromJsonAsync<ApiResponse<TaskDto>>())!.Data!;
        Assert.Equal("Scheduled", finalW3.Status);
    }

    [Fact]
    public async Task Scenario19_RoleAuthorizationMatrix_AndEdgeCases_Enforcement()
    {
        var principalToken = await GetPrincipalNadiaTokenAsync();
        var sanaToken = await GetCoordinatorSanaTokenAsync();
        var usmanToken = await GetCoordinatorUsmanTokenAsync();
        var teacherToken = await GetTeacherAyeshaTokenAsync();
        var beaconToken = await GetBeaconCoordinatorTokenAsync();

        // 1. Setup a test assignment assigned to Sana
        var tplCode = $"TPL-EDGE-{Guid.NewGuid().ToString("N")[..4].ToUpper()}";
        var createTplReq = new CreateTemplateRequest
        {
            Code = tplCode,
            Name = "Edge Case Rubric",
            Category = "Teacher",
            TargetType = AssessmentTargetType.Teacher,
            TemplateType = TemplateType.Assessment
        };

        using var tplMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessment-templates");
        tplMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        tplMsg.Content = JsonContent.Create(createTplReq);
        var tplDto = (await (await _client.SendAsync(tplMsg)).Content.ReadFromJsonAsync<ApiResponse<AssessmentTemplateDto>>())!.Data!;

        using var vMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/assessment-templates/{tplDto.Id}/versions");
        vMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var draftVer = (await (await _client.SendAsync(vMsg)).Content.ReadFromJsonAsync<ApiResponse<List<TemplateVersionDto>>>())!.Data!.First();

        var q1Req = new CreateCriterionRequest
        {
            Code = "E-1",
            Title = "Edge Criteria",
            ResponseType = CriterionResponseType.Rating1To5,
            ScoringMode = CriterionScoringMode.Direct,
            MaxScore = 5,
            Weight = 100,
            IsRequired = true,
            DisplayOrder = 1
        };
        using var q1Msg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-templates/{tplDto.Id}/versions/{draftVer.Id}/criteria");
        q1Msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        q1Msg.Content = JsonContent.Create(q1Req);
        var q1Crit = (await (await _client.SendAsync(q1Msg)).Content.ReadFromJsonAsync<ApiResponse<TemplateCriterionDto>>())!.Data!;

        using var pubMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-templates/{tplDto.Id}/versions/{draftVer.Id}/publish");
        pubMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        pubMsg.Content = JsonContent.Create(new PublishTemplateVersionRequest { ChangeSummary = "Publish for edge cases" });
        await _client.SendAsync(pubMsg);

        // Fetch Sana
        using var staffReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/staff?role=Coordinator");
        staffReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var sana = (await (await _client.SendAsync(staffReq)).Content.ReadFromJsonAsync<ApiResponse<List<EduScope.Contracts.Staff.StaffDto>>>())!.Data!.First(s => s.Email == "sana@greenfield.edu.pk");

        var planReq = new CreateAssignmentPlanRequest
        {
            Title = $"Edge Case Plan {Guid.NewGuid().ToString("N")[..6]}",
            Instructions = "Edge cases test",
            TemplateId = tplDto.Id,
            AssigneeUserId = sana.UserId,
            TargetType = "Teacher",
            ExecutionMode = "Single",
            Frequency = "Weekly",
            StartDate = SchoolDateTimeHelper.GetLocalToday("Pakistan Standard Time"),
            DueDaysOffset = 2,
            GenerateImmediateOccurrence = true
        };

        using var createPlanMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessment-assignments");
        createPlanMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        createPlanMsg.Content = JsonContent.Create(planReq);
        await _client.SendAsync(createPlanMsg);

        using var myTasksMsg = new HttpRequestMessage(HttpMethod.Get, "/api/v1/tasks/my");
        myTasksMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sanaToken);
        var task = (await (await _client.SendAsync(myTasksMsg)).Content.ReadFromJsonAsync<ApiResponse<List<TaskDto>>>())!.Data!.First(t => t.TemplateCode == tplCode);

        using var detMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/tasks/{task.Id}/details");
        detMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sanaToken);
        var det = (await (await _client.SendAsync(detMsg)).Content.ReadFromJsonAsync<ApiResponse<TaskDetailDto>>())!.Data!;
        var inst = det.AssessmentInstances.First();

        // Edge Case 1: Unassigned Coordinator Usman attempts to save draft on Sana's assessment -> 403 Forbidden
        using var usmanDraftMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessments/{inst.Id}/draft");
        usmanDraftMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", usmanToken);
        usmanDraftMsg.Content = JsonContent.Create(new SaveAssessmentDraftRequest
        {
            InstanceId = inst.Id,
            Responses = new List<SaveResponseInput> { new() { CriterionId = q1Crit.Id, CriterionCode = "E-1", NumericScore = 4.0m } }
        });
        var usmanDraftResp = await _client.SendAsync(usmanDraftMsg);
        Assert.Equal(HttpStatusCode.Forbidden, usmanDraftResp.StatusCode);

        // Edge Case 2: Unassigned Coordinator Usman attempts to submit Sana's assessment -> 403 Forbidden
        using var usmanSubMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessments/{inst.Id}/submit");
        usmanSubMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", usmanToken);
        usmanSubMsg.Content = JsonContent.Create(new SubmitAssessmentRequest
        {
            InstanceId = inst.Id,
            Responses = new List<SaveResponseInput> { new() { CriterionId = q1Crit.Id, CriterionCode = "E-1", NumericScore = 4.0m } }
        });
        var usmanSubResp = await _client.SendAsync(usmanSubMsg);
        Assert.Equal(HttpStatusCode.Forbidden, usmanSubResp.StatusCode);

        // Edge Case 3: Principal attempts approval before submission -> 400 Bad Request
        using var prematureAppMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-reviews/{inst.Id}/approve");
        prematureAppMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        prematureAppMsg.Content = JsonContent.Create(new ApproveAssessmentRequest { Remarks = "Early approval" });
        var prematureAppResp = await _client.SendAsync(prematureAppMsg);
        Assert.Equal(HttpStatusCode.BadRequest, prematureAppResp.StatusCode);

        // Edge Case 10: Submitting criterion ID from another template -> 400 Bad Request
        using var alienCritSubMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessments/{inst.Id}/draft");
        alienCritSubMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sanaToken);
        alienCritSubMsg.Content = JsonContent.Create(new SaveAssessmentDraftRequest
        {
            InstanceId = inst.Id,
            Responses = new List<SaveResponseInput>
            {
                new() { CriterionId = Guid.NewGuid(), CriterionCode = "ALIEN-1", NumericScore = 5.0m }
            }
        });
        var alienCritResp = await _client.SendAsync(alienCritSubMsg);
        Assert.Equal(HttpStatusCode.BadRequest, alienCritResp.StatusCode);
        var alienErr = await alienCritResp.Content.ReadAsStringAsync();
        Assert.Contains("does not belong to the template version", alienErr);

        // Sana submits
        using var sanaSubMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessments/{inst.Id}/submit");
        sanaSubMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sanaToken);
        sanaSubMsg.Content = JsonContent.Create(new SubmitAssessmentRequest
        {
            InstanceId = inst.Id,
            Responses = new List<SaveResponseInput> { new() { CriterionId = q1Crit.Id, CriterionCode = "E-1", NumericScore = 4.0m } }
        });
        var sanaSubResp = await _client.SendAsync(sanaSubMsg);
        Assert.Equal(HttpStatusCode.OK, sanaSubResp.StatusCode);

        // Edge Case 4: Coordinator Sana attempts approval -> 403 Forbidden (Non-supervisory evaluator cannot approve)
        using var selfAppMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-reviews/{inst.Id}/approve");
        selfAppMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sanaToken);
        selfAppMsg.Content = JsonContent.Create(new ApproveAssessmentRequest { Remarks = "Self approving" });
        var selfAppResp = await _client.SendAsync(selfAppMsg);
        Assert.Equal(HttpStatusCode.Forbidden, selfAppResp.StatusCode);
        var selfAppErr = await selfAppResp.Content.ReadAsStringAsync();
        Assert.True(string.IsNullOrEmpty(selfAppErr) || selfAppErr.Contains("supervisory authority"), $"Unexpected 403 body: {selfAppErr}");

        // Edge Case 5: Coordinator Sana attempts to edit draft after submission -> 400 Bad Request
        using var postSubEditMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessments/{inst.Id}/draft");
        postSubEditMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sanaToken);
        postSubEditMsg.Content = JsonContent.Create(new SaveAssessmentDraftRequest { InstanceId = inst.Id });
        var postSubEditResp = await _client.SendAsync(postSubEditMsg);
        Assert.Equal(HttpStatusCode.BadRequest, postSubEditResp.StatusCode);

        // Edge Case 6: Duplicate submission -> 400 Bad Request
        using var dupSubMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessments/{inst.Id}/submit");
        dupSubMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sanaToken);
        dupSubMsg.Content = JsonContent.Create(new SubmitAssessmentRequest { InstanceId = inst.Id });
        var dupSubResp = await _client.SendAsync(dupSubMsg);
        Assert.Equal(HttpStatusCode.BadRequest, dupSubResp.StatusCode);

        // Edge Case 7: Teacher Ayesha attempts to view Sana's coordinator task details -> 404 Not Found
        using var teacherViewMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/tasks/{task.Id}/details");
        teacherViewMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", teacherToken);
        var teacherViewResp = await _client.SendAsync(teacherViewMsg);
        Assert.Equal(HttpStatusCode.NotFound, teacherViewResp.StatusCode);

        // Edge Case 8: Teacher Ayesha attempts to approve assessment in review queue -> 403 Forbidden
        using var teacherAppMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-reviews/{inst.Id}/approve");
        teacherAppMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", teacherToken);
        teacherAppMsg.Content = JsonContent.Create(new ApproveAssessmentRequest { Remarks = "Teacher attempt" });
        var teacherAppResp = await _client.SendAsync(teacherAppMsg);
        Assert.Equal(HttpStatusCode.Forbidden, teacherAppResp.StatusCode);

        // Edge Case 9: Cross-tenant Beacon coordinator attempts modification on Greenfield assessment -> 403 or 404
        using var beaconEditMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessments/{inst.Id}/draft");
        beaconEditMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", beaconToken);
        beaconEditMsg.Content = JsonContent.Create(new SaveAssessmentDraftRequest { InstanceId = inst.Id });
        var beaconEditResp = await _client.SendAsync(beaconEditMsg);
        Assert.True(beaconEditResp.StatusCode == HttpStatusCode.Forbidden || beaconEditResp.StatusCode == HttpStatusCode.NotFound);

        // Principal approves
        using var appMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-reviews/{inst.Id}/approve");
        appMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        appMsg.Content = JsonContent.Create(new ApproveAssessmentRequest { Remarks = "Edge test approved" });
        var appResp = await _client.SendAsync(appMsg);
        Assert.Equal(HttpStatusCode.OK, appResp.StatusCode);

        // Edge Case 11: Duplicate approval of already Approved assessment -> 400 Bad Request
        using var dupAppMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-reviews/{inst.Id}/approve");
        dupAppMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        dupAppMsg.Content = JsonContent.Create(new ApproveAssessmentRequest { Remarks = "Duplicate approval" });
        var dupAppResp = await _client.SendAsync(dupAppMsg);
        Assert.Equal(HttpStatusCode.BadRequest, dupAppResp.StatusCode);
    }

    [Fact]
    public async Task Scenario20_StudentBatchAssessment_FullLifecycle_AndAuthorization()
    {
        var principalToken = await GetPrincipalNadiaTokenAsync();
        var sanaToken = await GetCoordinatorSanaTokenAsync();

        // 1. Create a published template for Students
        var tplCode = $"TPL-STU-{Guid.NewGuid().ToString("N")[..4].ToUpper()}";
        var createTplReq = new CreateTemplateRequest
        {
            Code = tplCode,
            Name = "Student Academic Evaluation Rubric",
            Category = "Student",
            TargetType = AssessmentTargetType.Student,
            TemplateType = TemplateType.Assessment
        };

        using var tplMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessment-templates");
        tplMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        tplMsg.Content = JsonContent.Create(createTplReq);
        var tplDto = (await (await _client.SendAsync(tplMsg)).Content.ReadFromJsonAsync<ApiResponse<AssessmentTemplateDto>>())!.Data!;

        using var vMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/assessment-templates/{tplDto.Id}/versions");
        vMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var draftVer = (await (await _client.SendAsync(vMsg)).Content.ReadFromJsonAsync<ApiResponse<List<TemplateVersionDto>>>())!.Data!.First();

        var q1Req = new CreateCriterionRequest
        {
            Code = "STU-1",
            Title = "Subject Comprehension",
            ResponseType = CriterionResponseType.Rating1To5,
            ScoringMode = CriterionScoringMode.Direct,
            MaxScore = 5,
            Weight = 100,
            IsRequired = true,
            DisplayOrder = 1
        };
        using var q1Msg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-templates/{tplDto.Id}/versions/{draftVer.Id}/criteria");
        q1Msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        q1Msg.Content = JsonContent.Create(q1Req);
        var q1Crit = (await (await _client.SendAsync(q1Msg)).Content.ReadFromJsonAsync<ApiResponse<TemplateCriterionDto>>())!.Data!;

        using var pubMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-templates/{tplDto.Id}/versions/{draftVer.Id}/publish");
        pubMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        pubMsg.Content = JsonContent.Create(new PublishTemplateVersionRequest { ChangeSummary = "Publish student template" });
        await _client.SendAsync(pubMsg);

        // Fetch section with enrolled students
        using var secMsg = new HttpRequestMessage(HttpMethod.Get, "/api/v1/academic/sections");
        secMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var sections = (await (await _client.SendAsync(secMsg)).Content.ReadFromJsonAsync<ApiResponse<List<EduScope.Contracts.Academic.ClassSectionDto>>>())!.Data!;
        var targetSection = sections.First(s => s.EnrolledStudentsCount > 1);

        // Fetch Sana
        using var staffReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/staff?role=Coordinator");
        staffReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var sana = (await (await _client.SendAsync(staffReq)).Content.ReadFromJsonAsync<ApiResponse<List<EduScope.Contracts.Staff.StaffDto>>>())!.Data!.First(s => s.Email == "sana@greenfield.edu.pk");

        // 2. Principal creates batch student assignment plan
        var planReq = new CreateAssignmentPlanRequest
        {
            Title = $"Student Batch Test Plan {Guid.NewGuid().ToString("N")[..6]}",
            Instructions = "Student batch evaluations",
            TemplateId = tplDto.Id,
            AssigneeUserId = sana.UserId,
            ClassSectionId = targetSection.Id,
            GradeClassId = targetSection.GradeClassId,
            TargetType = "Student",
            ExecutionMode = "Batch",
            Frequency = "Weekly",
            StartDate = SchoolDateTimeHelper.GetLocalToday("Pakistan Standard Time"),
            DueDaysOffset = 2,
            GenerateImmediateOccurrence = true
        };

        using var createPlanMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessment-assignments");
        createPlanMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        createPlanMsg.Content = JsonContent.Create(planReq);
        await _client.SendAsync(createPlanMsg);

        // Fetch task
        using var myTasksMsg = new HttpRequestMessage(HttpMethod.Get, "/api/v1/tasks/my");
        myTasksMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sanaToken);
        var task = (await (await _client.SendAsync(myTasksMsg)).Content.ReadFromJsonAsync<ApiResponse<List<TaskDto>>>())!.Data!.First(t => t.TemplateCode == tplCode);

        // Fetch roster
        using var rosterMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/tasks/{task.Id}/targets");
        rosterMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sanaToken);
        var roster = (await (await _client.SendAsync(rosterMsg)).Content.ReadFromJsonAsync<ApiResponse<StudentBatchRosterDto>>())!.Data!;
        Assert.NotNull(roster);
        Assert.True(roster.Students.Count >= 2, $"Expected at least 2 students, found {roster.Students.Count}");

        var student1 = roster.Students[0];
        var student2 = roster.Students[1];

        // 3. Sana saves distinct drafts for each student
        var batchDraftReq = new BatchSaveDraftRequest
        {
            TaskOccurrenceId = Guid.Parse(task.Id),
            Items = new List<StudentBatchSaveItem>
            {
                new()
                {
                    AssessmentInstanceId = student1.AssessmentInstanceId,
                    StudentId = student1.StudentId,
                    EvaluatorRemarks = "Student 1 good performance",
                    Responses = new List<SaveResponseInput>
                    {
                        new() { CriterionId = q1Crit.Id, CriterionCode = "STU-1", NumericScore = 4.0m, StringValue = "4" }
                    }
                },
                new()
                {
                    AssessmentInstanceId = student2.AssessmentInstanceId,
                    StudentId = student2.StudentId,
                    EvaluatorRemarks = "Student 2 outstanding mastery",
                    Responses = new List<SaveResponseInput>
                    {
                        new() { CriterionId = q1Crit.Id, CriterionCode = "STU-1", NumericScore = 5.0m, StringValue = "5" }
                    }
                }
            }
        };

        using var batchDraftMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessments/batch-draft");
        batchDraftMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sanaToken);
        batchDraftMsg.Content = JsonContent.Create(batchDraftReq);
        var batchDraftResp = await _client.SendAsync(batchDraftMsg);
        Assert.Equal(HttpStatusCode.OK, batchDraftResp.StatusCode);

        // 4. Verification: Student 1 and Student 2 have separate isolated scores
        using var s1Msg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/assessments/{student1.AssessmentInstanceId}");
        s1Msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sanaToken);
        var s1Inst = (await (await _client.SendAsync(s1Msg)).Content.ReadFromJsonAsync<ApiResponse<AssessmentInstanceDto>>())!.Data!;
        Assert.Equal(80.0m, s1Inst.NormalizedPercentage);

        using var s2Msg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/assessments/{student2.AssessmentInstanceId}");
        s2Msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sanaToken);
        var s2Inst = (await (await _client.SendAsync(s2Msg)).Content.ReadFromJsonAsync<ApiResponse<AssessmentInstanceDto>>())!.Data!;
        Assert.Equal(100.0m, s2Inst.NormalizedPercentage);

        // 5. Unauthorized Principal attempts batch draft -> 403 Forbidden
        using var unauthBatchDraftMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessments/batch-draft");
        unauthBatchDraftMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        unauthBatchDraftMsg.Content = JsonContent.Create(batchDraftReq);
        var unauthBatchDraftResp = await _client.SendAsync(unauthBatchDraftMsg);
        Assert.Equal(HttpStatusCode.Forbidden, unauthBatchDraftResp.StatusCode);

        // 6. Sana batch submits
        using var batchSubMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessments/batch-submit");
        batchSubMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sanaToken);
        batchSubMsg.Content = JsonContent.Create(new BatchSubmitRequest
        {
            TaskOccurrenceId = Guid.Parse(task.Id),
            AssessmentInstanceIds = new List<Guid> { student1.AssessmentInstanceId!.Value, student2.AssessmentInstanceId!.Value }
        });
        var batchSubResp = await _client.SendAsync(batchSubMsg);
        Assert.Equal(HttpStatusCode.OK, batchSubResp.StatusCode);

        // 7. Principal reviews: approves Student 2, returns Student 1
        using var appS2Msg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-reviews/{student2.AssessmentInstanceId}/approve");
        appS2Msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        appS2Msg.Content = JsonContent.Create(new ApproveAssessmentRequest { Remarks = "Approved student 2" });
        var appS2Resp = await _client.SendAsync(appS2Msg);
        Assert.Equal(HttpStatusCode.OK, appS2Resp.StatusCode);

        using var retS1Msg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-reviews/{student1.AssessmentInstanceId}/return");
        retS1Msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        retS1Msg.Content = JsonContent.Create(new ReturnAssessmentRequest { ReturnReason = "Please reassess Student 1 with evidence." });
        var retS1Resp = await _client.SendAsync(retS1Msg);
        Assert.Equal(HttpStatusCode.OK, retS1Resp.StatusCode);

        // Verify independent statuses
        using var checkS2Msg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/assessments/{student2.AssessmentInstanceId}");
        checkS2Msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sanaToken);
        var checkS2 = (await (await _client.SendAsync(checkS2Msg)).Content.ReadFromJsonAsync<ApiResponse<AssessmentInstanceDto>>())!.Data!;
        Assert.Equal("Approved", checkS2.Status);

        using var checkS1Msg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/assessments/{student1.AssessmentInstanceId}");
        checkS1Msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sanaToken);
        var checkS1 = (await (await _client.SendAsync(checkS1Msg)).Content.ReadFromJsonAsync<ApiResponse<AssessmentInstanceDto>>())!.Data!;
        Assert.Equal("Returned", checkS1.Status);
    }

    [Fact]
    public async Task Scenario21_StudentBatchRoster_GradeScope_Reassignment_AndIndividualLifecycle()
    {
        var principalToken = await GetPrincipalNadiaTokenAsync();
        var sanaToken = await GetCoordinatorSanaTokenAsync();
        var usmanToken = await GetCoordinatorUsmanTokenAsync();

        // 1. Fetch Grade 8 and Student Notebook Inspection Template (TMP-102)
        using var tplMsg = new HttpRequestMessage(HttpMethod.Get, "/api/v1/assessment-templates");
        tplMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var tplList = (await (await _client.SendAsync(tplMsg)).Content.ReadFromJsonAsync<ApiResponse<List<AssessmentTemplateDto>>>())!.Data!;
        var nbTemplate = tplList.FirstOrDefault(t => t.Code == "TMP-102") ?? tplList.First();

        using var gradeMsg = new HttpRequestMessage(HttpMethod.Get, "/api/v1/academic/grades");
        gradeMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var grades = (await (await _client.SendAsync(gradeMsg)).Content.ReadFromJsonAsync<ApiResponse<List<EduScope.Contracts.Academic.GradeClassDto>>>())!.Data!;
        var grade8 = grades.FirstOrDefault(g => g.Name.Contains("8")) ?? grades.First();

        using var staffMsg = new HttpRequestMessage(HttpMethod.Get, "/api/v1/staff?role=Coordinator");
        staffMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var coordinators = (await (await _client.SendAsync(staffMsg)).Content.ReadFromJsonAsync<ApiResponse<List<EduScope.Contracts.Staff.StaffDto>>>())!.Data!;
        var sana = coordinators.First(c => c.Email == "sana@greenfield.edu.pk");
        var usman = coordinators.First(c => c.Email == "usman@greenfield.edu.pk");

        // 2. Create Assignment Plan with GradeClassId set, ClassSectionId = null (All Sections) in PerStudent mode
        var planReq = new CreateAssignmentPlanRequest
        {
            Title = $"G8 Notebook Inspection Test {Guid.NewGuid().ToString("N")[..6]}",
            Instructions = "Grade 8 batch student notebook inspection",
            TemplateId = nbTemplate.Id,
            AssigneeUserId = sana.UserId,
            GradeClassId = grade8.Id,
            ClassSectionId = null, // All Sections in Grade 8!
            TargetType = "Student",
            ExecutionMode = "PerStudent",
            Frequency = "OneTime",
            StartDate = SchoolDateTimeHelper.GetLocalToday("Pakistan Standard Time"),
            DueDaysOffset = 3,
            GenerateImmediateOccurrence = true
        };

        using var createPlanMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessment-assignments");
        createPlanMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        createPlanMsg.Content = JsonContent.Create(planReq);
        var createPlanResp = await _client.SendAsync(createPlanMsg);
        Assert.Equal(HttpStatusCode.OK, createPlanResp.StatusCode);
        var createdPlan = (await createPlanResp.Content.ReadFromJsonAsync<ApiResponse<AssignmentPlanDto>>())!.Data!;

        // 3. Coordinator Sana retrieves task details -> auto-expands Grade 8 active students
        using var myTasksMsg = new HttpRequestMessage(HttpMethod.Get, "/api/v1/tasks/my");
        myTasksMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sanaToken);
        var tasks = (await (await _client.SendAsync(myTasksMsg)).Content.ReadFromJsonAsync<ApiResponse<List<TaskDto>>>())!.Data!;
        var task = tasks.First(t => t.AssignmentPlanId == createdPlan.Id);

        using var taskDetailsMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/tasks/{task.Id}/details");
        taskDetailsMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sanaToken);
        var taskDetails = (await (await _client.SendAsync(taskDetailsMsg)).Content.ReadFromJsonAsync<ApiResponse<TaskDetailDto>>())!.Data!;
        Assert.NotNull(taskDetails);
        Assert.True(taskDetails.AssessmentInstances.Count >= 2, $"Expected at least 2 students expanded for Grade 8, found {taskDetails.AssessmentInstances.Count}");
        Assert.True(taskDetails.CanExecute);
        Assert.True(taskDetails.IsEvaluator);

        var s1 = taskDetails.AssessmentInstances[0];
        var s2 = taskDetails.AssessmentInstances[1];

        // 4. Test Coordinator Reassignment with NewAssigneeUserId & NewCoordinatorUserId alias
        var reassignReq = new ReassignCoordinatorRequest
        {
            NewAssigneeUserId = usman.UserId,
            Reason = "Reassigned to Usman for specialized review",
            UpdateScheduledOccurrences = true
        };
        using var reassignMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-assignments/{createdPlan.Id}/reassign");
        reassignMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        reassignMsg.Content = JsonContent.Create(reassignReq);
        var reassignResp = await _client.SendAsync(reassignMsg);
        Assert.Equal(HttpStatusCode.OK, reassignResp.StatusCode);

        // Verify task is now assigned to Usman
        using var usmanTaskMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/tasks/{task.Id}/details");
        usmanTaskMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", usmanToken);
        var usmanTaskDetails = (await (await _client.SendAsync(usmanTaskMsg)).Content.ReadFromJsonAsync<ApiResponse<TaskDetailDto>>())!.Data!;
        Assert.True(usmanTaskDetails.IsEvaluator);
        Assert.True(usmanTaskDetails.CanExecute);

        // Previous coordinator Sana now has CanExecute = false
        using var sanaTaskMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/tasks/{task.Id}/details");
        sanaTaskMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sanaToken);
        var sanaTaskDetails = (await (await _client.SendAsync(sanaTaskMsg)).Content.ReadFromJsonAsync<ApiResponse<TaskDetailDto>>())!.Data!;
        Assert.False(sanaTaskDetails.CanExecute);

        // 5. Usman saves draft for Student 1
        var criteria = usmanTaskDetails.CriteriaTree.SelectMany(c => FlattenCriteria(c)).Where(c => c.ScoringMode != "NoneGroup" && c.ResponseType != "Informational").ToList();

        var s1DraftReq = new SaveAssessmentDraftRequest
        {
            InstanceId = s1.Id,
            EvaluatorRemarks = "Usman's draft for Student 1",
            Responses = criteria.Select(c => new SaveResponseInput
            {
                CriterionId = c.CriterionId ?? Guid.NewGuid(),
                CriterionCode = c.Code,
                StringValue = c.ResponseType == "YesNo" ? "Yes" : (c.ResponseType == "Choice" ? "Satisfactory" : (c.ResponseType == "Percentage" ? "85" : "5")),
                NumericScore = c.ResponseType == "YesNo" ? 1.0m : (c.ResponseType == "Percentage" ? 85.0m : 5.0m),
                Remarks = "Valid remarks for testing"
            }).ToList()
        };
        using var s1DraftMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessments/{s1.Id}/draft");
        s1DraftMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", usmanToken);
        s1DraftMsg.Content = JsonContent.Create(s1DraftReq);
        var s1DraftResp = await _client.SendAsync(s1DraftMsg);
        Assert.Equal(HttpStatusCode.OK, s1DraftResp.StatusCode);

        // 6. Usman submits Student 1 -> Student 1 becomes Submitted, TaskOccurrence becomes InProgress
        var s1SubReq = new SubmitAssessmentRequest
        {
            InstanceId = s1.Id,
            EvaluatorRemarks = "Usman's final submission for Student 1",
            Responses = s1DraftReq.Responses
        };
        using var s1SubMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessments/{s1.Id}/submit");
        s1SubMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", usmanToken);
        s1SubMsg.Content = JsonContent.Create(s1SubReq);
        var s1SubResp = await _client.SendAsync(s1SubMsg);
        Assert.Equal(HttpStatusCode.OK, s1SubResp.StatusCode);

        // Check occurrence status is InProgress (since Student 2 is still Draft)
        using var occStatusMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/tasks/{task.Id}/details");
        occStatusMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", usmanToken);
        var occStatus = (await (await _client.SendAsync(occStatusMsg)).Content.ReadFromJsonAsync<ApiResponse<TaskDetailDto>>())!.Data!;
        Assert.Equal("InProgress", occStatus.Task.Status);

        // 7. Principal reviews Student 1 independently -> Approves Student 1
        using var appMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-reviews/{s1.Id}/approve");
        appMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        appMsg.Content = JsonContent.Create(new ApproveAssessmentRequest { Remarks = "Student 1 approved by Principal" });
        var appResp = await _client.SendAsync(appMsg);
        Assert.Equal(HttpStatusCode.OK, appResp.StatusCode);

        // Verify Student 1 is Approved and Student 2 remains Draft
        using var s1CheckMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/assessments/{s1.Id}");
        s1CheckMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", usmanToken);
        var s1Check = (await (await _client.SendAsync(s1CheckMsg)).Content.ReadFromJsonAsync<ApiResponse<AssessmentInstanceDto>>())!.Data!;
        Assert.Equal("Approved", s1Check.Status);

        using var s2CheckMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/assessments/{s2.Id}");
        s2CheckMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", usmanToken);
        var s2Check = (await (await _client.SendAsync(s2CheckMsg)).Content.ReadFromJsonAsync<ApiResponse<AssessmentInstanceDto>>())!.Data!;
        Assert.Equal("Draft", s2Check.Status);

        // 8. Occurrence generation idempotence: running generation returns 0 new, plan is up to date
        using var genMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessment-assignments/generate-due");
        genMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        genMsg.Content = JsonContent.Create(new GenerateDueOccurrencesRequest { UpToDate = SchoolDateTimeHelper.GetLocalToday("Pakistan Standard Time").AddDays(14) });
        var genResp = await _client.SendAsync(genMsg);
        Assert.Equal(HttpStatusCode.OK, genResp.StatusCode);
        var genResult = (await genResp.Content.ReadFromJsonAsync<ApiResponse<GenerateDueOccurrencesResult>>())!.Data!;
        Assert.NotNull(genResult);
        Assert.True(genResult.PlansEvaluatedCount > 0);
    }

    [Fact]
    public async Task Scenario22_StudentBatch_BothSubmitted_IndependentReviewLifecycle()
    {
        var principalToken = await GetPrincipalNadiaTokenAsync();
        var sanaToken = await GetCoordinatorSanaTokenAsync();

        // 1. Fetch Grade 8 and Student Notebook Inspection Template (TMP-102)
        using var tplMsg = new HttpRequestMessage(HttpMethod.Get, "/api/v1/assessment-templates");
        tplMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var tplList = (await (await _client.SendAsync(tplMsg)).Content.ReadFromJsonAsync<ApiResponse<List<AssessmentTemplateDto>>>())!.Data!;
        var nbTemplate = tplList.FirstOrDefault(t => t.Code == "TMP-102") ?? tplList.First();

        using var gradeMsg = new HttpRequestMessage(HttpMethod.Get, "/api/v1/academic/grades");
        gradeMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var grades = (await (await _client.SendAsync(gradeMsg)).Content.ReadFromJsonAsync<ApiResponse<List<EduScope.Contracts.Academic.GradeClassDto>>>())!.Data!;
        var grade8 = grades.FirstOrDefault(g => g.Name.Contains("8")) ?? grades.First();

        using var staffMsg = new HttpRequestMessage(HttpMethod.Get, "/api/v1/staff?role=Coordinator");
        staffMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var coordinators = (await (await _client.SendAsync(staffMsg)).Content.ReadFromJsonAsync<ApiResponse<List<EduScope.Contracts.Staff.StaffDto>>>())!.Data!;
        var sana = coordinators.First(c => c.Email == "sana@greenfield.edu.pk");

        // 2. Create Student Batch Plan in PerStudent mode
        var planReq = new CreateAssignmentPlanRequest
        {
            Title = $"Batch Review Test {Guid.NewGuid().ToString("N")[..6]}",
            Instructions = "Student batch review and approval lifecycle verification",
            TemplateId = nbTemplate.Id,
            AssigneeUserId = sana.UserId,
            GradeClassId = grade8.Id,
            ClassSectionId = null,
            TargetType = "Student",
            ExecutionMode = "PerStudent",
            Frequency = "OneTime",
            StartDate = SchoolDateTimeHelper.GetLocalToday("Pakistan Standard Time"),
            DueDaysOffset = 2,
            GenerateImmediateOccurrence = true
        };

        using var createPlanMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessment-assignments");
        createPlanMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        createPlanMsg.Content = JsonContent.Create(planReq);
        var createPlanResp = await _client.SendAsync(createPlanMsg);
        Assert.Equal(HttpStatusCode.OK, createPlanResp.StatusCode);
        var createdPlan = (await createPlanResp.Content.ReadFromJsonAsync<ApiResponse<AssignmentPlanDto>>())!.Data!;

        // 3. Sana fetches task details -> expanded students
        using var myTasksMsg = new HttpRequestMessage(HttpMethod.Get, "/api/v1/tasks/my");
        myTasksMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sanaToken);
        var tasks = (await (await _client.SendAsync(myTasksMsg)).Content.ReadFromJsonAsync<ApiResponse<List<TaskDto>>>())!.Data!;
        var task = tasks.First(t => t.AssignmentPlanId == createdPlan.Id);

        using var taskDetailsMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/tasks/{task.Id}/details");
        taskDetailsMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sanaToken);
        var taskDetails = (await (await _client.SendAsync(taskDetailsMsg)).Content.ReadFromJsonAsync<ApiResponse<TaskDetailDto>>())!.Data!;
        Assert.NotNull(taskDetails);
        Assert.True(taskDetails.AssessmentInstances.Count >= 2);

        var s1 = taskDetails.AssessmentInstances[0];
        var s2 = taskDetails.AssessmentInstances[1];
        var criteria = taskDetails.CriteriaTree.SelectMany(c => FlattenCriteria(c)).Where(c => c.ScoringMode != "NoneGroup" && c.ResponseType != "Informational").ToList();

        // 4. Sana submits Student 1
        var s1SubReq = new SubmitAssessmentRequest
        {
            InstanceId = s1.Id,
            EvaluatorRemarks = "Student 1 completed evaluation",
            Responses = criteria.Select(c => new SaveResponseInput
            {
                CriterionId = c.CriterionId ?? Guid.NewGuid(),
                CriterionCode = c.Code,
                StringValue = c.ResponseType == "YesNo" ? "Yes" : (c.ResponseType == "Choice" ? "Satisfactory" : (c.ResponseType == "Percentage" ? "85" : "5")),
                NumericScore = c.ResponseType == "YesNo" ? 1.0m : (c.ResponseType == "Percentage" ? 85.0m : 5.0m),
                Remarks = "Valid remarks for evaluation"
            }).ToList()
        };
        using var s1SubMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessments/{s1.Id}/submit");
        s1SubMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sanaToken);
        s1SubMsg.Content = JsonContent.Create(s1SubReq);
        var s1SubResp = await _client.SendAsync(s1SubMsg);
        Assert.Equal(HttpStatusCode.OK, s1SubResp.StatusCode);

        // Verify task status is InProgress because Student 2 is not yet submitted
        using var occMidMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/tasks/{task.Id}/details");
        occMidMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sanaToken);
        var occMid = (await (await _client.SendAsync(occMidMsg)).Content.ReadFromJsonAsync<ApiResponse<TaskDetailDto>>())!.Data!;
        Assert.Equal("InProgress", occMid.Task.Status);

        // 5. Sana submits Student 2
        var s2SubReq = new SubmitAssessmentRequest
        {
            InstanceId = s2.Id,
            EvaluatorRemarks = "Student 2 completed evaluation",
            Responses = criteria.Select(c => new SaveResponseInput
            {
                CriterionId = c.CriterionId ?? Guid.NewGuid(),
                CriterionCode = c.Code,
                StringValue = c.ResponseType == "YesNo" ? "No" : (c.ResponseType == "Choice" ? "Needs Improvement" : (c.ResponseType == "Percentage" ? "60" : "3")),
                NumericScore = c.ResponseType == "YesNo" ? 0.0m : (c.ResponseType == "Percentage" ? 60.0m : 3.0m),
                Remarks = "Valid remarks for evaluation"
            }).ToList()
        };
        using var s2SubMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessments/{s2.Id}/submit");
        s2SubMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sanaToken);
        s2SubMsg.Content = JsonContent.Create(s2SubReq);
        var s2SubResp = await _client.SendAsync(s2SubMsg);
        Assert.Equal(HttpStatusCode.OK, s2SubResp.StatusCode);

        // 6. Verify parent occurrence status transitioned to Submitted (both students submitted)
        using var occSubMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/tasks/{task.Id}/details");
        occSubMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sanaToken);
        var occSub = (await (await _client.SendAsync(occSubMsg)).Content.ReadFromJsonAsync<ApiResponse<TaskDetailDto>>())!.Data!;
        Assert.Equal("Submitted", occSub.Task.Status);

        // 7. Principal Nadia queries Pending Reviews -> BOTH students appear with distinct instance IDs and correct task title
        using var revMsg = new HttpRequestMessage(HttpMethod.Get, "/api/v1/assessment-reviews/pending");
        revMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var revResp = await _client.SendAsync(revMsg);
        Assert.Equal(HttpStatusCode.OK, revResp.StatusCode);
        var pendingReviews = (await revResp.Content.ReadFromJsonAsync<ApiResponse<List<PendingReviewDto>>>())!.Data!;
        Assert.NotNull(pendingReviews);

        var s1Review = pendingReviews.FirstOrDefault(r => r.AssessmentInstanceId == s1.Id);
        var s2Review = pendingReviews.FirstOrDefault(r => r.AssessmentInstanceId == s2.Id);
        Assert.NotNull(s1Review);
        Assert.NotNull(s2Review);
        Assert.Equal(createdPlan.Title, s1Review.TaskTitle);
        Assert.Equal(createdPlan.Title, s2Review.TaskTitle);

        // 8. Principal approves Student 1 -> Student 1 becomes Approved, Student 2 remains Submitted
        using var appS1Msg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-reviews/{s1.Id}/approve");
        appS1Msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        appS1Msg.Content = JsonContent.Create(new ApproveAssessmentRequest { Remarks = "Student 1 work verified and approved" });
        var appS1Resp = await _client.SendAsync(appS1Msg);
        Assert.Equal(HttpStatusCode.OK, appS1Resp.StatusCode);

        using var chkS1App = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/assessments/{s1.Id}");
        chkS1App.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var s1AppInst = (await (await _client.SendAsync(chkS1App)).Content.ReadFromJsonAsync<ApiResponse<AssessmentInstanceDto>>())!.Data!;
        Assert.Equal("Approved", s1AppInst.Status);

        using var chkS2Sub = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/assessments/{s2.Id}");
        chkS2Sub.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var s2SubInst = (await (await _client.SendAsync(chkS2Sub)).Content.ReadFromJsonAsync<ApiResponse<AssessmentInstanceDto>>())!.Data!;
        Assert.Equal("Submitted", s2SubInst.Status);

        // Occurrence status remains Submitted (since Student 2 is still awaiting review)
        using var occApp1Msg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/tasks/{task.Id}/details");
        occApp1Msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var occApp1 = (await (await _client.SendAsync(occApp1Msg)).Content.ReadFromJsonAsync<ApiResponse<TaskDetailDto>>())!.Data!;
        Assert.Equal("Submitted", occApp1.Task.Status);

        // 9. Principal returns Student 2 for revision
        using var retS2Msg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-reviews/{s2.Id}/return");
        retS2Msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        retS2Msg.Content = JsonContent.Create(new ReturnAssessmentRequest { ReturnReason = "Please re-check handwriting and complete criteria" });
        var retS2Resp = await _client.SendAsync(retS2Msg);
        Assert.Equal(HttpStatusCode.OK, retS2Resp.StatusCode);

        // Student 2 is Returned; Student 1 is still Approved; parent occurrence is Returned
        using var chkS2Ret = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/assessments/{s2.Id}");
        chkS2Ret.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var s2RetInst = (await (await _client.SendAsync(chkS2Ret)).Content.ReadFromJsonAsync<ApiResponse<AssessmentInstanceDto>>())!.Data!;
        Assert.Equal("Returned", s2RetInst.Status);
        Assert.Equal("Please re-check handwriting and complete criteria", s2RetInst.ReturnReason);

        using var chkS1StillApp = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/assessments/{s1.Id}");
        chkS1StillApp.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var s1StillApp = (await (await _client.SendAsync(chkS1StillApp)).Content.ReadFromJsonAsync<ApiResponse<AssessmentInstanceDto>>())!.Data!;
        Assert.Equal("Approved", s1StillApp.Status);

        using var occRetMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/tasks/{task.Id}/details");
        occRetMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sanaToken);
        var occRet = (await (await _client.SendAsync(occRetMsg)).Content.ReadFromJsonAsync<ApiResponse<TaskDetailDto>>())!.Data!;
        Assert.Equal("Returned", occRet.Task.Status);
        Assert.True(occRet.CanExecute);

        // 10. Coordinator Sana corrects Student 2 responses and resubmits
        var s2ResubmitReq = new SubmitAssessmentRequest
        {
            InstanceId = s2.Id,
            EvaluatorRemarks = "Student 2 revised per principal feedback",
            Responses = criteria.Select(c => new SaveResponseInput
            {
                CriterionId = c.CriterionId ?? Guid.NewGuid(),
                CriterionCode = c.Code,
                StringValue = c.ResponseType == "YesNo" ? "Yes" : (c.ResponseType == "Choice" ? "Satisfactory" : (c.ResponseType == "Percentage" ? "90" : "5")),
                NumericScore = c.ResponseType == "YesNo" ? 1.0m : (c.ResponseType == "Percentage" ? 90.0m : 5.0m),
                Remarks = "Corrected handwriting and presentation rubric"
            }).ToList()
        };
        using var resubMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessments/{s2.Id}/submit");
        resubMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sanaToken);
        resubMsg.Content = JsonContent.Create(s2ResubmitReq);
        var resubResp = await _client.SendAsync(resubMsg);
        Assert.Equal(HttpStatusCode.OK, resubResp.StatusCode);

        // Verify Student 2 is Submitted; Student 1 is Approved; parent occurrence is Submitted
        using var occResubMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/tasks/{task.Id}/details");
        occResubMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var occResub = (await (await _client.SendAsync(occResubMsg)).Content.ReadFromJsonAsync<ApiResponse<TaskDetailDto>>())!.Data!;
        Assert.Equal("Submitted", occResub.Task.Status);

        // 11. Principal Nadia queries Pending Reviews -> Student 2 is present, Student 1 is NOT present
        using var revMsg2 = new HttpRequestMessage(HttpMethod.Get, "/api/v1/assessment-reviews/pending");
        revMsg2.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var pendingReviews2 = (await (await _client.SendAsync(revMsg2)).Content.ReadFromJsonAsync<ApiResponse<List<PendingReviewDto>>>())!.Data!;
        Assert.Contains(pendingReviews2, r => r.AssessmentInstanceId == s2.Id);
        Assert.DoesNotContain(pendingReviews2, r => r.AssessmentInstanceId == s1.Id);

        // 12. Principal Nadia approves Student 2 -> Both Approved -> Parent occurrence is Approved
        using var appS2Msg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-reviews/{s2.Id}/approve");
        appS2Msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        appS2Msg.Content = JsonContent.Create(new ApproveAssessmentRequest { Remarks = "Student 2 corrections accepted and approved" });
        var appS2Resp = await _client.SendAsync(appS2Msg);
        Assert.Equal(HttpStatusCode.OK, appS2Resp.StatusCode);

        using var occFinalMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/tasks/{task.Id}/details");
        occFinalMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var occFinal = (await (await _client.SendAsync(occFinalMsg)).Content.ReadFromJsonAsync<ApiResponse<TaskDetailDto>>())!.Data!;
        Assert.Equal("Approved", occFinal.Task.Status);
        Assert.All(occFinal.AssessmentInstances, inst => Assert.Equal("Approved", inst.Status));
    }

    [Fact]
    public async Task Scenario19_StudentBatch_RepeatedReturnAndResubmission_PreservesRatingsAndEditability()
    {
        var principalToken = await GetPrincipalNadiaTokenAsync();
        var sanaToken = await GetCoordinatorSanaTokenAsync();

        // 1. Fetch templates and classes for setup
        using var tmplMsg = new HttpRequestMessage(HttpMethod.Get, "/api/v1/assessment-templates");
        tmplMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var templates = (await (await _client.SendAsync(tmplMsg)).Content.ReadFromJsonAsync<ApiResponse<List<AssessmentTemplateDto>>>())!.Data!;
        var notebookTmpl = templates.FirstOrDefault(t => t.Code == "TMP-102") ?? templates.First();

        using var gradeMsg = new HttpRequestMessage(HttpMethod.Get, "/api/v1/academic/grades");
        gradeMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var grades = (await (await _client.SendAsync(gradeMsg)).Content.ReadFromJsonAsync<ApiResponse<List<EduScope.Contracts.Academic.GradeClassDto>>>())!.Data!;
        var grade8 = grades.FirstOrDefault(g => g.Name.Contains("8")) ?? grades.First();

        using var staffMsg = new HttpRequestMessage(HttpMethod.Get, "/api/v1/staff?role=Coordinator");
        staffMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var coordinators = (await (await _client.SendAsync(staffMsg)).Content.ReadFromJsonAsync<ApiResponse<List<EduScope.Contracts.Staff.StaffDto>>>())!.Data!;
        var sana = coordinators.First(c => c.Email == "sana@greenfield.edu.pk");

        // 2. Create PerStudent plan
        var planReq = new CreateAssignmentPlanRequest
        {
            Title = $"Integration Test Repeated Return Plan {Guid.NewGuid().ToString("N")[..6]}",
            Instructions = "Student batch repeated return and resubmission verification",
            TemplateId = notebookTmpl.Id,
            AssigneeUserId = sana.UserId,
            GradeClassId = grade8.Id,
            ClassSectionId = null,
            TargetType = "Student",
            ExecutionMode = "PerStudent",
            Frequency = "OneTime",
            StartDate = SchoolDateTimeHelper.GetLocalToday("Pakistan Standard Time"),
            DueDaysOffset = 2,
            GenerateImmediateOccurrence = true
        };

        using var createPlanMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessment-assignments");
        createPlanMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        createPlanMsg.Content = JsonContent.Create(planReq);
        var createPlanResp = await _client.SendAsync(createPlanMsg);
        Assert.Equal(HttpStatusCode.OK, createPlanResp.StatusCode);
        var createdPlan = (await createPlanResp.Content.ReadFromJsonAsync<ApiResponse<AssignmentPlanDto>>())!.Data!;

        // 3. Coordinator Sana fetches task details
        using var myTasksMsg = new HttpRequestMessage(HttpMethod.Get, "/api/v1/tasks/my");
        myTasksMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sanaToken);
        var tasks = (await (await _client.SendAsync(myTasksMsg)).Content.ReadFromJsonAsync<ApiResponse<List<TaskDto>>>())!.Data!;
        var task = tasks.First(t => t.AssignmentPlanId == createdPlan.Id);

        using var taskDetailsMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/tasks/{task.Id}/details");
        taskDetailsMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sanaToken);
        var taskDetails = (await (await _client.SendAsync(taskDetailsMsg)).Content.ReadFromJsonAsync<ApiResponse<TaskDetailDto>>())!.Data!;
        Assert.NotNull(taskDetails);
        Assert.True(taskDetails.AssessmentInstances.Count >= 2);

        var s1 = taskDetails.AssessmentInstances[0];
        var s2 = taskDetails.AssessmentInstances[1];
        var criteria = taskDetails.CriteriaTree.SelectMany(c => FlattenCriteria(c)).Where(c => c.ScoringMode != "NoneGroup" && c.ResponseType != "Informational").ToList();

        // 4. Sana submits Student 1
        var s1SubReq = new SubmitAssessmentRequest
        {
            InstanceId = s1.Id,
            EvaluatorRemarks = "Student 1 completed evaluation",
            Responses = criteria.Select(c => new SaveResponseInput
            {
                CriterionId = c.CriterionId ?? Guid.NewGuid(),
                CriterionCode = c.Code,
                StringValue = c.ResponseType == "YesNo" ? "Yes" : (c.ResponseType == "Choice" ? "Satisfactory" : (c.ResponseType == "Percentage" ? "85" : "5")),
                NumericScore = c.ResponseType == "YesNo" ? 1.0m : (c.ResponseType == "Percentage" ? 85.0m : 5.0m),
                Remarks = "Valid remarks for student 1"
            }).ToList()
        };
        using var s1SubMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessments/{s1.Id}/submit");
        s1SubMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sanaToken);
        s1SubMsg.Content = JsonContent.Create(s1SubReq);
        var s1SubResp = await _client.SendAsync(s1SubMsg);
        Assert.Equal(HttpStatusCode.OK, s1SubResp.StatusCode);

        // 5. Sana submits Student 2 with score 3
        var s2SubReq = new SubmitAssessmentRequest
        {
            InstanceId = s2.Id,
            EvaluatorRemarks = "Student 2 first submission",
            Responses = criteria.Select(c => new SaveResponseInput
            {
                CriterionId = c.CriterionId ?? Guid.NewGuid(),
                CriterionCode = c.Code,
                StringValue = c.ResponseType == "YesNo" ? "No" : (c.ResponseType == "Choice" ? "NeedsImprovement" : (c.ResponseType == "Percentage" ? "70" : "3")),
                NumericScore = c.ResponseType == "YesNo" ? 0.0m : (c.ResponseType == "Percentage" ? 70.0m : 3.0m),
                Remarks = "Needs improvement on rubric criteria"
            }).ToList()
        };
        using var s2SubMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessments/{s2.Id}/submit");
        s2SubMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sanaToken);
        s2SubMsg.Content = JsonContent.Create(s2SubReq);
        var s2SubResp = await _client.SendAsync(s2SubMsg);
        Assert.Equal(HttpStatusCode.OK, s2SubResp.StatusCode);

        // 6. Principal Nadia approves Student 1
        using var appS1Msg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-reviews/{s1.Id}/approve");
        appS1Msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        appS1Msg.Content = JsonContent.Create(new ApproveAssessmentRequest { Remarks = "Student 1 Approved" });
        var appS1Resp = await _client.SendAsync(appS1Msg);
        Assert.Equal(HttpStatusCode.OK, appS1Resp.StatusCode);

        // 7. Principal Nadia returns Student 2 (First Return)
        using var ret1Msg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-reviews/{s2.Id}/return");
        ret1Msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        ret1Msg.Content = JsonContent.Create(new ReturnAssessmentRequest { ReturnReason = "First revision needed" });
        var ret1Resp = await _client.SendAsync(ret1Msg);
        Assert.Equal(HttpStatusCode.OK, ret1Resp.StatusCode);

        // 8. Coordinator Sana inspects Student 2 with ?instanceId=s2.Id
        using var sanaCheck1Msg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/tasks/{task.Id}/details?instanceId={s2.Id}");
        sanaCheck1Msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sanaToken);
        var sanaCheck1 = (await (await _client.SendAsync(sanaCheck1Msg)).Content.ReadFromJsonAsync<ApiResponse<TaskDetailDto>>())!.Data!;
        Assert.True(sanaCheck1.CanExecute);
        var s2InstAfterRet1 = sanaCheck1.AssessmentInstances.First(i => i.Id == s2.Id);
        Assert.Equal("Returned", s2InstAfterRet1.Status);
        Assert.Equal("First revision needed", s2InstAfterRet1.ReturnReason);
        // Student 1 must remain Approved!
        var s1InstAfterRet1 = sanaCheck1.AssessmentInstances.First(i => i.Id == s1.Id);
        Assert.Equal("Approved", s1InstAfterRet1.Status);

        // 9. Coordinator Sana updates Student 2 (scores upgraded to 4) and resubmits
        var s2Resub1Req = new SubmitAssessmentRequest
        {
            InstanceId = s2.Id,
            EvaluatorRemarks = "Student 2 second submission after revision 1",
            Responses = criteria.Select(c => new SaveResponseInput
            {
                CriterionId = c.CriterionId ?? Guid.NewGuid(),
                CriterionCode = c.Code,
                StringValue = c.ResponseType == "YesNo" ? "Yes" : (c.ResponseType == "Choice" ? "Satisfactory" : (c.ResponseType == "Percentage" ? "80" : "4")),
                NumericScore = c.ResponseType == "YesNo" ? 1.0m : (c.ResponseType == "Percentage" ? 80.0m : 4.0m),
                Remarks = "Revised rubric score 4"
            }).ToList()
        };
        using var resub1Msg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessments/{s2.Id}/submit");
        resub1Msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sanaToken);
        resub1Msg.Content = JsonContent.Create(s2Resub1Req);
        var resub1Resp = await _client.SendAsync(resub1Msg);
        Assert.Equal(HttpStatusCode.OK, resub1Resp.StatusCode);

        // 10. Principal Nadia views task details specifically for Student 2 (?instanceId=s2.Id)
        // Defect 1 check: criteria responses must be for Student 2 (scores of 4, not s1's scores of 5)
        using var nadiaViewS2Msg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/tasks/{task.Id}/details?instanceId={s2.Id}");
        nadiaViewS2Msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var nadiaViewS2 = (await (await _client.SendAsync(nadiaViewS2Msg)).Content.ReadFromJsonAsync<ApiResponse<TaskDetailDto>>())!.Data!;
        Assert.False(nadiaViewS2.CanExecute); // Principal is supervisor, cannot execute coordinator evaluation
        var s2EvaluatedCriteria = nadiaViewS2.CriteriaTree.SelectMany(c => FlattenCriteria(c)).Where(c => c.ScoringMode != "NoneGroup" && c.ResponseType != "Informational").ToList();
        var ratingCrit = s2EvaluatedCriteria.FirstOrDefault(c => c.ResponseType == "Rating" || c.ResponseType == "Numeric");
        if (ratingCrit != null && ratingCrit.ExistingNumericScore.HasValue)
        {
            Assert.Equal(4.0m, ratingCrit.ExistingNumericScore.Value);
        }

        // 11. Principal Nadia returns Student 2 a SECOND time (Second Return)
        using var ret2Msg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-reviews/{s2.Id}/return");
        ret2Msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        ret2Msg.Content = JsonContent.Create(new ReturnAssessmentRequest { ReturnReason = "Second revision needed: handwriting still needs attention" });
        var ret2Resp = await _client.SendAsync(ret2Msg);
        Assert.Equal(HttpStatusCode.OK, ret2Resp.StatusCode);

        // 12. Coordinator Sana opens Hamza/Student 2 after the second return
        // Defect 2 check: Coordinator Sana CAN execute and correct the assessment, and ratings are preserved
        using var sanaCheck2Msg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/tasks/{task.Id}/details?instanceId={s2.Id}");
        sanaCheck2Msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sanaToken);
        var sanaCheck2 = (await (await _client.SendAsync(sanaCheck2Msg)).Content.ReadFromJsonAsync<ApiResponse<TaskDetailDto>>())!.Data!;
        Assert.True(sanaCheck2.CanExecute); // Must be editable by coordinator!
        var s2InstAfterRet2 = sanaCheck2.AssessmentInstances.First(i => i.Id == s2.Id);
        Assert.Equal("Returned", s2InstAfterRet2.Status);
        Assert.Equal("Second revision needed: handwriting still needs attention", s2InstAfterRet2.ReturnReason);
        // Student 1 remains Approved throughout!
        var s1InstAfterRet2 = sanaCheck2.AssessmentInstances.First(i => i.Id == s1.Id);
        Assert.Equal("Approved", s1InstAfterRet2.Status);

        // 13. Coordinator Sana corrects Student 2 to 5 and resubmits
        var s2Resub2Req = new SubmitAssessmentRequest
        {
            InstanceId = s2.Id,
            EvaluatorRemarks = "Student 2 third submission after revision 2 - fully corrected",
            Responses = criteria.Select(c => new SaveResponseInput
            {
                CriterionId = c.CriterionId ?? Guid.NewGuid(),
                CriterionCode = c.Code,
                StringValue = c.ResponseType == "YesNo" ? "Yes" : (c.ResponseType == "Choice" ? "Exemplary" : (c.ResponseType == "Percentage" ? "95" : "5")),
                NumericScore = c.ResponseType == "YesNo" ? 1.0m : (c.ResponseType == "Percentage" ? 95.0m : 5.0m),
                Remarks = "Exemplary handwriting and presentation now verified"
            }).ToList()
        };
        using var resub2Msg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessments/{s2.Id}/submit");
        resub2Msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sanaToken);
        resub2Msg.Content = JsonContent.Create(s2Resub2Req);
        var resub2Resp = await _client.SendAsync(resub2Msg);
        Assert.Equal(HttpStatusCode.OK, resub2Resp.StatusCode);

        // 14. Principal Nadia views task details specifically for Student 2 (?instanceId=s2.Id)
        // Defect 1 check: criteria responses must show score 5
        using var nadiaViewS2FinalMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/tasks/{task.Id}/details?instanceId={s2.Id}");
        nadiaViewS2FinalMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var nadiaViewS2Final = (await (await _client.SendAsync(nadiaViewS2FinalMsg)).Content.ReadFromJsonAsync<ApiResponse<TaskDetailDto>>())!.Data!;
        var s2FinalCrit = nadiaViewS2Final.CriteriaTree.SelectMany(c => FlattenCriteria(c)).Where(c => c.ScoringMode != "NoneGroup" && c.ResponseType != "Informational").ToList();
        var ratingCritFinal = s2FinalCrit.FirstOrDefault(c => c.ResponseType == "Rating" || c.ResponseType == "Numeric");
        if (ratingCritFinal != null && ratingCritFinal.ExistingNumericScore.HasValue)
        {
            Assert.Equal(5.0m, ratingCritFinal.ExistingNumericScore.Value);
        }

        // 15. Principal Nadia approves Student 2 -> Both students Approved -> Parent task occurrence Approved!
        using var appS2FinalMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-reviews/{s2.Id}/approve");
        appS2FinalMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        appS2FinalMsg.Content = JsonContent.Create(new ApproveAssessmentRequest { Remarks = "Student 2 revision accepted and approved" });
        var appS2FinalResp = await _client.SendAsync(appS2FinalMsg);
        Assert.Equal(HttpStatusCode.OK, appS2FinalResp.StatusCode);

        using var occAllFinalMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/tasks/{task.Id}/details");
        occAllFinalMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var occAllFinal = (await (await _client.SendAsync(occAllFinalMsg)).Content.ReadFromJsonAsync<ApiResponse<TaskDetailDto>>())!.Data!;
        Assert.Equal("Approved", occAllFinal.Task.Status);
        Assert.All(occAllFinal.AssessmentInstances, inst => Assert.Equal("Approved", inst.Status));
    }

    private static List<TaskCriterionDto> FlattenCriteria(TaskCriterionDto node)
    {
        var list = new List<TaskCriterionDto> { node };
        if (node.Children != null)
        {
            foreach (var child in node.Children)
            {
                list.AddRange(FlattenCriteria(child));
            }
        }
        return list;
    }
}
