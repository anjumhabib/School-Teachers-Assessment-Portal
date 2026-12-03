using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Reflection;
using System.Security.Claims;
using System.Text.Encodings.Web;
using EduScope.Application.Common.Helpers;
using EduScope.Contracts.Academic;
using EduScope.Contracts.Auth;
using EduScope.Contracts.Common;
using EduScope.Contracts.Dashboard;
using EduScope.Contracts.Packages;
using EduScope.Contracts.Staff;
using EduScope.Contracts.Students;
using EduScope.Contracts.Subscriptions;
using EduScope.Contracts.Tasks;
using EduScope.Contracts.TeacherForms;
using EduScope.Contracts.Templates;
using EduScope.Contracts.Tenancy;
using EduScope.Domain.Enums;
using EduScope.IntegrationTests.Infrastructure;
using EduScope.Web.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Xunit;

namespace EduScope.IntegrationTests;

[Collection(EduScopeTestCollection.Name)]
public class Phase553CoordinatorUxIntegrationTests : IClassFixture<EduScopeApiTestFactory>
{
    private readonly HttpClient _client;

    public Phase553CoordinatorUxIntegrationTests(EduScopeApiTestFactory factory)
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

    private Task<string> GetPrincipalNadiaTokenAsync() => GetTokenAsync("nadia@greenfield.edu.pk");
    private Task<string> GetCoordinatorSanaTokenAsync() => GetTokenAsync("sana@greenfield.edu.pk");
    private Task<string> GetTeacherAyeshaTokenAsync() => GetTokenAsync("ayesha@greenfield.edu.pk");
    private Task<string> GetBeaconCoordinatorTokenAsync() => GetTokenAsync("coordinator@beacon.edu.pk");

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

    private async Task<(Guid TemplateId, Guid GroupId, Guid RatingCritId, Guid NumericCritId, Guid YesNoCritId, Guid NaCritId)>
        CreateRichPublishedTemplateAsync(string principalToken, AssessmentTargetType targetType)
    {
        var tplCode = $"TPL553-{Guid.NewGuid().ToString("N")[..5].ToUpper()}";
        var createTpl = await SendPostAsync("/api/v1/assessment-templates", principalToken, new CreateTemplateRequest
        {
            Code = tplCode,
            Name = $"Phase 5.5.3 Rubric {tplCode}",
            Category = targetType == AssessmentTargetType.Student ? "Student" : "Teacher",
            TargetType = targetType,
            TemplateType = TemplateType.Assessment
        });
        createTpl.EnsureSuccessStatusCode();
        var tpl = (await createTpl.Content.ReadFromJsonAsync<ApiResponse<AssessmentTemplateDto>>())!.Data!;

        var versions = await SendGetAsync<List<TemplateVersionDto>>($"/api/v1/assessment-templates/{tpl.Id}/versions", principalToken);
        var verId = versions.First().Id;

        var grpResp = await SendPostAsync($"/api/v1/assessment-templates/{tpl.Id}/versions/{verId}/criteria", principalToken, new CreateCriterionRequest
        {
            Code = "GRP-1",
            Title = "Pedagogical Practice",
            Description = "Classroom delivery quality",
            ResponseType = CriterionResponseType.Informational,
            ScoringMode = CriterionScoringMode.NoneGroup,
            MaxScore = 0,
            Weight = 0,
            IsRequired = false,
            DisplayOrder = 1
        });
        grpResp.EnsureSuccessStatusCode();
        var grp = (await grpResp.Content.ReadFromJsonAsync<ApiResponse<TemplateCriterionDto>>())!.Data!;

        var rResp = await SendPostAsync($"/api/v1/assessment-templates/{tpl.Id}/versions/{verId}/criteria", principalToken, new CreateCriterionRequest
        {
            ParentId = grp.Id,
            Code = "R-1",
            Title = "Student Engagement & Questioning",
            Description = "Observe active participation",
            ResponseType = CriterionResponseType.Rating1To5,
            ScoringMode = CriterionScoringMode.Direct,
            MaxScore = 5,
            Weight = 40,
            IsRequired = true,
            AllowRemarks = true,
            DisplayOrder = 2
        });
        rResp.EnsureSuccessStatusCode();
        var rCrit = (await rResp.Content.ReadFromJsonAsync<ApiResponse<TemplateCriterionDto>>())!.Data!;

        var nResp = await SendPostAsync($"/api/v1/assessment-templates/{tpl.Id}/versions/{verId}/criteria", principalToken, new CreateCriterionRequest
        {
            ParentId = grp.Id,
            Code = "N-1",
            Title = "Written Practice Marks",
            ResponseType = CriterionResponseType.NumericMarks,
            ScoringMode = CriterionScoringMode.Direct,
            MinScore = 0,
            MaxScore = 10,
            Weight = 30,
            IsRequired = true,
            AllowRemarks = true,
            DisplayOrder = 3
        });
        nResp.EnsureSuccessStatusCode();
        var nCrit = (await nResp.Content.ReadFromJsonAsync<ApiResponse<TemplateCriterionDto>>())!.Data!;

        var yResp = await SendPostAsync($"/api/v1/assessment-templates/{tpl.Id}/versions/{verId}/criteria", principalToken, new CreateCriterionRequest
        {
            Code = "Y-1",
            Title = "Lesson Plan Available",
            ResponseType = CriterionResponseType.YesNo,
            ScoringMode = CriterionScoringMode.Direct,
            MaxScore = 1,
            Weight = 15,
            IsRequired = true,
            AllowRemarks = false,
            DisplayOrder = 4
        });
        yResp.EnsureSuccessStatusCode();
        var yCrit = (await yResp.Content.ReadFromJsonAsync<ApiResponse<TemplateCriterionDto>>())!.Data!;

        var naResp = await SendPostAsync($"/api/v1/assessment-templates/{tpl.Id}/versions/{verId}/criteria", principalToken, new CreateCriterionRequest
        {
            Code = "NA-1",
            Title = "Science Lab Equipment Usage",
            ResponseType = CriterionResponseType.Rating1To5,
            ScoringMode = CriterionScoringMode.Direct,
            MaxScore = 5,
            Weight = 15,
            IsRequired = true,
            AllowNotApplicable = true,
            AllowRemarks = true,
            RequireRemarks = true,
            DisplayOrder = 5
        });
        naResp.EnsureSuccessStatusCode();
        var naCrit = (await naResp.Content.ReadFromJsonAsync<ApiResponse<TemplateCriterionDto>>())!.Data!;

        var pub = await SendPostAsync($"/api/v1/assessment-templates/{tpl.Id}/versions/{verId}/publish", principalToken, new PublishTemplateVersionRequest
        {
            ChangeSummary = "Publish Phase 5.5.3 test rubric"
        });
        pub.EnsureSuccessStatusCode();

        return (tpl.Id, grp.Id, rCrit.Id, nCrit.Id, yCrit.Id, naCrit.Id);
    }

