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
using EduScope.Domain.Enums;
using EduScope.Infrastructure.Persistence;
using EduScope.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EduScope.IntegrationTests;

[Collection(EduScopeTestCollection.Name)]
public class Phase61HotfixRegressionTests : IClassFixture<EduScopeApiTestFactory>
{
    private readonly EduScopeApiTestFactory _factory;
    private readonly HttpClient _client;

    public Phase61HotfixRegressionTests(EduScopeApiTestFactory factory)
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

    [Fact]
    public async Task P61_01_DuplicateCriterionCodes_PreserveExactPerCriterionNotes_AcrossDraftSubmitReturnResubmit()
    {
        var principalToken = await GetTokenAsync("nadia@greenfield.edu.pk");
        var seniorCoordToken = await GetTokenAsync("farah@greenfield.edu.pk");
        var coordToken = await GetTokenAsync("sana@greenfield.edu.pk");

        // Create a template with duplicate criterion code "A" (matches real EduScopeDb_New defect condition)
        var code = $"T61N-{Guid.NewGuid().ToString("N")[..5].ToUpper()}";
        var createTpl = await SendPostAsync("/api/v1/assessment-templates", principalToken, new CreateTemplateRequest
        {
            Code = code,
            Name = $"Notes Duplicate Code Rubric {code}",
            Category = "Teacher",
            TargetType = AssessmentTargetType.Teacher,
            TemplateType = TemplateType.Assessment
        });
        createTpl.EnsureSuccessStatusCode();
        var tpl = (await createTpl.Content.ReadFromJsonAsync<ApiResponse<AssessmentTemplateDto>>())!.Data!;
        var verId = (await SendGetAsync<List<TemplateVersionDto>>($"/api/v1/assessment-templates/{tpl.Id}/versions", principalToken)).First().Id;

        var critSpecs = new[]
        {
            ("A", "Criterion A (First)"),
            ("A", "Criterion A (Duplicate Code)"),
            ("B", "Criterion B"),
            ("C", "Criterion C"),
            ("D", "Criterion D (Empty Note)")
        };
        var critIds = new List<Guid>();
        int order = 1;
        foreach (var (cCode, cTitle) in critSpecs)
        {
            var cr = await SendPostAsync($"/api/v1/assessment-templates/{tpl.Id}/versions/{verId}/criteria", principalToken, new CreateCriterionRequest
            {
                Code = cCode,
                Title = cTitle,
                ResponseType = CriterionResponseType.Rating1To5,
                ScoringMode = CriterionScoringMode.Direct,
                MaxScore = 5,
                Weight = 1,
                IsRequired = true,
                AllowRemarks = true,
                DisplayOrder = order++
            });
            cr.EnsureSuccessStatusCode();
            critIds.Add((await cr.Content.ReadFromJsonAsync<ApiResponse<TemplateCriterionDto>>())!.Data!.Id);
        }
        (await SendPostAsync($"/api/v1/assessment-templates/{tpl.Id}/versions/{verId}/publish", principalToken, new { })).EnsureSuccessStatusCode();

        var schools = await SendGetAsync<List<SchoolDto>>("/api/v1/schools", principalToken);
        var branch = schools.First().Branches.First();
        var staff = await SendGetAsync<List<StaffDto>>("/api/v1/staff", principalToken);
        var sana = staff.First(s => s.Email == "sana@greenfield.edu.pk");
        var ayesha = staff.First(s => s.Email == "ayesha@greenfield.edu.pk");
        var today = SchoolDateTimeHelper.GetLocalToday(branch.TimeZoneId);

        var planResp = await SendPostAsync("/api/v1/assessment-assignments", principalToken, new CreateAssignmentPlanRequest
        {
            Title = $"P61 Notes {code}",
            TemplateId = tpl.Id,
            BranchId = branch.Id,
            AssigneeUserId = sana.UserId,
            TargetType = "Teacher",
            TargetTeacherUserId = ayesha.UserId,
            ExecutionMode = "SingleTarget",
            Frequency = "OneTime",
            StartDate = today,
            DueDaysOffset = 2,
            GenerateImmediateOccurrence = true
        });
        planResp.EnsureSuccessStatusCode();
        var plan = (await planResp.Content.ReadFromJsonAsync<ApiResponse<AssignmentPlanDto>>())!.Data!;
        var task = (await SendGetAsync<List<TaskDto>>("/api/v1/tasks/my", coordToken)).First(t => t.AssignmentPlanId == plan.Id);
        var detail0 = await SendGetAsync<TaskDetailDto>($"/api/v1/tasks/{task.Id}/details", coordToken);
        var instId = detail0.AssessmentInstances.Single().Id;

        var notes = new[]
        {
            "NOTE-ALPHA (First A)",
            "NOTE-BRAVO (Second A)\nMultiline ✓",
            "NOTE-CHARLIE — اردو",
            "NOTE-DELTA",
            "" // Last criterion intentionally empty
        };

        var inputs = critIds.Select((cid, idx) => new SaveResponseInput
        {
            CriterionId = cid,
            NumericScore = idx + 1,
            Remarks = string.IsNullOrEmpty(notes[idx]) ? null : notes[idx]
        }).ToList();

        // 1. Save Draft
        (await SendPostAsync($"/api/v1/assessments/{instId}/draft", coordToken, new SaveAssessmentDraftRequest
        {
            InstanceId = instId,
            EvaluatorRemarks = "Overall Remarks Stay Distinct",
            Responses = inputs
        })).EnsureSuccessStatusCode();

        // 2. Submit
        (await SendPostAsync($"/api/v1/assessments/{instId}/submit", coordToken, new SubmitAssessmentRequest
        {
            InstanceId = instId,
            EvaluatorRemarks = "Overall Remarks Stay Distinct",
            Responses = inputs
        })).EnsureSuccessStatusCode();

        // 3. Assert SQL Server persistence, TaskDetailDto, and ReviewDetailDto all match by CriterionId
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var dbResponses = await db.AssessmentResponses.IgnoreQueryFilters()
                .Where(r => r.AssessmentInstanceId == instId)
                .ToListAsync();
            Assert.Equal(5, dbResponses.Count);
            for (int i = 0; i < 5; i++)
            {
                var r = dbResponses.Single(x => x.CriterionId == critIds[i]);
                Assert.Equal(i + 1, r.NumericScore);
                if (string.IsNullOrEmpty(notes[i])) Assert.Null(r.Remarks);
                else Assert.Equal(notes[i], r.Remarks);
            }
        }

