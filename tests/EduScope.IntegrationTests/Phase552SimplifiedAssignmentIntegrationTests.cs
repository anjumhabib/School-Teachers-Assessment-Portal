using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using EduScope.Application.Common.Helpers;
using EduScope.Contracts.Auth;
using EduScope.Contracts.Common;
using EduScope.Contracts.Dashboard;
using EduScope.Contracts.Staff;
using EduScope.Contracts.Tasks;
using EduScope.Contracts.Templates;
using EduScope.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace EduScope.IntegrationTests;

[Collection(EduScopeTestCollection.Name)]
public class Phase552SimplifiedAssignmentIntegrationTests : IClassFixture<EduScopeApiTestFactory>
{
    private readonly HttpClient _client;

    public Phase552SimplifiedAssignmentIntegrationTests(EduScopeApiTestFactory factory)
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
    private async Task<string> GetTeacherAyeshaTokenAsync() => await GetTokenAsync("ayesha@greenfield.edu.pk");

    [Fact]
    public async Task Scenario01_Principal_CreateOneTimeAssignment_GeneratesImmediateOccurrence_AndNullsNextOccurrenceDate()
    {
        var principalToken = await GetPrincipalNadiaTokenAsync();

        // 1. Get published template
        using var tplReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/assessment-templates");
        tplReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var tplResp = await _client.SendAsync(tplReq);
        var tplBody = await tplResp.Content.ReadFromJsonAsync<ApiResponse<List<AssessmentTemplateDto>>>();
        var tpl = tplBody!.Data!.First(t => t.Code == "TMP-101");

        // 2. Get Sana's coordinator user ID
        using var staffReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/staff?role=Coordinator");
        staffReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var staffResp = await _client.SendAsync(staffReq);
        var staffBody = await staffResp.Content.ReadFromJsonAsync<ApiResponse<List<StaffDto>>>();
        var sana = staffBody!.Data!.First(s => s.Email == "sana@greenfield.edu.pk");

        // 3. Create One-Time assignment plan with immediate generation
        var scheduledDate = SchoolDateTimeHelper.GetLocalToday();
        var planTitle = $"Phase 5.5.2 One-Time Observation {Guid.NewGuid().ToString("N")[..6]}";
        var createReq = new CreateAssignmentPlanRequest
        {
            Title = planTitle,
            Instructions = "Phase 5.5.2 one-time auto-occurrence verification",
            TemplateId = tpl.Id,
            AssigneeUserId = sana.UserId,
            TargetType = "Teacher",
            ExecutionMode = "SingleTarget",
            Frequency = "OneTime",
            StartDate = scheduledDate,
            DueDaysOffset = 2,
            GenerateImmediateOccurrence = true
        };

        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessment-assignments");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        req.Content = JsonContent.Create(createReq);

        var response = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<ApiResponse<AssignmentPlanDto>>();
        Assert.NotNull(body?.Data);
        var plan = body.Data;

        // Verify plan properties
        Assert.Equal(planTitle, plan.Title);
        Assert.Equal("Active", plan.Status);
        Assert.Equal("OneTime", plan.Frequency);
        Assert.Equal(scheduledDate, plan.StartDate.Date);
        Assert.Equal(scheduledDate, plan.LastOccurrenceDate?.Date);

        // NextOccurrenceDate MUST be null for One-Time assignments once generated
        Assert.Null(plan.NextOccurrenceDate);

        // TotalOccurrencesCount MUST be exactly 1
        Assert.Equal(1, plan.TotalOccurrencesCount);

        // 4. Verify task occurrence exists in Sana's task queue
        var sanaToken = await GetCoordinatorSanaTokenAsync();
        using var taskReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/tasks/my");
        taskReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sanaToken);
        var taskResp = await _client.SendAsync(taskReq);
        Assert.Equal(HttpStatusCode.OK, taskResp.StatusCode);

