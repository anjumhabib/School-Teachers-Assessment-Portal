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
using EduScope.Contracts.Staff;
using EduScope.Contracts.Students;
using EduScope.Contracts.Tasks;
using EduScope.Contracts.Templates;
using EduScope.Domain.Enums;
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
public class Phase554PrincipalReviewIntegrationTests : IClassFixture<EduScopeApiTestFactory>
{
    private readonly HttpClient _client;

    public Phase554PrincipalReviewIntegrationTests(EduScopeApiTestFactory factory)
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
    private Task<string> GetBeaconPrincipalOrCoordTokenAsync() => GetTokenAsync("coordinator@beacon.edu.pk");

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

    private async Task<(Guid TemplateId, Guid GroupId, Guid RatingCritId, Guid NumericCritId, Guid YesNoCritId, Guid NaCritId)>
        CreatePublishedReviewTemplateAsync(string principalToken, AssessmentTargetType targetType)
    {
        var tplCode = $"TPL554-{Guid.NewGuid().ToString("N")[..5].ToUpper()}";
        var createTpl = await SendPostAsync("/api/v1/assessment-templates", principalToken, new CreateTemplateRequest
        {
            Code = tplCode,
            Name = $"Phase 5.5.4 Rubric {tplCode}",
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
            Title = "Classroom Quality Domain",
            Description = "Observe teaching methodology & clarity",
            ScoringMode = CriterionScoringMode.NoneGroup,
            ResponseType = CriterionResponseType.Informational,
            MaxScore = 0m,
            Weight = 0m,
            DisplayOrder = 1
        });
        grpResp.EnsureSuccessStatusCode();
        var grp = (await grpResp.Content.ReadFromJsonAsync<ApiResponse<TemplateCriterionDto>>())!.Data!;

        var ratingResp = await SendPostAsync($"/api/v1/assessment-templates/{tpl.Id}/versions/{verId}/criteria", principalToken, new CreateCriterionRequest
        {
            Code = "CR-RAT",
            Title = "Student Engagement Rating",
            Description = "Rate engagement 1 to 5",
            ParentId = grp.Id,
            ScoringMode = CriterionScoringMode.Direct,
            ResponseType = CriterionResponseType.Rating1To5,
            MinScore = 1m,
            MaxScore = 5m,
            Weight = 1m,
            IsRequired = true,
            AllowRemarks = true,
            DisplayOrder = 2
        });
        ratingResp.EnsureSuccessStatusCode();
        var rating = (await ratingResp.Content.ReadFromJsonAsync<ApiResponse<TemplateCriterionDto>>())!.Data!;

        var numResp = await SendPostAsync($"/api/v1/assessment-templates/{tpl.Id}/versions/{verId}/criteria", principalToken, new CreateCriterionRequest
        {
            Code = "CR-NUM",
            Title = "Written Practice Score",
            Description = "Score between 0 and 10",
            ParentId = grp.Id,
            ScoringMode = CriterionScoringMode.Direct,
            ResponseType = CriterionResponseType.NumericMarks,
            MinScore = 0m,
            MaxScore = 10m,
            Weight = 1m,
            IsRequired = true,
            AllowRemarks = true,
            DisplayOrder = 3
        });
        numResp.EnsureSuccessStatusCode();
        var num = (await numResp.Content.ReadFromJsonAsync<ApiResponse<TemplateCriterionDto>>())!.Data!;

        var ynResp = await SendPostAsync($"/api/v1/assessment-templates/{tpl.Id}/versions/{verId}/criteria", principalToken, new CreateCriterionRequest
        {
            Code = "CR-YN",
            Title = "Board Work Organized",
            ParentId = grp.Id,
            ScoringMode = CriterionScoringMode.Direct,
            ResponseType = CriterionResponseType.YesNo,
            MinScore = 0m,
            MaxScore = 1m,
            Weight = 1m,
            IsRequired = true,
            AllowRemarks = true,
            DisplayOrder = 4
        });
        ynResp.EnsureSuccessStatusCode();
        var yn = (await ynResp.Content.ReadFromJsonAsync<ApiResponse<TemplateCriterionDto>>())!.Data!;

        var naResp = await SendPostAsync($"/api/v1/assessment-templates/{tpl.Id}/versions/{verId}/criteria", principalToken, new CreateCriterionRequest
        {
            Code = "CR-NA",
            Title = "Laboratory Safety Alignment",
            ParentId = grp.Id,
            ScoringMode = CriterionScoringMode.Direct,
            ResponseType = CriterionResponseType.Rating1To5,
            MinScore = 1m,
            MaxScore = 5m,
            Weight = 1m,
            IsRequired = true,
            AllowNotApplicable = true,
            AllowRemarks = true,
            AllowEvidence = true,
            DisplayOrder = 5
        });
        naResp.EnsureSuccessStatusCode();
        var na = (await naResp.Content.ReadFromJsonAsync<ApiResponse<TemplateCriterionDto>>())!.Data!;

        var pubResp = await SendPostAsync($"/api/v1/assessment-templates/{tpl.Id}/versions/{verId}/publish", principalToken, new { });
        pubResp.EnsureSuccessStatusCode();

        return (tpl.Id, grp.Id, rating.Id, num.Id, yn.Id, na.Id);
    }