    [Fact]
    public async Task Scenario01_TaskBuckets_CategorizeScheduledVsStartedDraft_Returned_Submitted_Approved_Accurately()
    {
        var principalToken = await GetPrincipalNadiaTokenAsync();
        var sanaToken = await GetCoordinatorSanaTokenAsync();

        var tpl = await CreateRichPublishedTemplateAsync(principalToken, AssessmentTargetType.Teacher);
        var coordinators = await SendGetAsync<List<StaffDto>>("/api/v1/staff?role=Coordinator", principalToken);
        var sana = coordinators.First(c => c.Email == "sana@greenfield.edu.pk");

        var today = SchoolDateTimeHelper.GetLocalToday("Pakistan Standard Time");
        var planResp = await SendPostAsync("/api/v1/assessment-assignments", principalToken, new CreateAssignmentPlanRequest
        {
            Title = $"553 Bucket Lifecycle {Guid.NewGuid().ToString("N")[..6]}",
            TemplateId = tpl.TemplateId,
            AssigneeUserId = sana.UserId,
            TargetType = "Teacher",
            ExecutionMode = "SingleTarget",
            Frequency = "OneTime",
            StartDate = today,
            DueDaysOffset = 2,
            GenerateImmediateOccurrence = true
        });
        planResp.EnsureSuccessStatusCode();
        var plan = (await planResp.Content.ReadFromJsonAsync<ApiResponse<AssignmentPlanDto>>())!.Data!;

        // 1. Newly assigned -> To Do bucket (even after opening /details without saving)
        var todoTasks = await SendGetAsync<List<TaskDto>>("/api/v1/tasks/my?tab=todo", sanaToken);
        var createdTask = todoTasks.FirstOrDefault(t => t.AssignmentPlanId == plan.Id);
        Assert.NotNull(createdTask);
        Assert.Equal("todo", createdTask.TaskBucket);
        Assert.Equal("Scheduled", createdTask.Status);

        // Open details (creates empty Draft instance, no responses saved)
        var details = await SendGetAsync<TaskDetailDto>($"/api/v1/tasks/{createdTask.Id}/details", sanaToken);
        Assert.True(details.CanExecute);
        Assert.True(details.IsEvaluator);
        var inst = details.AssessmentInstances.First();

        // Still remains in To Do because no saved work exists!
        var stillTodo = await SendGetAsync<List<TaskDto>>("/api/v1/tasks/my?tab=todo", sanaToken);
        Assert.Contains(stillTodo, t => t.Id == createdTask.Id);

        // Legacy ?tab=pending compatibility also includes it
        var legacyPending = await SendGetAsync<List<TaskDto>>("/api/v1/tasks/my?tab=pending", sanaToken);
        Assert.Contains(legacyPending, t => t.Id == createdTask.Id);

        // 2. Save partial draft with NumericMarks = 0 and YesNo = No (0) -> moves to In Progress
        var draftResp = await SendPostAsync($"/api/v1/assessments/{inst.Id}/draft", sanaToken, new SaveAssessmentDraftRequest
        {
            InstanceId = inst.Id,
            EvaluatorRemarks = "Initial partial draft",
            Responses = new List<SaveResponseInput>
            {
                new() { CriterionId = tpl.NumericCritId, NumericScore = 0m, StringValue = "0" },
                new() { CriterionId = tpl.YesNoCritId, NumericScore = 0m, StringValue = "No" }
            }
        });
        Assert.Equal(HttpStatusCode.OK, draftResp.StatusCode);

        var inProgressList = await SendGetAsync<List<TaskDto>>("/api/v1/tasks/my?tab=in-progress", sanaToken);
        var inProgTask = inProgressList.FirstOrDefault(t => t.Id == createdTask.Id);
        Assert.NotNull(inProgTask);
        Assert.Equal("in-progress", inProgTask.TaskBucket);
        Assert.True(inProgTask.HasSavedWork);

        var legacyInProg = await SendGetAsync<List<TaskDto>>("/api/v1/tasks/my?tab=inprogress", sanaToken);
        Assert.Contains(legacyInProg, t => t.Id == createdTask.Id);

        // Verify exact numeric zero preserved
        var afterDraftDet = await SendGetAsync<TaskDetailDto>($"/api/v1/tasks/{createdTask.Id}/details", sanaToken);
        var numResp = afterDraftDet.AssessmentInstances.First().Responses.First(r => r.CriterionId == tpl.NumericCritId);
        var yesNoResp = afterDraftDet.AssessmentInstances.First().Responses.First(r => r.CriterionId == tpl.YesNoCritId);
        Assert.Equal(0m, numResp.NumericScore);
        Assert.Equal("0", numResp.StringValue);
        Assert.Equal(0m, yesNoResp.NumericScore);
        Assert.Equal("No", yesNoResp.StringValue);

        // 3. Validate N/A without reason AND RequireRemarks validation on submit
        var invalidNaSubmit = await SendPostAsync($"/api/v1/assessments/{inst.Id}/submit", sanaToken, new SubmitAssessmentRequest
        {
            InstanceId = inst.Id,
            Responses = new List<SaveResponseInput>
            {
                new() { CriterionId = tpl.RatingCritId, NumericScore = 4m, StringValue = "4" },
                new() { CriterionId = tpl.NumericCritId, NumericScore = 0m, StringValue = "0" },
                new() { CriterionId = tpl.YesNoCritId, NumericScore = 0m, StringValue = "No" },
                new() { CriterionId = tpl.NaCritId, IsNotApplicable = true, NotApplicableReason = "" }
            }
        });
        Assert.Equal(HttpStatusCode.BadRequest, invalidNaSubmit.StatusCode);

        // Validate RequireRemarks when N/A is NOT checked
        var missingRemarksSubmit = await SendPostAsync($"/api/v1/assessments/{inst.Id}/submit", sanaToken, new SubmitAssessmentRequest
        {
            InstanceId = inst.Id,
            Responses = new List<SaveResponseInput>
            {
                new() { CriterionId = tpl.RatingCritId, NumericScore = 4m, StringValue = "4" },
                new() { CriterionId = tpl.NumericCritId, NumericScore = 0m, StringValue = "0" },
                new() { CriterionId = tpl.YesNoCritId, NumericScore = 0m, StringValue = "No" },
                new() { CriterionId = tpl.NaCritId, NumericScore = 5m, StringValue = "5", IsNotApplicable = false, Remarks = "" }
            }
        });
        Assert.Equal(HttpStatusCode.BadRequest, missingRemarksSubmit.StatusCode);

        // 4. Valid submission with N/A reason -> moves to Completed (Submitted, distinct from Approved)
        var validSubmit = await SendPostAsync($"/api/v1/assessments/{inst.Id}/submit", sanaToken, new SubmitAssessmentRequest
        {
            InstanceId = inst.Id,
            EvaluatorRemarks = "Submitted observation",
            Responses = new List<SaveResponseInput>
            {
                new() { CriterionId = tpl.RatingCritId, NumericScore = 4m, StringValue = "4" },
                new() { CriterionId = tpl.NumericCritId, NumericScore = 0m, StringValue = "0" },
                new() { CriterionId = tpl.YesNoCritId, NumericScore = 0m, StringValue = "No" },
                new() { CriterionId = tpl.NaCritId, IsNotApplicable = true, NotApplicableReason = "Theory period without lab work" }
            }
        });
        Assert.Equal(HttpStatusCode.OK, validSubmit.StatusCode);

        var completedSubmitted = await SendGetAsync<List<TaskDto>>("/api/v1/tasks/my?tab=completed", sanaToken);
        var subTask = completedSubmitted.FirstOrDefault(t => t.Id == createdTask.Id);
        Assert.NotNull(subTask);
        Assert.Equal("completed", subTask.TaskBucket);
        Assert.Equal("Submitted", subTask.Status); // Must NOT say Approved!

        // 5. Return for revision (1st return) -> moves to Action Needed with ReturnReason
        var returnResp1 = await SendPostAsync($"/api/v1/assessment-reviews/{inst.Id}/return", principalToken, new ReturnAssessmentRequest
        {
            ReturnReason = "Please verify written practice marks carefully."
        });
        Assert.Equal(HttpStatusCode.OK, returnResp1.StatusCode);

        var actionNeededList = await SendGetAsync<List<TaskDto>>("/api/v1/tasks/my?tab=action-needed", sanaToken);
        var retTask = actionNeededList.FirstOrDefault(t => t.Id == createdTask.Id);
        Assert.NotNull(retTask);
        Assert.Equal("action-needed", retTask.TaskBucket);
        Assert.Equal("Returned", retTask.Status);
        Assert.Equal("Please verify written practice marks carefully.", retTask.ReturnReason);

        var legacyReturned = await SendGetAsync<List<TaskDto>>("/api/v1/tasks/my?tab=returned", sanaToken);
        Assert.Contains(legacyReturned, t => t.Id == createdTask.Id);

        // 6. Resubmit, return a 2nd time, resubmit again, and approve -> Completed (Approved)
        var resubmit1 = await SendPostAsync($"/api/v1/assessments/{inst.Id}/submit", sanaToken, new SubmitAssessmentRequest
        {
            InstanceId = inst.Id,
            EvaluatorRemarks = "Updated marks to 8/10",
            Responses = new List<SaveResponseInput>
            {
                new() { CriterionId = tpl.RatingCritId, NumericScore = 4m, StringValue = "4" },
                new() { CriterionId = tpl.NumericCritId, NumericScore = 8m, StringValue = "8" },
                new() { CriterionId = tpl.YesNoCritId, NumericScore = 1m, StringValue = "Yes" },
                new() { CriterionId = tpl.NaCritId, IsNotApplicable = true, NotApplicableReason = "Theory lesson" }
            }
        });
        Assert.Equal(HttpStatusCode.OK, resubmit1.StatusCode);

        var returnResp2 = await SendPostAsync($"/api/v1/assessment-reviews/{inst.Id}/return", principalToken, new ReturnAssessmentRequest
        {
            ReturnReason = "Second revision check: confirm rating evidence."
        });
        Assert.Equal(HttpStatusCode.OK, returnResp2.StatusCode);

        var resubmit2 = await SendPostAsync($"/api/v1/assessments/{inst.Id}/submit", sanaToken, new SubmitAssessmentRequest
        {
            InstanceId = inst.Id,
            EvaluatorRemarks = "Finalized rating evidence",
            Responses = new List<SaveResponseInput>
            {
                new() { CriterionId = tpl.RatingCritId, NumericScore = 5m, StringValue = "5" },
                new() { CriterionId = tpl.NumericCritId, NumericScore = 8m, StringValue = "8" },
                new() { CriterionId = tpl.YesNoCritId, NumericScore = 1m, StringValue = "Yes" },
                new() { CriterionId = tpl.NaCritId, IsNotApplicable = true, NotApplicableReason = "Theory lesson" }
            }
        });
        Assert.Equal(HttpStatusCode.OK, resubmit2.StatusCode);

        var approveResp = await SendPostAsync($"/api/v1/assessment-reviews/{inst.Id}/approve", principalToken, new ApproveAssessmentRequest
        {
            Remarks = "Approved after repeated revision."
        });
        Assert.Equal(HttpStatusCode.OK, approveResp.StatusCode);

        var completedApproved = await SendGetAsync<List<TaskDto>>("/api/v1/tasks/my?tab=completed", sanaToken);
        var appTask = completedApproved.FirstOrDefault(t => t.Id == createdTask.Id);
        Assert.NotNull(appTask);
        Assert.Equal("completed", appTask.TaskBucket);
        Assert.Equal("Approved", appTask.Status);

        Assert.DoesNotContain(await SendGetAsync<List<TaskDto>>("/api/v1/tasks/my?tab=todo", sanaToken), t => t.Id == createdTask.Id);
        Assert.DoesNotContain(await SendGetAsync<List<TaskDto>>("/api/v1/tasks/my?tab=action-needed", sanaToken), t => t.Id == createdTask.Id);
    }