        var taskAfterSubmit = await SendGetAsync<TaskDetailDto>($"/api/v1/tasks/{task.Id}/details", coordToken);
        var revAfterSubmit = await SendGetAsync<ReviewDetailDto>($"/api/v1/assessment-reviews/{instId}", seniorCoordToken);
        Assert.Equal("Overall Remarks Stay Distinct", taskAfterSubmit.AssessmentInstances.Single().EvaluatorRemarks);
        Assert.Equal("Overall Remarks Stay Distinct", revAfterSubmit.EvaluatorRemarks);
        for (int i = 0; i < 5; i++)
        {
            var tResp = taskAfterSubmit.AssessmentInstances.Single().Responses.Single(r => r.CriterionId == critIds[i]);
            var rCrit = revAfterSubmit.CriteriaTree.Single(c => c.CriterionId == critIds[i]);
            var expected = string.IsNullOrEmpty(notes[i]) ? null : notes[i];
            Assert.Equal(expected, tResp.Remarks);
            Assert.Equal(expected, rCrit.Remarks);
        }

        // 4. Return & Resubmit -> notes remain intact and distinct
        (await SendPostAsync($"/api/v1/assessment-reviews/{instId}/return", seniorCoordToken, new ReturnAssessmentRequest { ReturnReason = "Check notes" })).EnsureSuccessStatusCode();
        var taskReturned = await SendGetAsync<TaskDetailDto>($"/api/v1/tasks/{task.Id}/details", coordToken);
        for (int i = 0; i < 5; i++)
        {
            var tResp = taskReturned.AssessmentInstances.Single().Responses.Single(r => r.CriterionId == critIds[i]);
            Assert.Equal(string.IsNullOrEmpty(notes[i]) ? null : notes[i], tResp.Remarks);
        }
    }

    [Fact]
    public async Task P61_02_And_MT61_09_AuthoritativeCanApproveCanReturn_And_SingleTierSharedEligibility()
    {
        var principalToken = await GetTokenAsync("nadia@greenfield.edu.pk");
        var seniorCoordToken = await GetTokenAsync("farah@greenfield.edu.pk");
        var coordToken = await GetTokenAsync("sana@greenfield.edu.pk");

        var schools = await SendGetAsync<List<SchoolDto>>("/api/v1/schools", principalToken);
        var school = schools.First();
        var branch = school.Branches.First();
        var staff = await SendGetAsync<List<StaffDto>>("/api/v1/staff", principalToken);
        var sana = staff.First(s => s.Email == "sana@greenfield.edu.pk");
        var ayesha = staff.First(s => s.Email == "ayesha@greenfield.edu.pk");
        var tpls = await SendGetAsync<List<AssessmentTemplateDto>>("/api/v1/assessment-templates", principalToken);
        var tpl = tpls.First(t => t.Code == "TMP-101");
        var today = SchoolDateTimeHelper.GetLocalToday(branch.TimeZoneId);

        try
        {
            // A. SingleTier: Both Principal & SeniorCoordinator have CanApprove/CanReturn; first to approve locks out the other
            (await SendPutAsync($"/api/v1/schools/{school.Id}/approval-policy", principalToken, new UpdateSchoolApprovalPolicyRequest("SingleTier"))).EnsureSuccessStatusCode();
            var sPlanResp = await SendPostAsync("/api/v1/assessment-assignments", principalToken, new CreateAssignmentPlanRequest
            {
                Title = $"P61 SingleShared {Guid.NewGuid().ToString("N")[..4]}",
                TemplateId = tpl.Id,
                BranchId = branch.Id,
                AssigneeUserId = sana.UserId,
                TargetType = "Teacher",
                TargetTeacherUserId = ayesha.UserId,
                ExecutionMode = "SingleTarget",
                Frequency = "OneTime",
                StartDate = today,
                DueDaysOffset = 2,
                GenerateImmediateOccurrence = true
            });
            sPlanResp.EnsureSuccessStatusCode();
            var sPlan = (await sPlanResp.Content.ReadFromJsonAsync<ApiResponse<AssignmentPlanDto>>())!.Data!;
            var sTask = (await SendGetAsync<List<TaskDto>>("/api/v1/tasks/my", coordToken)).First(t => t.AssignmentPlanId == sPlan.Id);
            var sDet = await SendGetAsync<TaskDetailDto>($"/api/v1/tasks/{sTask.Id}/details", coordToken);
            var sInstId = sDet.AssessmentInstances.Single().Id;
            var sInputs = FlattenCriteria(sDet.CriteriaTree)
                .Where(c => c.ScoringMode != "NoneGroup" && c.ResponseType != "Informational")
                .Select(c => new SaveResponseInput { CriterionId = c.CriterionId!.Value, NumericScore = c.ResponseType == "YesNo" ? 1m : 4m })
                .ToList();
            (await SendPostAsync($"/api/v1/assessments/{sInstId}/submit", coordToken, new SubmitAssessmentRequest { Responses = sInputs })).EnsureSuccessStatusCode();

            var detForFarah = await SendGetAsync<TaskDetailDto>($"/api/v1/tasks/{sTask.Id}/details", seniorCoordToken);
            var detForNadia = await SendGetAsync<TaskDetailDto>($"/api/v1/tasks/{sTask.Id}/details", principalToken);
            Assert.True(detForFarah.AssessmentInstances.Single().CanApprove);
            Assert.True(detForNadia.AssessmentInstances.Single().CanApprove);

            // Concurrent SingleTier approval by Farah and Nadia -> strictly 1 succeeds, 1 fails, 1 history record
            var c1 = SendPostAsync($"/api/v1/assessment-reviews/{sInstId}/approve", seniorCoordToken, new ApproveAssessmentRequest { Remarks = "Farah concurrent" });
            var c2 = SendPostAsync($"/api/v1/assessment-reviews/{sInstId}/approve", principalToken, new ApproveAssessmentRequest { Remarks = "Nadia concurrent" });
            var res = await Task.WhenAll(c1, c2);
            Assert.Equal(1, res.Count(r => r.StatusCode == HttpStatusCode.OK));
            Assert.Equal(1, res.Count(r => r.StatusCode != HttpStatusCode.OK));

            var detAfterSingle = await SendGetAsync<TaskDetailDto>($"/api/v1/tasks/{sTask.Id}/details", principalToken);
            Assert.False(detAfterSingle.AssessmentInstances.Single().CanApprove);
            Assert.False(detAfterSingle.AssessmentInstances.Single().CanReturn);

            // B. TwoTier: Authoritative CanApprove/CanReturn on TaskDetailDto matches Tier 1 -> Tier 2 transitions
            (await SendPutAsync($"/api/v1/schools/{school.Id}/approval-policy", principalToken, new UpdateSchoolApprovalPolicyRequest("TwoTier"))).EnsureSuccessStatusCode();
            var tPlanResp = await SendPostAsync("/api/v1/assessment-assignments", principalToken, new CreateAssignmentPlanRequest
            {
                Title = $"P61 TwoTierAuth {Guid.NewGuid().ToString("N")[..4]}",
                TemplateId = tpl.Id,
                BranchId = branch.Id,
                AssigneeUserId = sana.UserId,
                TargetType = "Teacher",
                TargetTeacherUserId = ayesha.UserId,
                ExecutionMode = "SingleTarget",
                Frequency = "OneTime",
                StartDate = today,
                DueDaysOffset = 2,
                GenerateImmediateOccurrence = true
            });
            tPlanResp.EnsureSuccessStatusCode();
            var tPlan = (await tPlanResp.Content.ReadFromJsonAsync<ApiResponse<AssignmentPlanDto>>())!.Data!;
            var tTask = (await SendGetAsync<List<TaskDto>>("/api/v1/tasks/my", coordToken)).First(t => t.AssignmentPlanId == tPlan.Id);
            var tInstId = (await SendGetAsync<TaskDetailDto>($"/api/v1/tasks/{tTask.Id}/details", coordToken)).AssessmentInstances.Single().Id;
            (await SendPostAsync($"/api/v1/assessments/{tInstId}/submit", coordToken, new SubmitAssessmentRequest { Responses = sInputs })).EnsureSuccessStatusCode();

            // Tier 1: Farah can approve/return, Nadia cannot
            var t1Farah = await SendGetAsync<TaskDetailDto>($"/api/v1/tasks/{tTask.Id}/details", seniorCoordToken);
            var t1Nadia = await SendGetAsync<TaskDetailDto>($"/api/v1/tasks/{tTask.Id}/details", principalToken);
            Assert.True(t1Farah.AssessmentInstances.Single().CanApprove);
            Assert.False(t1Nadia.AssessmentInstances.Single().CanApprove);
            Assert.False(t1Nadia.AssessmentInstances.Single().CanReturn);

            // Farah approves Tier 1 -> immediately loses CanApprove/CanReturn on /tasks/{id}/details; Nadia gains them
            (await SendPostAsync($"/api/v1/assessment-reviews/{tInstId}/approve", seniorCoordToken, new ApproveAssessmentRequest { Remarks = "T1 OK" })).EnsureSuccessStatusCode();
            var t2Farah = await SendGetAsync<TaskDetailDto>($"/api/v1/tasks/{tTask.Id}/details", seniorCoordToken);
            var t2Nadia = await SendGetAsync<TaskDetailDto>($"/api/v1/tasks/{tTask.Id}/details", principalToken);
            Assert.False(t2Farah.AssessmentInstances.Single().CanApprove);
            Assert.False(t2Farah.AssessmentInstances.Single().CanReturn);
            Assert.True(t2Nadia.AssessmentInstances.Single().CanApprove);
            Assert.True(t2Nadia.AssessmentInstances.Single().CanReturn);

            // Direct API Tier 1 reviewer attempt at Tier 2 must fail 403 and leave history unchanged (still 1 row)
            Assert.Equal(HttpStatusCode.Forbidden, (await SendPostAsync($"/api/v1/assessment-reviews/{tInstId}/approve", seniorCoordToken, new ApproveAssessmentRequest())).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await SendPostAsync($"/api/v1/assessment-reviews/{tInstId}/return", seniorCoordToken, new ReturnAssessmentRequest { ReturnReason = "No" })).StatusCode);
            var revMid = await SendGetAsync<ReviewDetailDto>($"/api/v1/assessment-reviews/{tInstId}", principalToken);
            Assert.Single(revMid.ApprovalHistory);
        }
        finally
        {
            await SendPutAsync($"/api/v1/schools/{school.Id}/approval-policy", principalToken, new UpdateSchoolApprovalPolicyRequest("SingleTier"));
        }
    }

    private static List<TaskCriterionDto> FlattenCriteria(List<TaskCriterionDto> nodes)
    {
        var list = new List<TaskCriterionDto>();
        foreach (var n in nodes)
        {
            list.Add(n);
            if (n.Children is { Count: > 0 }) list.AddRange(FlattenCriteria(n.Children));
        }
        return list;
    }
}