    [Fact]
    public async Task Scenario01_SingleAssessmentLifecycle_Eligibility_DrawerDetails_ZeroYesNo_ReturnResubmit_AndNoDoubleApprove()
    {
        var principalToken = await GetPrincipalNadiaTokenAsync();
        var sanaToken = await GetCoordinatorSanaTokenAsync();

        var tpl = await CreatePublishedReviewTemplateAsync(principalToken, AssessmentTargetType.Teacher);
        var coordinators = await SendGetAsync<List<StaffDto>>("/api/v1/staff?role=Coordinator", principalToken);
        var sana = coordinators.First(c => c.Email == "sana@greenfield.edu.pk");
        var teachers = await SendGetAsync<List<StaffDto>>("/api/v1/staff?role=Teacher", principalToken);
        var ayesha = teachers.First(t => t.Email == "ayesha@greenfield.edu.pk");

        var planResp = await SendPostAsync("/api/v1/assessment-assignments", principalToken, new CreateAssignmentPlanRequest
        {
            Title = $"554 Single Review {Guid.NewGuid().ToString("N")[..6]}",
            TemplateId = tpl.TemplateId,
            AssigneeUserId = sana.UserId,
            TargetType = "Teacher",
            TargetTeacherUserId = ayesha.UserId,
            ExecutionMode = "SingleTarget",
            Frequency = "OneTime",
            StartDate = SchoolDateTimeHelper.GetLocalToday("Pakistan Standard Time"),
            DueDaysOffset = 2,
            GenerateImmediateOccurrence = true
        });
        planResp.EnsureSuccessStatusCode();
        var plan = (await planResp.Content.ReadFromJsonAsync<ApiResponse<AssignmentPlanDto>>())!.Data!;

        var task = (await SendGetAsync<List<TaskDto>>("/api/v1/tasks/my", sanaToken)).First(t => t.AssignmentPlanId == plan.Id);
        var taskDet = await SendGetAsync<TaskDetailDto>($"/api/v1/tasks/{task.Id}/details", sanaToken);
        var inst = taskDet.AssessmentInstances.Single();

        // 1. Draft instance MUST NOT appear in Pending Reviews queue
        var pendingBefore = await SendGetAsync<List<PendingReviewDto>>("/api/v1/assessment-reviews/pending", principalToken);
        Assert.DoesNotContain(pendingBefore, p => p.AssessmentInstanceId == inst.Id);

        // Save Draft with numeric 0 and Yes/No = No -> still NOT in pending reviews
        var draftResp = await SendPostAsync($"/api/v1/assessments/{inst.Id}/draft", sanaToken, new SaveAssessmentDraftRequest
        {
            InstanceId = inst.Id,
            EvaluatorRemarks = "Draft only note",
            Responses = new List<SaveResponseInput>
            {
                new() { CriterionId = tpl.NumericCritId, NumericScore = 0m, StringValue = "0" },
                new() { CriterionId = tpl.YesNoCritId, NumericScore = 0m, StringValue = "No" }
            }
        });
        draftResp.EnsureSuccessStatusCode();
        Assert.DoesNotContain(await SendGetAsync<List<PendingReviewDto>>("/api/v1/assessment-reviews/pending", principalToken),
            p => p.AssessmentInstanceId == inst.Id);

        // 2. Submit assessment with Rating=4, Numeric=0, YesNo=No, N/A+Reason, Evidence attachment
        using var uploadReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/attachments/upload");
        uploadReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sanaToken);
        var uploadForm = new MultipartFormDataContent();
        var jpgBytes = new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10 };
        var jpgContent = new ByteArrayContent(jpgBytes);
        jpgContent.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        uploadForm.Add(jpgContent, "file", "board-photo.jpg");
        uploadReq.Content = uploadForm;
        var uploadResp = await _client.SendAsync(uploadReq);
        uploadResp.EnsureSuccessStatusCode();
        var uploadDto = await uploadResp.Content.ReadFromJsonAsync<ApiResponse<EduScope.Contracts.Storage.FileUploadResponseDto>>();
        var attachmentId = uploadDto!.Data!.FileId;
        var submitResp = await SendPostAsync($"/api/v1/assessments/{inst.Id}/submit", sanaToken, new SubmitAssessmentRequest
        {
            InstanceId = inst.Id,
            EvaluatorRemarks = "Strong pacing but board structure missing",
            Responses = new List<SaveResponseInput>
            {
                new() { CriterionId = tpl.RatingCritId, NumericScore = 4m, StringValue = "4", Remarks = "Active pair discussion observed" },
                new() { CriterionId = tpl.NumericCritId, NumericScore = 0m, StringValue = "0", Remarks = "Zero written exercises assigned" },
                new() { CriterionId = tpl.YesNoCritId, NumericScore = 0m, StringValue = "No", Remarks = "Learning objectives not on board" },
                new() { CriterionId = tpl.NaCritId, IsNotApplicable = true, NotApplicableReason = "Non-lab lesson", AttachmentFileId = attachmentId, AttachmentFileName = "board-photo.jpg" }
            }
        });
        submitResp.EnsureSuccessStatusCode();

        // Eligible in Pending Reviews now
        var pendingAfterSubmit = await SendGetAsync<List<PendingReviewDto>>("/api/v1/assessment-reviews/pending", principalToken);
        var pendingItem = Assert.Single(pendingAfterSubmit, p => p.AssessmentInstanceId == inst.Id);
        Assert.Equal("Submitted", pendingItem.Status);

        // 3. Coordinator CANNOT edit already submitted record
        var editWhileSubmitted = await SendPostAsync($"/api/v1/assessments/{inst.Id}/draft", sanaToken, new SaveAssessmentDraftRequest
        {
            InstanceId = inst.Id,
            EvaluatorRemarks = "Attempt overwrite after submit"
        });
        Assert.Equal(HttpStatusCode.BadRequest, editWhileSubmitted.StatusCode);

        // 4. Inspect Review Detail Drawer endpoint
        var detail = await SendGetAsync<ReviewDetailDto>($"/api/v1/assessment-reviews/{inst.Id}", principalToken);
        Assert.Equal(inst.Id, detail.AssessmentInstanceId);
        Assert.Equal(task.Title, detail.TaskTitle);
        Assert.Equal("Sana Fatima", detail.EvaluatorName);
        Assert.True(detail.CanApproveOrReturn);
        Assert.False(detail.IsSelfEvaluation);
        Assert.Equal("Strong pacing but board structure missing", detail.EvaluatorRemarks);
        Assert.NotNull(detail.SubmittedAtUtc);
        Assert.NotNull(detail.ScheduledDate);
        Assert.Single(detail.CriteriaTree); // Hierarchical group node
        var groupNode = detail.CriteriaTree[0];
        Assert.Equal("Classroom Quality Domain", groupNode.Title);
        Assert.Equal(4, groupNode.Children.Count);

        var ratingNode = groupNode.Children.First(c => c.CriterionId == tpl.RatingCritId);
        Assert.Equal(4m, ratingNode.ExistingNumericScore);
        Assert.Equal("Active pair discussion observed", ratingNode.Remarks);

        var numNode = groupNode.Children.First(c => c.CriterionId == tpl.NumericCritId);
        Assert.Equal(0m, numNode.ExistingNumericScore);
        Assert.Equal("0", numNode.ExistingResponse);

        var ynNode = groupNode.Children.First(c => c.CriterionId == tpl.YesNoCritId);
        Assert.Equal(0m, ynNode.ExistingNumericScore);
        Assert.Equal("No", ynNode.ExistingResponse);

        var naNode = groupNode.Children.First(c => c.CriterionId == tpl.NaCritId);
        Assert.True(naNode.IsNotApplicable);
        Assert.Equal("Non-lab lesson", naNode.NotApplicableReason);
        Assert.Equal("board-photo.jpg", naNode.AttachmentFileName);

        // 5. Mandatory return reason rejected if blank
        var blankReturn = await SendPostAsync($"/api/v1/assessment-reviews/{inst.Id}/return", principalToken, new ReturnAssessmentRequest
        {
            ReturnReason = "   "
        });
        Assert.Equal(HttpStatusCode.BadRequest, blankReturn.StatusCode);

        // 6. Valid Return excludes from pending queue, preserves answers, lets Coordinator edit & resubmit
        var validReturn = await SendPostAsync($"/api/v1/assessment-reviews/{inst.Id}/return", principalToken, new ReturnAssessmentRequest
        {
            ReturnReason = "Clarify why zero marks were given on written practice."
        });
        validReturn.EnsureSuccessStatusCode();

        Assert.DoesNotContain(await SendGetAsync<List<PendingReviewDto>>("/api/v1/assessment-reviews/pending", principalToken),
            p => p.AssessmentInstanceId == inst.Id);

        // Detail for Returned shows prior return reason and CanApproveOrReturn == false until resubmitted
        var returnedDetail = await SendGetAsync<ReviewDetailDto>($"/api/v1/assessment-reviews/{inst.Id}", principalToken);
        Assert.Equal("Returned", returnedDetail.Status);
        Assert.False(returnedDetail.CanApproveOrReturn);
        Assert.Equal("Clarify why zero marks were given on written practice.", returnedDetail.ReturnReason);

        // Coordinator updates written score to 6 and resubmits
        var resubmitResp = await SendPostAsync($"/api/v1/assessments/{inst.Id}/submit", sanaToken, new SubmitAssessmentRequest
        {
            InstanceId = inst.Id,
            EvaluatorRemarks = "Verified workbook sample; updated marks to 6",
            Responses = new List<SaveResponseInput>
            {
                new() { CriterionId = tpl.RatingCritId, NumericScore = 4m, StringValue = "4" },
                new() { CriterionId = tpl.NumericCritId, NumericScore = 6m, StringValue = "6", Remarks = "Sampled 5 notebooks" },
                new() { CriterionId = tpl.YesNoCritId, NumericScore = 0m, StringValue = "No" },
                new() { CriterionId = tpl.NaCritId, IsNotApplicable = true, NotApplicableReason = "Non-lab lesson" }
            }
        });
        resubmitResp.EnsureSuccessStatusCode();

        // Resubmitted detail returns to pending queue AND preserves historical ReturnReason in drawer
        var resubDetail = await SendGetAsync<ReviewDetailDto>($"/api/v1/assessment-reviews/{inst.Id}", principalToken);
        Assert.Equal("Submitted", resubDetail.Status);
        Assert.True(resubDetail.CanApproveOrReturn);
        Assert.Equal("Clarify why zero marks were given on written practice.", resubDetail.ReturnReason);

        // 7. Approve once -> Approved, removed from pending queue, full-page /tasks/{id}/details reflects Approved
        var approve1 = await SendPostAsync($"/api/v1/assessment-reviews/{inst.Id}/approve", principalToken, new ApproveAssessmentRequest
        {
            Remarks = "Well documented revision."
        });
        approve1.EnsureSuccessStatusCode();

        Assert.DoesNotContain(await SendGetAsync<List<PendingReviewDto>>("/api/v1/assessment-reviews/pending", principalToken),
            p => p.AssessmentInstanceId == inst.Id);

        // 8. Cannot approve already Approved record twice
        var approve2 = await SendPostAsync($"/api/v1/assessment-reviews/{inst.Id}/approve", principalToken, new ApproveAssessmentRequest
        {
            Remarks = "Duplicate approve"
        });
        Assert.Equal(HttpStatusCode.BadRequest, approve2.StatusCode);

        // Verify existing full assessment view compatibility
        var fullPageAfterApprove = await SendGetAsync<TaskDetailDto>($"/api/v1/tasks/{task.Id}/details?instanceId={inst.Id}", principalToken);
        Assert.Equal("Approved", fullPageAfterApprove.AssessmentInstances.Single().Status);
        Assert.Equal("Well documented revision.", fullPageAfterApprove.AssessmentInstances.Single().ReviewRemarks);
    }

    [Fact]
    public async Task Scenario02_ThreeStudentBatch_IndependentApprovalReturnAndResubmit_PreservesSiblingStatusesAndParentAggregation()
    {
        var principalToken = await GetPrincipalNadiaTokenAsync();
        var sanaToken = await GetCoordinatorSanaTokenAsync();

        var grades = await SendGetAsync<List<GradeClassDto>>("/api/v1/academic/grades", principalToken);
        var grade8 = grades.First(g => g.Name.Contains("8"));
        var sessions = await SendGetAsync<List<AcademicSessionDto>>("/api/v1/academic/sessions", principalToken);
        var currentSession = sessions.First(s => s.IsCurrent);

        // Create a dedicated section with 3 students (Student A, Student B, Student C)
        var secCode = $"R{Guid.NewGuid().ToString("N")[..4].ToUpper()}";
        var createSecResp = await SendPostAsync("/api/v1/academic/sections", principalToken, new CreateSectionRequest
        {
            GradeClassId = grade8.Id,
            SectionName = secCode,
            Capacity = 30
        });
        createSecResp.EnsureSuccessStatusCode();
        var section = (await createSecResp.Content.ReadFromJsonAsync<ApiResponse<ClassSectionDto>>())!.Data!;

        foreach (var (roll, name) in new[] { ("08-A1", "Student Alpha"), ("08-B2", "Student Beta"), ("08-C3", "Student Gamma") })
        {
            var stuResp = await SendPostAsync("/api/v1/students", principalToken, new CreateStudentRequest
            {
                RollNumber = $"{roll}-{secCode}",
                FullName = name,
                AcademicSessionId = currentSession.Id,
                ClassSectionId = section.Id
            });
            stuResp.EnsureSuccessStatusCode();
        }

        var tpl = await CreatePublishedReviewTemplateAsync(principalToken, AssessmentTargetType.Student);
        var coordinators = await SendGetAsync<List<StaffDto>>("/api/v1/staff?role=Coordinator", principalToken);
        var sana = coordinators.First(c => c.Email == "sana@greenfield.edu.pk");

        var planResp = await SendPostAsync("/api/v1/assessment-assignments", principalToken, new CreateAssignmentPlanRequest
        {
            Title = $"554 Batch 3-Student {secCode}",
            TemplateId = tpl.TemplateId,
            AssigneeUserId = sana.UserId,
            GradeClassId = grade8.Id,
            ClassSectionId = section.Id,
            TargetType = "Student",
            ExecutionMode = "PerStudent",
            Frequency = "OneTime",
            StartDate = SchoolDateTimeHelper.GetLocalToday("Pakistan Standard Time"),
            DueDaysOffset = 2,
            GenerateImmediateOccurrence = true
        });
        planResp.EnsureSuccessStatusCode();
        var plan = (await planResp.Content.ReadFromJsonAsync<ApiResponse<AssignmentPlanDto>>())!.Data!;

        var task = (await SendGetAsync<List<TaskDto>>("/api/v1/tasks/my", sanaToken)).First(t => t.AssignmentPlanId == plan.Id);
        var det = await SendGetAsync<TaskDetailDto>($"/api/v1/tasks/{task.Id}/details", sanaToken);
        Assert.Equal(3, det.AssessmentInstances.Count);

        var studentA = det.AssessmentInstances.First(i => i.TargetDisplayName.Contains("Student Alpha"));
        var studentB = det.AssessmentInstances.First(i => i.TargetDisplayName.Contains("Student Beta"));
        var studentC = det.AssessmentInstances.First(i => i.TargetDisplayName.Contains("Student Gamma"));

        // Submit Student A and Student B; keep Student C Draft
        await SubmitStudentSampleAsync(sanaToken, studentA.Id, tpl, rating: 5m, numeric: 10m, yesNo: "Yes", yesNoNum: 1m, remarks: "Alpha work");
        await SubmitStudentSampleAsync(sanaToken, studentB.Id, tpl, rating: 3m, numeric: 4m, yesNo: "No", yesNoNum: 0m, remarks: "Beta work");

        // Verify A & B in pending queue, C absent
        var pending = await SendGetAsync<List<PendingReviewDto>>("/api/v1/assessment-reviews/pending", principalToken);
        Assert.Contains(pending, p => p.AssessmentInstanceId == studentA.Id);
        Assert.Contains(pending, p => p.AssessmentInstanceId == studentB.Id);
        Assert.DoesNotContain(pending, p => p.AssessmentInstanceId == studentC.Id);

        // Verify Student A & B detail isolation
        var detA = await SendGetAsync<ReviewDetailDto>($"/api/v1/assessment-reviews/{studentA.Id}", principalToken);
        var detB = await SendGetAsync<ReviewDetailDto>($"/api/v1/assessment-reviews/{studentB.Id}", principalToken);
        Assert.NotEqual(detA.AssessmentInstanceId, detB.AssessmentInstanceId);
        Assert.Contains("Student Alpha", detA.TargetDisplayName);
        Assert.Contains("Student Beta", detB.TargetDisplayName);
        Assert.Equal("Alpha work", detA.EvaluatorRemarks);
        Assert.Equal("Beta work", detB.EvaluatorRemarks);

        // 1. Approve Student A ONLY -> A Approved, B still pending, C Draft, parent NOT Approved
        var approveA = await SendPostAsync($"/api/v1/assessment-reviews/{studentA.Id}/approve", principalToken, new ApproveAssessmentRequest { Remarks = "Great Alpha" });
        approveA.EnsureSuccessStatusCode();

        var pendingAfterA = await SendGetAsync<List<PendingReviewDto>>("/api/v1/assessment-reviews/pending", principalToken);
        Assert.DoesNotContain(pendingAfterA, p => p.AssessmentInstanceId == studentA.Id);
        Assert.Contains(pendingAfterA, p => p.AssessmentInstanceId == studentB.Id);
        Assert.DoesNotContain(pendingAfterA, p => p.AssessmentInstanceId == studentC.Id);

        var parentAfterA = await SendGetAsync<TaskDetailDto>($"/api/v1/tasks/{task.Id}/details", principalToken);
        Assert.Equal("InProgress", parentAfterA.Task.Status);

        // 2. Return Student B ONLY -> A remains Approved, B is Returned, C remains Draft, parent shows Returned
        var returnB = await SendPostAsync($"/api/v1/assessment-reviews/{studentB.Id}/return", principalToken, new ReturnAssessmentRequest { ReturnReason = "Re-check Beta handwriting score" });
        returnB.EnsureSuccessStatusCode();

        var pendingAfterB = await SendGetAsync<List<PendingReviewDto>>("/api/v1/assessment-reviews/pending", principalToken);
        Assert.DoesNotContain(pendingAfterB, p => p.AssessmentInstanceId == studentB.Id);

        var detAfterReturnB = await SendGetAsync<TaskDetailDto>($"/api/v1/tasks/{task.Id}/details", principalToken);
        Assert.Equal("Returned", detAfterReturnB.Task.Status);
        Assert.Equal("Approved", detAfterReturnB.AssessmentInstances.First(i => i.Id == studentA.Id).Status);
        Assert.Equal("Returned", detAfterReturnB.AssessmentInstances.First(i => i.Id == studentB.Id).Status);
        Assert.Equal("Draft", detAfterReturnB.AssessmentInstances.First(i => i.Id == studentC.Id).Status);

        // 3. Coordinator updates and resubmits Student B -> B returns to pending queue, A stays Approved, C stays Draft
        await SubmitStudentSampleAsync(sanaToken, studentB.Id, tpl, rating: 4m, numeric: 8m, yesNo: "Yes", yesNoNum: 1m, remarks: "Beta updated work");

        var pendingAfterResubmitB = await SendGetAsync<List<PendingReviewDto>>("/api/v1/assessment-reviews/pending", principalToken);
        Assert.Contains(pendingAfterResubmitB, p => p.AssessmentInstanceId == studentB.Id);
        var detBResub = await SendGetAsync<ReviewDetailDto>($"/api/v1/assessment-reviews/{studentB.Id}", principalToken);
        Assert.Equal("Re-check Beta handwriting score", detBResub.ReturnReason);

        var taskAfterResubmitB = await SendGetAsync<TaskDetailDto>($"/api/v1/tasks/{task.Id}/details", principalToken);
        Assert.Equal("InProgress", taskAfterResubmitB.Task.Status);
        Assert.Null(taskAfterResubmitB.Task.ReturnReason);

        // 4. Approve Student B -> A & B Approved, C still Draft -> parent STILL InProgress (not Approved!)
        var approveB = await SendPostAsync($"/api/v1/assessment-reviews/{studentB.Id}/approve", principalToken, new ApproveAssessmentRequest());
        approveB.EnsureSuccessStatusCode();

        var taskAfterApproveB = await SendGetAsync<TaskDetailDto>($"/api/v1/tasks/{task.Id}/details", principalToken);
        Assert.Equal("InProgress", taskAfterApproveB.Task.Status);
        Assert.Equal("Approved", taskAfterApproveB.AssessmentInstances.First(i => i.Id == studentA.Id).Status);
        Assert.Equal("Approved", taskAfterApproveB.AssessmentInstances.First(i => i.Id == studentB.Id).Status);
        Assert.Equal("Draft", taskAfterApproveB.AssessmentInstances.First(i => i.Id == studentC.Id).Status);

        // 5. Submit and Approve final student C -> Parent becomes Approved
        await SubmitStudentSampleAsync(sanaToken, studentC.Id, tpl, rating: 5m, numeric: 9m, yesNo: "Yes", yesNoNum: 1m, remarks: "Gamma done");
        var approveC = await SendPostAsync($"/api/v1/assessment-reviews/{studentC.Id}/approve", principalToken, new ApproveAssessmentRequest());
        approveC.EnsureSuccessStatusCode();

        var finalTask = await SendGetAsync<TaskDetailDto>($"/api/v1/tasks/{task.Id}/details", principalToken);
        Assert.Equal("Approved", finalTask.Task.Status);
    }

    [Fact]
    public async Task Scenario03_Security_Authorization_NoSelfApproval_AndCrossTenantIsolation()
    {
        var principalToken = await GetPrincipalNadiaTokenAsync();
        var sanaToken = await GetCoordinatorSanaTokenAsync();
        var teacherToken = await GetTeacherAyeshaTokenAsync();
        var beaconToken = await GetBeaconPrincipalOrCoordTokenAsync();

        var tpl = await CreatePublishedReviewTemplateAsync(principalToken, AssessmentTargetType.Teacher);
        var principals = await SendGetAsync<List<StaffDto>>("/api/v1/staff?role=Principal", principalToken);
        var nadia = principals.First(p => p.Email == "nadia@greenfield.edu.pk");
        var teachers = await SendGetAsync<List<StaffDto>>("/api/v1/staff?role=Teacher", principalToken);
        var ayesha = teachers.First(t => t.Email == "ayesha@greenfield.edu.pk");

        // Assign task directly to Principal Nadia so she is the evaluator -> tests No Self-Approval & No Self-Return
        var selfPlanResp = await SendPostAsync("/api/v1/assessment-assignments", principalToken, new CreateAssignmentPlanRequest
        {
            Title = $"554 Self-Approval Test {Guid.NewGuid().ToString("N")[..6]}",
            TemplateId = tpl.TemplateId,
            AssigneeUserId = nadia.UserId,
            TargetType = "Teacher",
            TargetTeacherUserId = ayesha.UserId,
            ExecutionMode = "SingleTarget",
            Frequency = "OneTime",
            StartDate = SchoolDateTimeHelper.GetLocalToday("Pakistan Standard Time"),
            DueDaysOffset = 2,
            GenerateImmediateOccurrence = true
        });
        selfPlanResp.EnsureSuccessStatusCode();
        var plan = (await selfPlanResp.Content.ReadFromJsonAsync<ApiResponse<AssignmentPlanDto>>())!.Data!;
        var selfTask = (await SendGetAsync<List<TaskDto>>("/api/v1/tasks/my", principalToken)).First(t => t.AssignmentPlanId == plan.Id);
        var selfInst = (await SendGetAsync<TaskDetailDto>($"/api/v1/tasks/{selfTask.Id}/details", principalToken)).AssessmentInstances.Single();

        // Nadia submits her own assessment
        var submitSelf = await SendPostAsync($"/api/v1/assessments/{selfInst.Id}/submit", principalToken, new SubmitAssessmentRequest
        {
            InstanceId = selfInst.Id,
            EvaluatorRemarks = "Self evaluated",
            Responses = new List<SaveResponseInput>
            {
                new() { CriterionId = tpl.RatingCritId, NumericScore = 5m, StringValue = "5" },
                new() { CriterionId = tpl.NumericCritId, NumericScore = 8m, StringValue = "8" },
                new() { CriterionId = tpl.YesNoCritId, NumericScore = 1m, StringValue = "Yes" },
                new() { CriterionId = tpl.NaCritId, NumericScore = 4m, StringValue = "4" }
            }
        });
        submitSelf.EnsureSuccessStatusCode();

        // Review drawer detail warns IsSelfEvaluation=true and disables CanApproveOrReturn
        var selfDetail = await SendGetAsync<ReviewDetailDto>($"/api/v1/assessment-reviews/{selfInst.Id}", principalToken);
        Assert.True(selfDetail.IsSelfEvaluation);
        Assert.False(selfDetail.CanApproveOrReturn);
        Assert.False(string.IsNullOrWhiteSpace(selfDetail.CannotReviewReason));

        // API enforces No Self-Approval and No Self-Return
        var selfApprove = await SendPostAsync($"/api/v1/assessment-reviews/{selfInst.Id}/approve", principalToken, new ApproveAssessmentRequest());
        Assert.Equal(HttpStatusCode.BadRequest, selfApprove.StatusCode);

        var selfReturn = await SendPostAsync($"/api/v1/assessment-reviews/{selfInst.Id}/return", principalToken, new ReturnAssessmentRequest { ReturnReason = "Self return blocked" });
        Assert.Equal(HttpStatusCode.BadRequest, selfReturn.StatusCode);

        // Non-supervisory roles (Coordinator & Teacher) receive 403 on review endpoints
        Assert.Equal(HttpStatusCode.Forbidden, (await SendGetRawAsync("/api/v1/assessment-reviews/pending", sanaToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendGetRawAsync($"/api/v1/assessment-reviews/{selfInst.Id}", sanaToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendGetRawAsync("/api/v1/assessment-reviews/pending", teacherToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendGetRawAsync($"/api/v1/assessment-reviews/{selfInst.Id}", teacherToken)).StatusCode);

        var sanaTryApprove = await SendPostAsync($"/api/v1/assessment-reviews/{selfInst.Id}/approve", sanaToken, new ApproveAssessmentRequest());
        Assert.Equal(HttpStatusCode.Forbidden, sanaTryApprove.StatusCode);

        // Cross-tenant isolation: Beacon user cannot access Greenfield review detail or approve/return
        var beaconPending = await SendGetRawAsync("/api/v1/assessment-reviews/pending", beaconToken);
        if (beaconPending.StatusCode == HttpStatusCode.OK)
        {
            var beaconList = (await beaconPending.Content.ReadFromJsonAsync<ApiResponse<List<PendingReviewDto>>>())!.Data!;
            Assert.DoesNotContain(beaconList, b => b.AssessmentInstanceId == selfInst.Id);
        }
        else
        {
            Assert.Equal(HttpStatusCode.Forbidden, beaconPending.StatusCode);
        }

        var beaconGetDetail = await SendGetRawAsync($"/api/v1/assessment-reviews/{selfInst.Id}", beaconToken);
        Assert.True(beaconGetDetail.StatusCode == HttpStatusCode.NotFound || beaconGetDetail.StatusCode == HttpStatusCode.Forbidden);
    }

    private async Task SubmitStudentSampleAsync(
        string sanaToken,
        Guid instanceId,
        (Guid TemplateId, Guid GroupId, Guid RatingCritId, Guid NumericCritId, Guid YesNoCritId, Guid NaCritId) tpl,
        decimal rating,
        decimal numeric,
        string yesNo,
        decimal yesNoNum,
        string remarks)
    {
        var resp = await SendPostAsync($"/api/v1/assessments/{instanceId}/submit", sanaToken, new SubmitAssessmentRequest
        {
            InstanceId = instanceId,
            EvaluatorRemarks = remarks,
            Responses = new List<SaveResponseInput>
            {
                new() { CriterionId = tpl.RatingCritId, NumericScore = rating, StringValue = rating.ToString("G29") },
                new() { CriterionId = tpl.NumericCritId, NumericScore = numeric, StringValue = numeric.ToString("G29") },
                new() { CriterionId = tpl.YesNoCritId, NumericScore = yesNoNum, StringValue = yesNo },
                new() { CriterionId = tpl.NaCritId, NumericScore = rating, StringValue = rating.ToString("G29") }
            }
        });
        resp.EnsureSuccessStatusCode();
    }
}

[Collection(EduScopeTestCollection.Name)]
public class Phase554MvcReviewDrawerTests : IClassFixture<EduScopeWebTestFactory>
{
    private readonly EduScopeWebTestFactory _factory;

    public Phase554MvcReviewDrawerTests(EduScopeWebTestFactory factory)
    {
        _factory = factory;
    }

    private HttpClient CreateAuthenticatedClient(string role = "Principal")
    {
        return _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services =>
            {
                services.AddScoped<IEduScopeApiClient>(_ => Phase554StubApiClientProxy.Create());
                services.AddSingleton<Microsoft.AspNetCore.Antiforgery.IAntiforgery, Phase554TestAntiforgery>();
                services.AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme = "Phase554Scheme";
                    options.DefaultChallengeScheme = "Phase554Scheme";
                })
                .AddScheme<Phase554AuthOptions, Phase554TestAuthHandler>("Phase554Scheme", opts => opts.RoleName = role);
            });
        }).CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
    }

    [Fact]
    public async Task MvcReviewsIndex_RendersSummaryOnlyAndAccessibleSlideOverDrawer_WithAjaxAndFormFlows()
    {
        using var client = CreateAuthenticatedClient("Principal");

        var indexResp = await client.GetAsync("/reviews");
        Assert.Equal(HttpStatusCode.OK, indexResp.StatusCode);
        var html = WebUtility.HtmlDecode(await indexResp.Content.ReadAsStringAsync());

        // Queue displays summary rows & prominent Review Assessment button
        Assert.Contains("Ayesha Malik", html);
        Assert.Contains("Student Beta", html);
        Assert.Contains("Review Assessment →", html);

        // Accessible drawer + stale response guards + read-only requirement (no Save Draft inside drawer)
        Assert.Contains("id=\"review-drawer\"", html);
        Assert.Contains("role=\"dialog\"", html);
        Assert.Contains("aria-modal=\"true\"", html);
        Assert.Contains("currentDrawerRequestId", html);
        Assert.Contains("activeDrawerAbort", html);
        Assert.Contains("Approve Assessment", html);
        Assert.Contains("Return for Correction", html);
        Assert.DoesNotContain("btn-save-draft", html);

        // Page must NOT pre-render deep criterion child items inside hidden DOM
        Assert.DoesNotContain("Hidden Criterion Only Inside Detail", html);

        // Fetch details via MVC proxy GET /reviews/{id}/details
        var detResp = await client.GetAsync($"/reviews/{Phase554StubData.Instance1Id}/details");
        Assert.Equal(HttpStatusCode.OK, detResp.StatusCode);
        var detJson = await detResp.Content.ReadAsStringAsync();
        Assert.Contains("Hidden Criterion Only Inside Detail", detJson);
        Assert.Contains("YesNo", detJson);
        Assert.Contains("Prior return note on record", detJson);

        // AJAX Approve returns JSON success
        using var approveReq = new HttpRequestMessage(HttpMethod.Post, $"/reviews/{Phase554StubData.Instance1Id}/approve");
        approveReq.Headers.Add("X-Requested-With", "XMLHttpRequest");
        approveReq.Content = new FormUrlEncodedContent(new[] { new KeyValuePair<string, string>("reviewRemarks", "Great session") });
        var approveResp = await client.SendAsync(approveReq);
        Assert.Equal(HttpStatusCode.OK, approveResp.StatusCode);
        Assert.Contains("approved", (await approveResp.Content.ReadAsStringAsync()).ToLowerInvariant());

        // Blank Return rejected on MVC POST
        using var badReturnReq = new HttpRequestMessage(HttpMethod.Post, $"/reviews/{Phase554StubData.Instance2Id}/return");
        badReturnReq.Headers.Add("X-Requested-With", "XMLHttpRequest");
        badReturnReq.Content = new FormUrlEncodedContent(new[] { new KeyValuePair<string, string>("returnReason", "   ") });
        var badReturnResp = await client.SendAsync(badReturnReq);
        Assert.Equal(HttpStatusCode.BadRequest, badReturnResp.StatusCode);

        // Valid Return succeeds (AJAX JSON + non-AJAX form redirect compatibility)
        using var returnReq = new HttpRequestMessage(HttpMethod.Post, $"/reviews/{Phase554StubData.Instance2Id}/return");
        returnReq.Headers.Add("X-Requested-With", "XMLHttpRequest");
        returnReq.Content = new FormUrlEncodedContent(new[] { new KeyValuePair<string, string>("returnReason", "Please expand remarks") });
        var returnResp = await client.SendAsync(returnReq);
        Assert.Equal(HttpStatusCode.OK, returnResp.StatusCode);

        var formApproveResp = await client.PostAsync($"/reviews/{Phase554StubData.Instance1Id}/approve",
            new FormUrlEncodedContent(new[] { new KeyValuePair<string, string>("returnUrl", "/tasks/T-1001") }));
        Assert.Equal(HttpStatusCode.Redirect, formApproveResp.StatusCode);
    }

    [Fact]
    public async Task MvcReviews_NonSupervisoryRoles_DeniedAccess()
    {
        using var coordClient = CreateAuthenticatedClient("Coordinator");
        Assert.Equal(HttpStatusCode.Forbidden, (await coordClient.GetAsync("/reviews")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await coordClient.GetAsync($"/reviews/{Phase554StubData.Instance1Id}/details")).StatusCode);

        using var teacherClient = CreateAuthenticatedClient("Teacher");
        Assert.Equal(HttpStatusCode.Forbidden, (await teacherClient.GetAsync("/reviews")).StatusCode);
    }

    [Fact]
    public async Task MvcReviewsIndex_Hotfix_IncludesMobileTableWidthReset_AndScrollRestorationGuards()
    {
        using var client = CreateAuthenticatedClient("Principal");

        var indexResp = await client.GetAsync("/reviews");
        Assert.Equal(HttpStatusCode.OK, indexResp.StatusCode);
        var html = WebUtility.HtmlDecode(await indexResp.Content.ReadAsStringAsync());

        // Cancel buttons restore focus inside the drawer without closing/unlocking parent drawer
        Assert.Contains("hideDecisionPanels(true)", html);
        Assert.Contains("document.documentElement.classList.add('review-drawer-open')", html);
        Assert.Contains("document.documentElement.classList.remove('review-drawer-open')", html);

        var cssResp = await client.GetAsync("/css/site.css");
        Assert.Equal(HttpStatusCode.OK, cssResp.StatusCode);
        var css = await cssResp.Content.ReadAsStringAsync();

        // Mobile queue table removes inherited .tbl min-width: 630px; drawer body isolates scroll
        Assert.Contains("min-width: 0 !important;", css);
        Assert.Contains("html.review-drawer-open,", css);
        Assert.Contains("overscroll-behavior: contain;", css);
    }

    private static class Phase554StubData
    {
        public static readonly Guid Task1Id = Guid.Parse("55400000-0000-0000-0000-000000000001");
        public static readonly Guid Instance1Id = Guid.Parse("55411111-1111-1111-1111-111111111111");
        public static readonly Guid Instance2Id = Guid.Parse("55422222-2222-2222-2222-222222222222");
    }

    private class Phase554AuthOptions : AuthenticationSchemeOptions
    {
        public string RoleName { get; set; } = "Principal";
    }

    private class Phase554TestAuthHandler : AuthenticationHandler<Phase554AuthOptions>
    {
        public Phase554TestAuthHandler(
            IOptionsMonitor<Phase554AuthOptions> options,
            ILoggerFactory logger,
            UrlEncoder encoder)
            : base(options, logger, encoder) { }

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var claims = new[]
            {
                new Claim(ClaimTypes.NameIdentifier, "55499999-9999-9999-9999-999999999999"),
                new Claim(ClaimTypes.Name, "Dr. Nadia Khan"),
                new Claim(ClaimTypes.Email, "nadia@greenfield.edu.pk"),
                new Claim(ClaimTypes.Role, Options.RoleName),
                new Claim("tenant_name", "Greenfield Public School"),
                new Claim("branch_name", "Main Campus")
            };
            var identity = new ClaimsIdentity(claims, Scheme.Name);
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }

    private class Phase554TestAntiforgery : Microsoft.AspNetCore.Antiforgery.IAntiforgery
    {
        public Microsoft.AspNetCore.Antiforgery.AntiforgeryTokenSet GetAndStoreTokens(Microsoft.AspNetCore.Http.HttpContext httpContext)
            => new("test-req", "test-cookie", "__RequestVerificationToken", "test-hdr");
        public Microsoft.AspNetCore.Antiforgery.AntiforgeryTokenSet GetTokens(Microsoft.AspNetCore.Http.HttpContext httpContext)
            => new("test-req", "test-cookie", "__RequestVerificationToken", "test-hdr");
        public Task<bool> IsRequestValidAsync(Microsoft.AspNetCore.Http.HttpContext httpContext) => Task.FromResult(true);
        public void SetCookieTokenAndHeader(Microsoft.AspNetCore.Http.HttpContext httpContext) { }
        public Task ValidateRequestAsync(Microsoft.AspNetCore.Http.HttpContext httpContext) => Task.CompletedTask;
    }

    private class Phase554StubApiClientProxy : DispatchProxy
    {
        public static IEduScopeApiClient Create() => DispatchProxy.Create<IEduScopeApiClient, Phase554StubApiClientProxy>();

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod == null) return null;

            switch (targetMethod.Name)
            {
                case nameof(IEduScopeApiClient.GetPendingReviewsAsync):
                {
                    IReadOnlyList<PendingReviewDto> list = new List<PendingReviewDto>
                    {
                        new()
                        {
                            AssessmentInstanceId = Phase554StubData.Instance1Id,
                            TaskOccurrenceId = Phase554StubData.Task1Id,
                            TaskCode = "T-5541",
                            TaskTitle = "Classroom Observation",
                            TemplateName = "Teacher Observation Rubric",
                            EvaluatorName = "Sana Fatima",
                            TargetName = "Ayesha Malik",
                            TargetType = "Teacher",
                            GradeName = "Grade 7-A",
                            SubjectName = "English",
                            ScorePercentage = 85m,
                            SubmittedAtUtc = DateTime.UtcNow,
                            Status = "Submitted"
                        },
                        new()
                        {
                            AssessmentInstanceId = Phase554StubData.Instance2Id,
                            TaskOccurrenceId = Phase554StubData.Task1Id,
                            TaskCode = "T-5542",
                            TaskTitle = "Notebook Check",
                            TemplateName = "Student Notebook Inspection",
                            EvaluatorName = "Sana Fatima",
                            TargetName = "Student Beta",
                            TargetType = "Student",
                            GradeName = "Grade 8",
                            SectionName = "8-B",
                            ScorePercentage = 72m,
                            SubmittedAtUtc = DateTime.UtcNow,
                            Status = "Submitted"
                        }
                    };
                    return Task.FromResult(list);
                }

                case nameof(IEduScopeApiClient.GetReviewDetailAsync):
                {
                    var detail = new ReviewDetailDto
                    {
                        AssessmentInstanceId = Phase554StubData.Instance1Id,
                        TaskOccurrenceId = Phase554StubData.Task1Id,
                        TaskCode = "T-5541",
                        TaskTitle = "Classroom Observation",
                        TemplateName = "Teacher Observation Rubric",
                        TemplateVersionNumber = 1,
                        TargetType = "Teacher",
                        TargetDisplayName = "Ayesha Malik",
                        GradeName = "Grade 7-A",
                        SubjectName = "English",
                        EvaluatorName = "Sana Fatima",
                        Status = "Submitted",
                        ScheduledDate = DateTime.UtcNow.Date,
                        SubmittedAtUtc = DateTime.UtcNow,
                        NormalizedPercentage = 85m,
                        RawScoreEarned = 8.5m,
                        MaxScorePossible = 10m,
                        EvaluatorRemarks = "Clear delivery",
                        ReturnReason = "Prior return note on record",
                        CanApproveOrReturn = true,
                        CriteriaTree = new List<TaskCriterionDto>
                        {
                            new("C1", "Hidden Criterion Only Inside Detail", null, "YesNo", "Direct", 1m, 1m, true, 1,
                                ExistingResponse: "No", ExistingNumericScore: 0m, CriterionId: Guid.NewGuid())
                        }
                    };
                    return Task.FromResult<ApiResponse<ReviewDetailDto>?>(ApiResponse<ReviewDetailDto>.Ok(detail));
                }

                case nameof(IEduScopeApiClient.ApproveAssessmentAsync):
                    return Task.FromResult<ApiResponse<AssessmentInstanceDto>?>(ApiResponse<AssessmentInstanceDto>.Ok(new AssessmentInstanceDto
                    {
                        Id = (Guid)args![0]!,
                        Status = "Approved"
                    }));

                case nameof(IEduScopeApiClient.ReturnAssessmentAsync):
                    return Task.FromResult<ApiResponse<AssessmentInstanceDto>?>(ApiResponse<AssessmentInstanceDto>.Ok(new AssessmentInstanceDto
                    {
                        Id = (Guid)args![0]!,
                        Status = "Returned"
                    }));
            }

            return GetDefaultTaskResult(targetMethod.ReturnType);
        }

        private static object? GetDefaultTaskResult(Type returnType)
        {
            if (returnType.IsGenericType && returnType.GetGenericTypeDefinition() == typeof(Task<>))
            {
                var innerType = returnType.GetGenericArguments()[0];
                object? defaultInner = null;
                if (innerType.IsGenericType && (innerType.GetGenericTypeDefinition() == typeof(IReadOnlyList<>) || innerType.GetGenericTypeDefinition() == typeof(List<>)))
                {
                    var elemType = innerType.GetGenericArguments()[0];
                    defaultInner = Activator.CreateInstance(typeof(List<>).MakeGenericType(elemType));
                }
                else if (innerType.IsValueType)
                {
                    defaultInner = Activator.CreateInstance(innerType);
                }

                var method = typeof(Task).GetMethod(nameof(Task.FromResult))!.MakeGenericMethod(innerType);
                return method.Invoke(null, new[] { defaultInner });
            }
            return Task.CompletedTask;
        }
    }
}