    [Fact]
    public async Task Scenario02_MixedStatusStudentBatch_GroupCountsAndBuckets_StayAccurateWithoutLeakage()
    {
        var principalToken = await GetPrincipalNadiaTokenAsync();
        var sanaToken = await GetCoordinatorSanaTokenAsync();

        var grades = await SendGetAsync<List<GradeClassDto>>("/api/v1/academic/grades", principalToken);
        var grade8 = grades.First(g => g.Name.Contains("8"));
        var tpl = await CreateRichPublishedTemplateAsync(principalToken, AssessmentTargetType.Student);
        var coordinators = await SendGetAsync<List<StaffDto>>("/api/v1/staff?role=Coordinator", principalToken);
        var sana = coordinators.First(c => c.Email == "sana@greenfield.edu.pk");

        var planResp = await SendPostAsync("/api/v1/assessment-assignments", principalToken, new CreateAssignmentPlanRequest
        {
            Title = $"553 Batch Mixed Status {Guid.NewGuid().ToString("N")[..6]}",
            TemplateId = tpl.TemplateId,
            AssigneeUserId = sana.UserId,
            GradeClassId = grade8.Id,
            ClassSectionId = null,
            TargetType = "Student",
            ExecutionMode = "PerStudent",
            Frequency = "OneTime",
            StartDate = SchoolDateTimeHelper.GetLocalToday("Pakistan Standard Time"),
            DueDaysOffset = 3,
            GenerateImmediateOccurrence = true
        });
        planResp.EnsureSuccessStatusCode();
        var plan = (await planResp.Content.ReadFromJsonAsync<ApiResponse<AssignmentPlanDto>>())!.Data!;

        var myTasks = await SendGetAsync<List<TaskDto>>("/api/v1/tasks/my", sanaToken);
        var batchTask = myTasks.First(t => t.AssignmentPlanId == plan.Id);
        Assert.Equal("todo", batchTask.TaskBucket);

        var details = await SendGetAsync<TaskDetailDto>($"/api/v1/tasks/{batchTask.Id}/details", sanaToken);
        Assert.True(details.AssessmentInstances.Count >= 2);
        var s1 = details.AssessmentInstances[0];
        var s2 = details.AssessmentInstances[1];

        // Save distinct draft for s1 ONLY (Rating=5, Numeric=9); leave s2 untouched
        var s1Draft = await SendPostAsync($"/api/v1/assessments/{s1.Id}/draft", sanaToken, new SaveAssessmentDraftRequest
        {
            InstanceId = s1.Id,
            EvaluatorRemarks = "S1 distinct draft note",
            Responses = new List<SaveResponseInput>
            {
                new() { CriterionId = tpl.RatingCritId, NumericScore = 5m, StringValue = "5", Remarks = "S1 only remark" },
                new() { CriterionId = tpl.NumericCritId, NumericScore = 9m, StringValue = "9" }
            }
        });
        Assert.Equal(HttpStatusCode.OK, s1Draft.StatusCode);

        // Verify s2 has NO leaked responses from s1
        var detailsAfterS1 = await SendGetAsync<TaskDetailDto>($"/api/v1/tasks/{batchTask.Id}/details?instanceId={s2.Id}", sanaToken);
        var s2Reloaded = detailsAfterS1.AssessmentInstances.First(i => i.Id == s2.Id);
        Assert.Empty(s2Reloaded.Responses);
        Assert.True(string.IsNullOrEmpty(s2Reloaded.EvaluatorRemarks));

        // Submit s1 while s2 remains Draft -> Batch belongs in In Progress with 1 submitted / >=1 draft
        var s1Sub = await SendPostAsync($"/api/v1/assessments/{s1.Id}/submit", sanaToken, new SubmitAssessmentRequest
        {
            InstanceId = s1.Id,
            EvaluatorRemarks = "S1 submitted",
            Responses = new List<SaveResponseInput>
            {
                new() { CriterionId = tpl.RatingCritId, NumericScore = 5m, StringValue = "5" },
                new() { CriterionId = tpl.NumericCritId, NumericScore = 9m, StringValue = "9" },
                new() { CriterionId = tpl.YesNoCritId, NumericScore = 1m, StringValue = "Yes" },
                new() { CriterionId = tpl.NaCritId, IsNotApplicable = true, NotApplicableReason = "Not applicable for notebook check" }
            }
        });
        Assert.Equal(HttpStatusCode.OK, s1Sub.StatusCode);

        var midTasks = await SendGetAsync<List<TaskDto>>("/api/v1/tasks/my?tab=in-progress", sanaToken);
        var midBatch = midTasks.Single(t => t.Id == batchTask.Id);
        Assert.True(midBatch.IsBatch);
        Assert.Equal("in-progress", midBatch.TaskBucket);
        Assert.Equal(1, midBatch.SubmittedInstancesCount);
        Assert.True(midBatch.DraftInstancesCount >= 1);

        // Principal returns s1 -> Mixed batch moves to Action Needed & targets s1 as ActiveInstanceId
        var retS1 = await SendPostAsync($"/api/v1/assessment-reviews/{s1.Id}/return", principalToken, new ReturnAssessmentRequest
        {
            ReturnReason = "Fix S1 notebook score"
        });
        Assert.Equal(HttpStatusCode.OK, retS1.StatusCode);

        var actionTasks = await SendGetAsync<List<TaskDto>>("/api/v1/tasks/my?tab=action-needed", sanaToken);
        var actionBatch = actionTasks.Single(t => t.Id == batchTask.Id);
        Assert.Equal("action-needed", actionBatch.TaskBucket);
        Assert.Equal(1, actionBatch.ReturnedInstancesCount);
        Assert.Equal(s1.Id, actionBatch.ActiveInstanceId);
        Assert.Equal("Fix S1 notebook score", actionBatch.ReturnReason);

        // Submit remaining students & approve all -> Batch moves to Completed (Approved), absent from To Do & Action Needed
        var allNow = (await SendGetAsync<TaskDetailDto>($"/api/v1/tasks/{batchTask.Id}/details", sanaToken)).AssessmentInstances;
        foreach (var inst in allNow.Where(i => i.Status != "Submitted" && i.Status != "Approved"))
        {
            var sub = await SendPostAsync($"/api/v1/assessments/{inst.Id}/submit", sanaToken, new SubmitAssessmentRequest
            {
                InstanceId = inst.Id,
                EvaluatorRemarks = $"Completed {inst.TargetDisplayName}",
                Responses = new List<SaveResponseInput>
                {
                    new() { CriterionId = tpl.RatingCritId, NumericScore = 4m, StringValue = "4" },
                    new() { CriterionId = tpl.NumericCritId, NumericScore = 7m, StringValue = "7" },
                    new() { CriterionId = tpl.YesNoCritId, NumericScore = 1m, StringValue = "Yes" },
                    new() { CriterionId = tpl.NaCritId, IsNotApplicable = true, NotApplicableReason = "Not applicable" }
                }
            });
            Assert.Equal(HttpStatusCode.OK, sub.StatusCode);
        }

        foreach (var inst in allNow)
        {
            var app = await SendPostAsync($"/api/v1/assessment-reviews/{inst.Id}/approve", principalToken, new ApproveAssessmentRequest
            {
                Remarks = "Batch item approved"
            });
            Assert.Equal(HttpStatusCode.OK, app.StatusCode);
        }

        var completedTasks = await SendGetAsync<List<TaskDto>>("/api/v1/tasks/my?tab=completed", sanaToken);
        var doneBatch = completedTasks.Single(t => t.Id == batchTask.Id);
        Assert.Equal("completed", doneBatch.TaskBucket);
        Assert.Equal("Approved", doneBatch.Status);
        Assert.Equal(allNow.Count, doneBatch.ApprovedInstancesCount);
        Assert.DoesNotContain(await SendGetAsync<List<TaskDto>>("/api/v1/tasks/my?tab=todo", sanaToken), t => t.Id == batchTask.Id);
        Assert.DoesNotContain(await SendGetAsync<List<TaskDto>>("/api/v1/tasks/my?tab=action-needed", sanaToken), t => t.Id == batchTask.Id);
    }