        var taskBody = await taskResp.Content.ReadFromJsonAsync<ApiResponse<List<TaskDto>>>();
        Assert.NotNull(taskBody?.Data);
        var matchedTask = taskBody.Data.FirstOrDefault(t => t.AssignmentPlanId == plan.Id);
        Assert.NotNull(matchedTask);
        Assert.Equal(scheduledDate, matchedTask.ScheduledDate.Date);
        Assert.Equal("Scheduled", matchedTask.Status);
    }

    [Fact]
    public async Task Scenario02_Principal_CreateFutureOneTimeAssignment_PreservesExactFutureScheduledDate()
    {
        var principalToken = await GetPrincipalNadiaTokenAsync();

        using var tplReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/assessment-templates");
        tplReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var tplResp = await _client.SendAsync(tplReq);
        var tplBody = await tplResp.Content.ReadFromJsonAsync<ApiResponse<List<AssessmentTemplateDto>>>();
        var tpl = tplBody!.Data!.First(t => t.Code == "TMP-101");

        using var staffReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/staff?role=Coordinator");
        staffReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var staffResp = await _client.SendAsync(staffReq);
        var staffBody = await staffResp.Content.ReadFromJsonAsync<ApiResponse<List<StaffDto>>>();
        var sana = staffBody!.Data!.First(s => s.Email == "sana@greenfield.edu.pk");

        // Future scheduled date: 5 days from today
        var futureDate = DateTime.UtcNow.Date.AddDays(5);
        var planTitle = $"Phase 5.5.2 Future Scheduled Task {Guid.NewGuid().ToString("N")[..6]}";

        var createReq = new CreateAssignmentPlanRequest
        {
            Title = planTitle,
            Instructions = "Observation scheduled for future date",
            TemplateId = tpl.Id,
            AssigneeUserId = sana.UserId,
            TargetType = "Teacher",
            ExecutionMode = "SingleTarget",
            Frequency = "OneTime",
            StartDate = futureDate,
            DueDaysOffset = 3,
            GenerateImmediateOccurrence = true
        };

        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessment-assignments");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        req.Content = JsonContent.Create(createReq);

        var response = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<ApiResponse<AssignmentPlanDto>>();
        Assert.NotNull(body?.Data);
        var plan = body.Data;

        Assert.Equal(futureDate, plan.StartDate.Date);
        Assert.Equal(futureDate, plan.LastOccurrenceDate?.Date);
        Assert.Null(plan.NextOccurrenceDate);
        Assert.True(plan.TotalOccurrencesCount >= 1);

        // Verify occurrence scheduled date matches futureDate, NOT today!
        var sanaToken = await GetCoordinatorSanaTokenAsync();
        using var taskReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/tasks/my");
        taskReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sanaToken);
        var taskResp = await _client.SendAsync(taskReq);
        Assert.Equal(HttpStatusCode.OK, taskResp.StatusCode);
        var taskBody = await taskResp.Content.ReadFromJsonAsync<ApiResponse<List<TaskDto>>>();
        var matchedTask = taskBody!.Data!.FirstOrDefault(t => t.AssignmentPlanId == plan.Id);

        Assert.NotNull(matchedTask);
        Assert.Equal(futureDate, matchedTask.ScheduledDate.Date);
    }

    [Fact]
    public async Task Scenario03_Principal_CreateWeeklyRecurringAssignment_GeneratesFirstOccurrence_AndAdvancesNextOccurrenceDate()
    {
        var principalToken = await GetPrincipalNadiaTokenAsync();

        using var tplReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/assessment-templates");
        tplReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var tplResp = await _client.SendAsync(tplReq);
        var tplBody = await tplResp.Content.ReadFromJsonAsync<ApiResponse<List<AssessmentTemplateDto>>>();
        var tpl = tplBody!.Data!.First(t => t.Code == "TMP-101");

        using var staffReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/staff?role=Coordinator");
        staffReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var staffResp = await _client.SendAsync(staffReq);
        var staffBody = await staffResp.Content.ReadFromJsonAsync<ApiResponse<List<StaffDto>>>();
        var sana = staffBody!.Data!.First(s => s.Email == "sana@greenfield.edu.pk");

        var startDate = SchoolDateTimeHelper.GetLocalToday();
        var planTitle = $"Phase 5.5.2 Recurring Weekly Plan {Guid.NewGuid().ToString("N")[..6]}";

        var createReq = new CreateAssignmentPlanRequest
        {
            Title = planTitle,
            Instructions = "Weekly classroom observation schedule",
            TemplateId = tpl.Id,
            AssigneeUserId = sana.UserId,
            TargetType = "Teacher",
            ExecutionMode = "SingleTarget",
            Frequency = "Weekly",
            StartDate = startDate,
            DueDaysOffset = 2,
            GenerateImmediateOccurrence = true
        };

        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessment-assignments");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        req.Content = JsonContent.Create(createReq);

        var response = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<ApiResponse<AssignmentPlanDto>>();
        Assert.NotNull(body?.Data);
        var plan = body.Data;

        // First occurrence was generated
        Assert.Equal(startDate, plan.LastOccurrenceDate?.Date);
        Assert.Equal(1, plan.TotalOccurrencesCount);

        // NextOccurrenceDate is advanced into the future (after startDate)
        Assert.NotNull(plan.NextOccurrenceDate);
        Assert.True(plan.NextOccurrenceDate.Value.Date > startDate,
            $"Expected NextOccurrenceDate ({plan.NextOccurrenceDate.Value:yyyy-MM-dd}) > startDate ({startDate:yyyy-MM-dd})");
    }

    [Fact]
    public async Task Scenario04_Teacher_CannotCreateAssignment_ReturnsForbidden403()
    {
        var teacherToken = await GetTeacherAyeshaTokenAsync();

        var createReq = new CreateAssignmentPlanRequest
        {
            Title = "Unauthorized Teacher Attempt",
            TemplateId = Guid.NewGuid(),
            AssigneeUserId = Guid.NewGuid(),
            Frequency = "OneTime",
            StartDate = SchoolDateTimeHelper.GetLocalToday("Pakistan Standard Time")
        };

        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessment-assignments");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", teacherToken);
        req.Content = JsonContent.Create(createReq);

        var response = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Scenario05_GenerateDueOccurrences_SkipsAlreadyGeneratedOneTimeOccurrence()
    {
        var principalToken = await GetPrincipalNadiaTokenAsync();

        // Run batch recurrence generation with 14 days horizon
        var genReq = new GenerateDueOccurrencesRequest
        {
            UpToDate = DateTime.UtcNow.Date.AddDays(14)
        };

        using var req1 = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessment-schedules/generate-due");
        req1.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        req1.Content = JsonContent.Create(genReq);
        var resp1 = await _client.SendAsync(req1);
        Assert.Equal(HttpStatusCode.OK, resp1.StatusCode);

        // Immediate second run must not generate duplicate occurrences
        using var req2 = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessment-schedules/generate-due");
        req2.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        req2.Content = JsonContent.Create(genReq);
        var resp2 = await _client.SendAsync(req2);
        Assert.Equal(HttpStatusCode.OK, resp2.StatusCode);

        var body2 = await resp2.Content.ReadFromJsonAsync<ApiResponse<GenerateDueOccurrencesResult>>();
        Assert.NotNull(body2?.Data);
        Assert.Equal(0, body2.Data.GeneratedCount);
    }

    [Fact]
    public async Task Scenario06_CreateAssignment_WithPastStartDate_ReturnsBadRequest400()
    {
        var principalToken = await GetPrincipalNadiaTokenAsync();

        // 1. Get published template
        using var tplReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/assessment-templates");
        tplReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var tplResp = await _client.SendAsync(tplReq);
        var tplBody = await tplResp.Content.ReadFromJsonAsync<ApiResponse<List<AssessmentTemplateDto>>>();
        var tpl = tplBody!.Data!.First(t => t.Code == "TMP-101");

        // 2. Get Sana's coordinator user ID
        using var staffReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/staff?role=Coordinator");
        staffReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var staffResp = await _client.SendAsync(staffReq);
        var staffBody = await staffResp.Content.ReadFromJsonAsync<ApiResponse<List<StaffDto>>>();
        var sana = staffBody!.Data!.First(s => s.Email == "sana@greenfield.edu.pk");

        // 3. Attempt to create assignment in the past (yesterday)
        var pastDate = DateTime.UtcNow.Date.AddDays(-2);
        var createReq = new CreateAssignmentPlanRequest
        {
            Title = "Invalid Past Dated Assignment",
            TemplateId = tpl.Id,
            AssigneeUserId = sana.UserId,
            TargetType = "Teacher",
            ExecutionMode = "SingleTarget",
            Frequency = "OneTime",
            StartDate = pastDate,
            DueDaysOffset = 2
        };

        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessment-assignments");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        req.Content = JsonContent.Create(createReq);

        var response = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<ApiResponse<object>>();
        Assert.False(body?.Success);
        Assert.Contains("past", body?.Message ?? "", StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Scenario07_CreateAssignment_WithEndDateBeforeStartDate_ReturnsBadRequest400()
    {
        var principalToken = await GetPrincipalNadiaTokenAsync();

        // 1. Get published template
        using var tplReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/assessment-templates");
        tplReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var tplResp = await _client.SendAsync(tplReq);
        var tplBody = await tplResp.Content.ReadFromJsonAsync<ApiResponse<List<AssessmentTemplateDto>>>();
        var tpl = tplBody!.Data!.First(t => t.Code == "TMP-101");

        // 2. Get Sana's coordinator user ID
        using var staffReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/staff?role=Coordinator");
        staffReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var staffResp = await _client.SendAsync(staffReq);
        var staffBody = await staffResp.Content.ReadFromJsonAsync<ApiResponse<List<StaffDto>>>();
        var sana = staffBody!.Data!.First(s => s.Email == "sana@greenfield.edu.pk");

        // 3. Attempt to create recurring assignment with EndDate < StartDate
        var startDate = DateTime.UtcNow.Date.AddDays(5);
        var endDate = DateTime.UtcNow.Date.AddDays(2);
        var createReq = new CreateAssignmentPlanRequest
        {
            Title = "Invalid EndDate Assignment",
            TemplateId = tpl.Id,
            AssigneeUserId = sana.UserId,
            TargetType = "Teacher",
            ExecutionMode = "SingleTarget",
            Frequency = "Weekly",
            StartDate = startDate,
            EndDate = endDate,
            DueDaysOffset = 2
        };

        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessment-assignments");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        req.Content = JsonContent.Create(createReq);

        var response = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<ApiResponse<object>>();
        Assert.False(body?.Success);
        Assert.Contains("earlier than the start date", body?.Message ?? "", StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Scenario08_GenerateDueOccurrences_FeedbackMessage_AccuratelyReportsStatus()
    {
        var principalToken = await GetPrincipalNadiaTokenAsync();

        var genReq = new GenerateDueOccurrencesRequest
        {
            UpToDate = DateTime.UtcNow.Date.AddDays(14)
        };

        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessment-schedules/generate-due");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        req.Content = JsonContent.Create(genReq);

        var resp = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);

        var body = await resp.Content.ReadFromJsonAsync<ApiResponse<GenerateDueOccurrencesResult>>();
        Assert.NotNull(body?.Data);
        Assert.False(string.IsNullOrWhiteSpace(body.Data.Message));
        Assert.True(body.Data.Message.Contains("Evaluated", StringComparison.OrdinalIgnoreCase) ||
                    body.Data.Message.Contains("generated", StringComparison.OrdinalIgnoreCase) ||
                    body.Data.Message.Contains("up-to-date", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Scenario09_CoordinatorDashboard_ExcludesApprovedTasksFromActiveList()
    {
        var coordToken = await GetCoordinatorSanaTokenAsync();

        using var req = new HttpRequestMessage(HttpMethod.Get, "/api/v1/dashboard/summary");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", coordToken);

        var resp = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);

        var body = await resp.Content.ReadFromJsonAsync<ApiResponse<DashboardSummaryDto>>();
        Assert.NotNull(body?.Data);
        Assert.NotNull(body.Data.CoordinatorMetrics);

        // ActiveTasks list should only contain actionable tasks (never Approved or Cancelled)
        foreach (var task in body.Data.ActiveTasks)
        {
            Assert.NotEqual("Approved", task.Status);
            Assert.NotEqual("Cancelled", task.Status);
        }
    }

    [Fact]
    public async Task Scenario10_OneTimeAssignment_CreatesExactSingleTaskOccurrence_AndSingleAssessmentInstance()
    {
        var principalToken = await GetPrincipalNadiaTokenAsync();

        // 1. Get published template
        using var tplReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/assessment-templates");
        tplReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var tplResp = await _client.SendAsync(tplReq);
        var tplBody = await tplResp.Content.ReadFromJsonAsync<ApiResponse<List<AssessmentTemplateDto>>>();
        var tpl = tplBody!.Data!.First(t => t.Code == "TMP-101");

        // 2. Get Sana's coordinator user ID
        using var staffReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/staff?role=Coordinator");
        staffReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var staffResp = await _client.SendAsync(staffReq);
        var staffBody = await staffResp.Content.ReadFromJsonAsync<ApiResponse<List<StaffDto>>>();
        var sana = staffBody!.Data!.First(s => s.Email == "sana@greenfield.edu.pk");

        // 3. Create One-Time teacher assignment
        var scheduledDate = SchoolDateTimeHelper.GetLocalToday();
        var planTitle = $"Scenario10 Single Occurrence Check {Guid.NewGuid().ToString("N")[..6]}";
        var createReq = new CreateAssignmentPlanRequest
        {
            Title = planTitle,
            Instructions = "Verifying strictly single task occurrence and assessment instance creation",
            TemplateId = tpl.Id,
            AssigneeUserId = sana.UserId,
            TargetType = "Teacher",
            ExecutionMode = "SingleTarget",
            Frequency = "OneTime",
            StartDate = scheduledDate,
            DueDaysOffset = 2,
            GenerateImmediateOccurrence = true
        };

        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessment-assignments");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        req.Content = JsonContent.Create(createReq);

        var response = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<ApiResponse<AssignmentPlanDto>>();
        Assert.NotNull(body?.Data);
        var plan = body.Data;

        // Verify strictly 1 occurrence reported in DTO
        Assert.Equal(1, plan.TotalOccurrencesCount);
        Assert.Equal(0, plan.CompletedOccurrencesCount);
        Assert.Null(plan.NextOccurrenceDate);
        Assert.Equal(scheduledDate, plan.LastOccurrenceDate?.Date);

        // 4. Verify calling generate-due on this plan creates 0 new occurrences and returns clear feedback
        var genReq = new GenerateDueOccurrencesRequest
        {
            AssignmentPlanId = plan.Id,
            UpToDate = scheduledDate.AddDays(14)
        };

        using var genHttpReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessment-schedules/generate-due");
        genHttpReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        genHttpReq.Content = JsonContent.Create(genReq);

        var genResp = await _client.SendAsync(genHttpReq);
        Assert.Equal(HttpStatusCode.OK, genResp.StatusCode);

        var genBody = await genResp.Content.ReadFromJsonAsync<ApiResponse<GenerateDueOccurrencesResult>>();
        Assert.NotNull(genBody?.Data);
        Assert.Equal(0, genBody.Data.GeneratedCount);
        Assert.Contains("already scheduled", genBody.Data.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("No additional assessments were created", genBody.Data.Message, StringComparison.OrdinalIgnoreCase);
    }
}