    [Fact]
    public async Task Scenario03_Authorization_TenantIsolation_And_RecurringGeneration_Preserved()
    {
        var principalToken = await GetPrincipalNadiaTokenAsync();
        var sanaToken = await GetCoordinatorSanaTokenAsync();
        var teacherToken = await GetTeacherAyeshaTokenAsync();
        var beaconToken = await GetBeaconCoordinatorTokenAsync();

        var tpl = await CreateRichPublishedTemplateAsync(principalToken, AssessmentTargetType.Teacher);
        var coordinators = await SendGetAsync<List<StaffDto>>("/api/v1/staff?role=Coordinator", principalToken);
        var sana = coordinators.First(c => c.Email == "sana@greenfield.edu.pk");

        var startDate = SchoolDateTimeHelper.GetLocalToday("Pakistan Standard Time");
        var recPlanResp = await SendPostAsync("/api/v1/assessment-assignments", principalToken, new CreateAssignmentPlanRequest
        {
            Title = $"553 Weekly Guard {Guid.NewGuid().ToString("N")[..6]}",
            TemplateId = tpl.TemplateId,
            AssigneeUserId = sana.UserId,
            TargetType = "Teacher",
            ExecutionMode = "SingleTarget",
            Frequency = "Weekly",
            StartDate = startDate,
            DueDaysOffset = 2,
            GenerateImmediateOccurrence = true
        });
        recPlanResp.EnsureSuccessStatusCode();
        var recPlan = (await recPlanResp.Content.ReadFromJsonAsync<ApiResponse<AssignmentPlanDto>>())!.Data!;

        // Generate 2nd weekly occurrence cleanly
        var genDue = await SendPostAsync("/api/v1/assessment-assignments/generate-due", principalToken, new GenerateDueOccurrencesRequest
        {
            AssignmentPlanId = recPlan.Id,
            UpToDate = startDate.AddDays(7)
        });
        Assert.Equal(HttpStatusCode.OK, genDue.StatusCode);

        var sanaTasks = await SendGetAsync<List<TaskDto>>("/api/v1/tasks/my", sanaToken);
        var recTasks = sanaTasks.Where(t => t.AssignmentPlanId == recPlan.Id).ToList();
        Assert.True(recTasks.Count >= 2);
        Assert.Contains(recTasks, t => t.IsUpcoming && t.TaskBucket == "todo");

        var targetTask = recTasks.First();

        // Principal read-only inspection (CanExecute=false, IsEvaluator=false) and cannot mutate coordinator draft
        var principalView = await SendGetAsync<TaskDetailDto>($"/api/v1/tasks/{targetTask.Id}/details", principalToken);
        Assert.False(principalView.CanExecute);
        Assert.False(principalView.IsEvaluator);
        var instId = principalView.AssessmentInstances.First().Id;

        var principalMutate = await SendPostAsync($"/api/v1/assessments/{instId}/draft", principalToken, new SaveAssessmentDraftRequest
        {
            InstanceId = instId,
            EvaluatorRemarks = "Principal should not overwrite"
        });
        Assert.Equal(HttpStatusCode.Forbidden, principalMutate.StatusCode);

        // Teacher cannot see/access Coordinator's task details
        using var teacherDetReq = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/tasks/{targetTask.Id}/details");
        teacherDetReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", teacherToken);
        var teacherDetResp = await _client.SendAsync(teacherDetReq);
        Assert.Equal(HttpStatusCode.NotFound, teacherDetResp.StatusCode);

        // Beacon cross-tenant isolation
        using var beaconDetReq = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/tasks/{targetTask.Id}/details");
        beaconDetReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", beaconToken);
        var beaconDetResp = await _client.SendAsync(beaconDetReq);
        Assert.Equal(HttpStatusCode.NotFound, beaconDetResp.StatusCode);
    }
}

[Collection(EduScopeTestCollection.Name)]
public class Phase553MvcCoordinatorUxTests : IClassFixture<EduScopeWebTestFactory>
{
    private readonly HttpClient _client;

    public Phase553MvcCoordinatorUxTests(EduScopeWebTestFactory factory)
    {
        _client = factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services =>
            {
                services.AddScoped<IEduScopeApiClient>(_ => Phase553StubApiClientProxy.Create());
                services.AddSingleton<Microsoft.AspNetCore.Antiforgery.IAntiforgery, Phase553TestAntiforgery>();
                services.AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme = "TestScheme";
                    options.DefaultChallengeScheme = "TestScheme";
                })
                .AddScheme<AuthenticationSchemeOptions, Phase553TestAuthHandler>("TestScheme", _ => { });
            });
        }).CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
    }

    [Fact]
    public async Task MvcTasksIndex_RendersFourPrimaryBuckets_MixedBatchProgress_ReturnReason_AndLegacyTabCompatibility()
    {
        var resp = await _client.GetAsync("/tasks");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var html = WebUtility.HtmlDecode(await resp.Content.ReadAsStringAsync());

        // Four clear primary buckets
        Assert.Contains("To Do", html);
        Assert.Contains("In Progress", html);
        Assert.Contains("Action Needed", html);
        Assert.Contains("Completed", html);

        // Distinct Submitted vs Approved messaging & clear primary actions
        Assert.Contains("Submitted — Awaiting Review", html);
        Assert.Contains("Approved", html);
        Assert.Contains("Start Assessment →", html);
        Assert.Contains("Continue Assessment →", html);
        Assert.Contains("Correct Assessment →", html);
        Assert.Contains("View Submission →", html);
        Assert.Contains("View Approved Assessment →", html);

        // Return reason & Batch progress
        Assert.Contains("Please double-check notebook neatness marks.", html);
        Assert.Contains("2 of 5 students completed", html);

        // Verify bucket filter tabs isolate items cleanly
        var actionHtml = WebUtility.HtmlDecode(await (await _client.GetAsync("/tasks?tab=action-needed")).Content.ReadAsStringAsync());
        Assert.Contains("Returned Science Observation", actionHtml);
        Assert.DoesNotContain("Approved Monthly Check", actionHtml);

        var completedHtml = WebUtility.HtmlDecode(await (await _client.GetAsync("/tasks?tab=completed")).Content.ReadAsStringAsync());
        Assert.Contains("Submitted History Check", completedHtml);
        Assert.Contains("Approved Monthly Check", completedHtml);
        Assert.DoesNotContain("Unstarted English Observation", completedHtml);

        // Legacy query-string tab compatibility
        var legacyReturned = await _client.GetAsync("/tasks?tab=returned");
        Assert.Equal(HttpStatusCode.OK, legacyReturned.StatusCode);
        var legacyToday = await _client.GetAsync("/tasks?tab=today");
        Assert.Equal(HttpStatusCode.OK, legacyToday.StatusCode);
    }

    [Fact]
    public async Task MvcTaskDetails_HidesTechnicalMetadata_RendersTouchControls_AndStickySaveSubmitBar()
    {
        var resp = await _client.GetAsync("/tasks/T-1001");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var rawHtml = await resp.Content.ReadAsStringAsync();
        var html = WebUtility.HtmlDecode(rawHtml);

        // Educator-facing titles & guidance visible
        Assert.Contains("Pedagogical Practice", html);
        Assert.Contains("Lesson Clarity & Pacing", html);
        Assert.Contains("Observe pacing and transitions.", html);
        Assert.Contains("Allowed marks: <strong>0 – 10</strong>", html);

        // Technical engine clutter hidden from evaluator view
        Assert.DoesNotContain("Heading / Group", rawHtml);
        Assert.DoesNotContain("Mode: <b>Direct</b>", rawHtml);
        Assert.DoesNotContain("Type: <b>Rating1To5</b>", rawHtml);
        Assert.DoesNotContain("Weight: <b>", rawHtml);

        // Sticky Save Draft & Submit Assessment bar present without duplicate Save buttons
        Assert.Contains("id=\"sticky-assessment-bar\"", rawHtml);
        Assert.Contains("id=\"btn-save-draft\"", rawHtml);
        Assert.Contains("id=\"btn-submit-assessment\"", rawHtml);

        // Touch-friendly controls
        Assert.Contains("rating-pill-group", rawHtml);
        Assert.Contains("yesno-pill-group", rawHtml);
    }

    private sealed class Phase553TestAuthHandler : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        public Phase553TestAuthHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
            : base(options, logger, encoder) { }

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var claims = new[]
            {
                new Claim(ClaimTypes.NameIdentifier, "c15e366f-0e62-44ca-d3e1-08df50f05f2f"),
                new Claim(ClaimTypes.Name, "Sana Fatima"),
                new Claim(ClaimTypes.Email, "sana@greenfield.edu.pk"),
                new Claim(ClaimTypes.Role, "Coordinator"),
                new Claim("tenant_name", "Greenfield Public School"),
                new Claim("branch_name", "Main Campus")
            };
            var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, "TestScheme"));
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, "TestScheme")));
        }
    }

    private sealed class Phase553TestAntiforgery : Microsoft.AspNetCore.Antiforgery.IAntiforgery
    {
        public Microsoft.AspNetCore.Antiforgery.AntiforgeryTokenSet GetAndStoreTokens(Microsoft.AspNetCore.Http.HttpContext httpContext) => new("t", "c", "f", "h");
        public Microsoft.AspNetCore.Antiforgery.AntiforgeryTokenSet GetTokens(Microsoft.AspNetCore.Http.HttpContext httpContext) => new("t", "c", "f", "h");
        public Task<bool> IsRequestValidAsync(Microsoft.AspNetCore.Http.HttpContext httpContext) => Task.FromResult(true);
        public Task ValidateRequestAsync(Microsoft.AspNetCore.Http.HttpContext httpContext) => Task.CompletedTask;
        public void SetCookieTokenAndHeader(Microsoft.AspNetCore.Http.HttpContext httpContext) { }
    }

    public class Phase553StubApiClientProxy : DispatchProxy
    {
        private static readonly Guid CritGroupId = Guid.Parse("55300000-0000-0000-0000-000000000001");
        private static readonly Guid CritRatingId = Guid.Parse("55300000-0000-0000-0000-000000000002");
        private static readonly Guid CritMarksId = Guid.Parse("55300000-0000-0000-0000-000000000003");
        private static readonly Guid CritYesNoId = Guid.Parse("55300000-0000-0000-0000-000000000004");
        private static readonly Guid InstId = Guid.Parse("55300000-0000-0000-0000-000000000099");

        private static readonly List<TaskDto> Tasks = new()
        {
            new TaskDto("11111111-1111-1111-1111-111111111001", "T-1001", "Unstarted English Observation", "TMP-101", "Classroom Observation", 1,
                "Sana Fatima", "Ayesha Malik", "Teacher", "Grade 7-A", "English", DateTime.UtcNow.Date, DateTime.UtcNow.Date.AddDays(1),
                "Scheduled", null, null, "Greenfield Public School", "Main Campus", Array.Empty<TaskCriterionDto>(),
                TaskBucket: "todo", IsUpcoming: false),
            new TaskDto("11111111-1111-1111-1111-111111111002", "T-1002", "Grade 8 Notebook Batch", "TMP-102", "Student Notebook Inspection", 1,
                "Sana Fatima", "Grade 8-B Students", "Student", "Grade 8-B", "Mathematics", DateTime.UtcNow.Date, DateTime.UtcNow.Date.AddDays(2),
                "InProgress", null, null, "Greenfield Public School", "Main Campus", Array.Empty<TaskCriterionDto>(),
                ExecutionMode: "PerStudent", TaskBucket: "in-progress", IsBatch: true, TotalInstancesCount: 5, DraftInstancesCount: 3,
                SubmittedInstancesCount: 1, ApprovedInstancesCount: 1, HasSavedWork: true),
            new TaskDto("11111111-1111-1111-1111-111111111003", "T-1003", "Returned Science Observation", "TMP-101", "Classroom Observation", 1,
                "Sana Fatima", "Hina Tariq", "Teacher", "Grade 6-A", "Science", DateTime.UtcNow.Date.AddDays(-1), DateTime.UtcNow.Date,
                "Returned", 72m, null, "Greenfield Public School", "Main Campus", Array.Empty<TaskCriterionDto>(),
                ReturnReason: "Please double-check notebook neatness marks.", TaskBucket: "action-needed"),
            new TaskDto("11111111-1111-1111-1111-111111111004", "T-1004", "Submitted History Check", "TMP-101", "Classroom Observation", 1,
                "Sana Fatima", "Bilal Ahmed", "Teacher", "Grade 7-B", "History", DateTime.UtcNow.Date.AddDays(-2), DateTime.UtcNow.Date.AddDays(-1),
                "Submitted", 88m, null, "Greenfield Public School", "Main Campus", Array.Empty<TaskCriterionDto>(),
                TaskBucket: "completed"),
            new TaskDto("11111111-1111-1111-1111-111111111005", "T-1005", "Approved Monthly Check", "TMP-101", "Classroom Observation", 1,
                "Sana Fatima", "Ayesha Malik", "Teacher", "Grade 7-A", "English", DateTime.UtcNow.Date.AddDays(-4), DateTime.UtcNow.Date.AddDays(-3),
                "Approved", 94m, null, "Greenfield Public School", "Main Campus", Array.Empty<TaskCriterionDto>(),
                TaskBucket: "completed")
        };

        public static IEduScopeApiClient Create() => Create<IEduScopeApiClient, Phase553StubApiClientProxy>();

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod == null) return null;

            switch (targetMethod.Name)
            {
                case nameof(IEduScopeApiClient.GetTasksAsync):
                case nameof(IEduScopeApiClient.GetTasksFilteredAsync):
                    return Task.FromResult<IReadOnlyList<TaskDto>>(Tasks);
                case nameof(IEduScopeApiClient.GetTaskByIdAsync):
                    return Task.FromResult<TaskDto?>(Tasks.First());
                case nameof(IEduScopeApiClient.GetTaskDetailsAsync):
                {
                    var criteria = new List<TaskCriterionDto>
                    {
                        new("GRP1", "Pedagogical Practice", null, "Informational", "NoneGroup", 0, 0, false, 1, CriterionId: CritGroupId, Description: "Core delivery indicators",
                            Children: new List<TaskCriterionDto>
                            {
                                new("C1", "Lesson Clarity & Pacing", "GRP1", "Rating1To5", "Direct", 5, 50, true, 2, CriterionId: CritRatingId, Level: 1, Description: "Observe pacing and transitions."),
                                new("C2", "Board Work Marks", "GRP1", "NumericMarks", "Direct", 10, 30, true, 3, CriterionId: CritMarksId, Level: 1, MinScore: 0m),
                                new("C3", "Lesson Plan Prepared", "GRP1", "YesNo", "Direct", 1, 20, true, 4, CriterionId: CritYesNoId, Level: 1)
                            })
                    };
                    var inst = new AssessmentInstanceDto
                    {
                        Id = InstId,
                        TaskOccurrenceId = Guid.Parse(Tasks[0].Id),
                        TargetDisplayName = "Ayesha Malik",
                        Status = "Draft",
                        EvaluatorUserId = Guid.Parse("c15e366f-0e62-44ca-d3e1-08df50f05f2f")
                    };
                    return Task.FromResult<TaskDetailDto?>(new TaskDetailDto(Tasks[0], new List<AssessmentInstanceDto> { inst }, criteria, CanExecute: true, IsEvaluator: true));
                }
            }

            var returnType = targetMethod.ReturnType;
            if (returnType == typeof(Task)) return Task.CompletedTask;
            if (returnType.IsGenericType && returnType.GetGenericTypeDefinition() == typeof(Task<>))
            {
                var inner = returnType.GetGenericArguments()[0];
                object? value = null;
                if (inner.IsGenericType && inner.GetGenericTypeDefinition() == typeof(IReadOnlyList<>))
                {
                    value = Array.CreateInstance(inner.GetGenericArguments()[0], 0);
                }
                else if (inner.IsValueType)
                {
                    value = Activator.CreateInstance(inner);
                }
                var fromResult = typeof(Task).GetMethod(nameof(Task.FromResult))!.MakeGenericMethod(inner);
                return fromResult.Invoke(null, new[] { value });
            }

            return null;
        }
    }
}
