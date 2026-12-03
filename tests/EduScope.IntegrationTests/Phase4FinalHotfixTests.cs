using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using EduScope.Contracts.Academic;
using EduScope.Contracts.Auth;
using EduScope.Contracts.Common;
using EduScope.Contracts.TeacherForms;
using EduScope.Contracts.Templates;
using EduScope.Domain.Enums;
using EduScope.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace EduScope.IntegrationTests;

[Collection(EduScopeTestCollection.Name)]
public class Phase4FinalHotfixTests : IClassFixture<EduScopeApiTestFactory>
{
    private readonly HttpClient _client;

    public Phase4FinalHotfixTests(EduScopeApiTestFactory factory)
    {
        _client = factory.CreateClient();
    }

    private async Task<string> GetPrincipalTokenAsync()
    {
        var response = await _client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("nadia@greenfield.edu.pk", "Password123!"));
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<LoginResponse>>();
        return body!.Data!.Token;
    }

    private async Task<string> GetTeacherTokenAsync()
    {
        var response = await _client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("ayesha@greenfield.edu.pk", "Password123!"));
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<LoginResponse>>();
        return body!.Data!.Token;
    }

    #region BUG-410: Preview Scoring State & Recalculation

    [Fact]
    public async Task Bug410_PreviewCalculate_YesNo_SwitchingBetweenZeroAndOne_CalculatesAccurately()
    {
        var token = await GetPrincipalTokenAsync();

        // 1. Create a template with a Yes/No criterion
        var createReq = new CreateTemplateRequest
        {
            Name = "YesNo Preview Calculation Verification Template",
            Code = $"TMP-YN-{Guid.NewGuid():N}"[..12],
            Category = "Compliance",
            TargetType = AssessmentTargetType.Teacher,
            TemplateType = TemplateType.Assessment
        };

        using var createMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessment-templates");
        createMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        createMsg.Content = JsonContent.Create(createReq);
        var createResp = await _client.SendAsync(createMsg);
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var template = (await createResp.Content.ReadFromJsonAsync<ApiResponse<AssessmentTemplateDto>>())!.Data!;

        // 2. Fetch draft version ID
        using var versMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/assessment-templates/{template.Id}/versions");
        versMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var vers = (await (await _client.SendAsync(versMsg)).Content.ReadFromJsonAsync<ApiResponse<List<TemplateVersionDto>>>())!.Data!;
        var versionId = vers.First().Id;

        // 3. Add a direct Yes/No criterion
        var critReq = new CreateCriterionRequest
        {
            Code = "YN-01",
            Title = "Classroom safety protocol observed",
            ResponseType = CriterionResponseType.YesNo,
            ScoringMode = CriterionScoringMode.Direct,
            MinScore = 0m,
            MaxScore = 5m,
            Weight = 1m,
            IsRequired = true
        };

        using var addCritMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-templates/{template.Id}/versions/{versionId}/criteria");
        addCritMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        addCritMsg.Content = JsonContent.Create(critReq);
        var critResp = await _client.SendAsync(addCritMsg);
        Assert.Equal(HttpStatusCode.OK, critResp.StatusCode);
        var criterion = (await critResp.Content.ReadFromJsonAsync<ApiResponse<TemplateCriterionDto>>())!.Data!;

        // Scenario 1: Calculate with Yes (numericScore = 1)
        var yesCalcReq = new ScoreCalculationPreviewRequest
        {
            TemplateVersionId = versionId,
            Responses = new List<CriterionResponseSample>
            {
                new()
                {
                    CriterionId = criterion.Id,
                    NumericScore = 1m,
                    StringValue = "Yes",
                    IsNotApplicable = false
                }
            }
        };

        using var yesMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessment-templates/preview-calculate");
        yesMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        yesMsg.Content = JsonContent.Create(yesCalcReq);
        var yesResp = await _client.SendAsync(yesMsg);
        Assert.Equal(HttpStatusCode.OK, yesResp.StatusCode);
        var yesResult = (await yesResp.Content.ReadFromJsonAsync<ApiResponse<ScoreCalculationPreviewResponse>>())!.Data!;

        Assert.Equal(5m, yesResult.RawScoreEarned);
        Assert.Equal(5m, yesResult.MaxScorePossible);
        Assert.Equal(100m, yesResult.NormalizedPercentage);

        // Scenario 2: Switch to No (numericScore = 0)
        var noCalcReq = new ScoreCalculationPreviewRequest
        {
            TemplateVersionId = versionId,
            Responses = new List<CriterionResponseSample>
            {
                new()
                {
                    CriterionId = criterion.Id,
                    NumericScore = 0m,
                    StringValue = "No",
                    IsNotApplicable = false
                }
            }
        };

        using var noMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessment-templates/preview-calculate");
        noMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        noMsg.Content = JsonContent.Create(noCalcReq);
        var noResp = await _client.SendAsync(noMsg);
        Assert.Equal(HttpStatusCode.OK, noResp.StatusCode);
        var noResult = (await noResp.Content.ReadFromJsonAsync<ApiResponse<ScoreCalculationPreviewResponse>>())!.Data!;

        Assert.Equal(0m, noResult.RawScoreEarned);
        Assert.Equal(5m, noResult.MaxScorePossible);
        Assert.Equal(0m, noResult.NormalizedPercentage);

        // Scenario 3: Switch back to Yes (numericScore = 1)
        using var yesAgainMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessment-templates/preview-calculate");
        yesAgainMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        yesAgainMsg.Content = JsonContent.Create(yesCalcReq);
        var yesAgainResp = await _client.SendAsync(yesAgainMsg);
        Assert.Equal(HttpStatusCode.OK, yesAgainResp.StatusCode);
        var yesAgainResult = (await yesAgainResp.Content.ReadFromJsonAsync<ApiResponse<ScoreCalculationPreviewResponse>>())!.Data!;

        Assert.Equal(100m, yesAgainResult.NormalizedPercentage);
    }

    [Fact]
    public async Task Bug410_PreviewCalculate_RatingAndNumeric_RecalculatesAccurately()
    {
        var token = await GetPrincipalTokenAsync();

        // 1. Create a template with Rating1To5 and NumericMarks criteria
        var createReq = new CreateTemplateRequest
        {
            Name = "Rating and Numeric Preview Template",
            Code = $"TMP-RN-{Guid.NewGuid():N}"[..12],
            Category = "Academics",
            TargetType = AssessmentTargetType.Teacher,
            TemplateType = TemplateType.Assessment
        };

        using var createMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessment-templates");
        createMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        createMsg.Content = JsonContent.Create(createReq);
        var template = (await (await _client.SendAsync(createMsg)).Content.ReadFromJsonAsync<ApiResponse<AssessmentTemplateDto>>())!.Data!;

        using var versMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/assessment-templates/{template.Id}/versions");
        versMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var vers = (await (await _client.SendAsync(versMsg)).Content.ReadFromJsonAsync<ApiResponse<List<TemplateVersionDto>>>())!.Data!;
        var versionId = vers.First().Id;

        // Add Rating (1..5, weight 1)
        var ratingReq = new CreateCriterionRequest
        {
            Code = "R-01",
            Title = "Student Engagement",
            ResponseType = CriterionResponseType.Rating1To5,
            ScoringMode = CriterionScoringMode.Direct,
            MinScore = 0m,
            MaxScore = 5m,
            Weight = 1m
        };
        using var rMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-templates/{template.Id}/versions/{versionId}/criteria");
        rMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        rMsg.Content = JsonContent.Create(ratingReq);
        var ratingCrit = (await (await _client.SendAsync(rMsg)).Content.ReadFromJsonAsync<ApiResponse<TemplateCriterionDto>>())!.Data!;

        // Add Numeric (0..10, weight 1)
        var numReq = new CreateCriterionRequest
        {
            Code = "N-01",
            Title = "Quiz Performance",
            ResponseType = CriterionResponseType.NumericMarks,
            ScoringMode = CriterionScoringMode.Direct,
            MinScore = 0m,
            MaxScore = 10m,
            Weight = 1m
        };
        using var nMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-templates/{template.Id}/versions/{versionId}/criteria");
        nMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        nMsg.Content = JsonContent.Create(numReq);
        var numCrit = (await (await _client.SendAsync(nMsg)).Content.ReadFromJsonAsync<ApiResponse<TemplateCriterionDto>>())!.Data!;

        // Test 1: Rating 2, Numeric 4 (Total earned = 2 + 4 = 6; Total max = 5 + 10 = 15; Normalized = 40%)
        var calc1Req = new ScoreCalculationPreviewRequest
        {
            TemplateVersionId = versionId,
            Responses = new List<CriterionResponseSample>
            {
                new() { CriterionId = ratingCrit.Id, NumericScore = 2m },
                new() { CriterionId = numCrit.Id, NumericScore = 4m }
            }
        };

        using var c1Msg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessment-templates/preview-calculate");
        c1Msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        c1Msg.Content = JsonContent.Create(calc1Req);
        var r1 = (await (await _client.SendAsync(c1Msg)).Content.ReadFromJsonAsync<ApiResponse<ScoreCalculationPreviewResponse>>())!.Data!;
        Assert.Equal(6m, r1.RawScoreEarned);
        Assert.Equal(15m, r1.MaxScorePossible);
        Assert.Equal(40m, r1.NormalizedPercentage);

        // Test 2: Rating 5, Numeric 8 (Total earned = 5 + 8 = 13; Total max = 15; Normalized = 13/15 * 100 = 86.67%)
        var calc2Req = new ScoreCalculationPreviewRequest
        {
            TemplateVersionId = versionId,
            Responses = new List<CriterionResponseSample>
            {
                new() { CriterionId = ratingCrit.Id, NumericScore = 5m },
                new() { CriterionId = numCrit.Id, NumericScore = 8m }
            }
        };

        using var c2Msg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessment-templates/preview-calculate");
        c2Msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        c2Msg.Content = JsonContent.Create(calc2Req);
        var r2 = (await (await _client.SendAsync(c2Msg)).Content.ReadFromJsonAsync<ApiResponse<ScoreCalculationPreviewResponse>>())!.Data!;
        Assert.Equal(13m, r2.RawScoreEarned);
        Assert.Equal(15m, r2.MaxScorePossible);
        Assert.Equal(86.67m, r2.NormalizedPercentage);

        // Test 3: Numeric marked N/A -> only Rating 5 counts (5 / 5 = 100%)
        var calc3Req = new ScoreCalculationPreviewRequest
        {
            TemplateVersionId = versionId,
            Responses = new List<CriterionResponseSample>
            {
                new() { CriterionId = ratingCrit.Id, NumericScore = 5m },
                new() { CriterionId = numCrit.Id, IsNotApplicable = true, NotApplicableReason = "Quiz not administered today" }
            }
        };

        using var c3Msg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessment-templates/preview-calculate");
        c3Msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        c3Msg.Content = JsonContent.Create(calc3Req);
        var r3 = (await (await _client.SendAsync(c3Msg)).Content.ReadFromJsonAsync<ApiResponse<ScoreCalculationPreviewResponse>>())!.Data!;
        Assert.Equal(5m, r3.RawScoreEarned);
        Assert.Equal(5m, r3.MaxScorePossible);
        Assert.Equal(100m, r3.NormalizedPercentage);
    }

    #endregion

    #region BUG-411: Template Active Checkbox & Archive Workflow

    [Fact]
    public async Task Bug411_TemplateUpdate_UncheckingActive_PersistsFalse_AndCanBeReactivated()
    {
        var token = await GetPrincipalTokenAsync();

        // 1. Create active template
        var createReq = new CreateTemplateRequest
        {
            Name = "Template Activation Toggle Test",
            Code = $"TMP-ACT-{Guid.NewGuid():N}"[..12],
            Category = "Pedagogy",
            TargetType = AssessmentTargetType.Teacher,
            TemplateType = TemplateType.Assessment
        };

        using var createMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessment-templates");
        createMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        createMsg.Content = JsonContent.Create(createReq);
        var created = (await (await _client.SendAsync(createMsg)).Content.ReadFromJsonAsync<ApiResponse<AssessmentTemplateDto>>())!.Data!;
        Assert.True(created.IsActive, "Newly created template should be active");

        // 2. Update with IsActive = false
        var deactivateReq = new UpdateTemplateRequest
        {
            Name = created.Name,
            Category = created.Category,
            TargetType = created.TargetType,
            TemplateType = created.TemplateType,
            IsActive = false
        };

        using var update1Msg = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/assessment-templates/{created.Id}");
        update1Msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        update1Msg.Content = JsonContent.Create(deactivateReq);
        var update1Resp = await _client.SendAsync(update1Msg);
        Assert.Equal(HttpStatusCode.OK, update1Resp.StatusCode);
        var deactivated = (await update1Resp.Content.ReadFromJsonAsync<ApiResponse<AssessmentTemplateDto>>())!.Data!;
        Assert.False(deactivated.IsActive, "Template IsActive should be false after updating with IsActive = false");

        // 3. Confirm database persistence by fetching by ID
        using var fetch1Msg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/assessment-templates/{created.Id}");
        fetch1Msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var fetched1 = (await (await _client.SendAsync(fetch1Msg)).Content.ReadFromJsonAsync<ApiResponse<AssessmentTemplateDto>>())!.Data!;
        Assert.False(fetched1.IsActive, "Database persisted IsActive must be false");

        // 4. Reactivate template (IsActive = true)
        var reactivateReq = new UpdateTemplateRequest
        {
            Name = created.Name,
            Category = created.Category,
            TargetType = created.TargetType,
            TemplateType = created.TemplateType,
            IsActive = true
        };

        using var update2Msg = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/assessment-templates/{created.Id}");
        update2Msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        update2Msg.Content = JsonContent.Create(reactivateReq);
        var update2Resp = await _client.SendAsync(update2Msg);
        Assert.Equal(HttpStatusCode.OK, update2Resp.StatusCode);
        var reactivated = (await update2Resp.Content.ReadFromJsonAsync<ApiResponse<AssessmentTemplateDto>>())!.Data!;
        Assert.True(reactivated.IsActive, "Template IsActive should be true after reactivation");

        // 5. Confirm database persistence of reactivation
        using var fetch2Msg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/assessment-templates/{created.Id}");
        fetch2Msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var fetched2 = (await (await _client.SendAsync(fetch2Msg)).Content.ReadFromJsonAsync<ApiResponse<AssessmentTemplateDto>>())!.Data!;
        Assert.True(fetched2.IsActive, "Database persisted IsActive must be true after reactivation");
    }

    [Fact]
    public async Task Bug411_ArchiveTemplate_SetsIsActiveFalse_PreservesPublishedVersions_AndBlocksNewAssignments()
    {
        var principalToken = await GetPrincipalTokenAsync();
        var teacherToken = await GetTeacherTokenAsync();

        // 1. Create a template and publish it
        var createReq = new CreateTemplateRequest
        {
            Name = "Template For Archive Lifecycle Test",
            Code = $"TMP-ARC-{Guid.NewGuid():N}"[..12],
            Category = "Curriculum",
            TargetType = AssessmentTargetType.Teacher,
            TemplateType = TemplateType.TeacherForm
        };

        using var createMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessment-templates");
        createMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        createMsg.Content = JsonContent.Create(createReq);
        var template = (await (await _client.SendAsync(createMsg)).Content.ReadFromJsonAsync<ApiResponse<AssessmentTemplateDto>>())!.Data!;

        // Get draft version
        using var versMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/assessment-templates/{template.Id}/versions");
        versMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var vers = (await (await _client.SendAsync(versMsg)).Content.ReadFromJsonAsync<ApiResponse<List<TemplateVersionDto>>>())!.Data!;
        var draftVersion = vers.First();

        // Add a criterion so it can be published
        var critReq = new CreateCriterionRequest
        {
            Code = "C-01",
            Title = "Topic coverage completion",
            ResponseType = CriterionResponseType.YesNo,
            ScoringMode = CriterionScoringMode.NoneGroup
        };
        using var critMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-templates/{template.Id}/versions/{draftVersion.Id}/criteria");
        critMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        critMsg.Content = JsonContent.Create(critReq);
        await _client.SendAsync(critMsg);

        // Publish version
        var pubReq = new PublishTemplateVersionRequest { ChangeSummary = "Approved for school year" };
        using var pubMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-templates/{template.Id}/versions/{draftVersion.Id}/publish");
        pubMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        pubMsg.Content = JsonContent.Create(pubReq);
        var pubResp = await _client.SendAsync(pubMsg);
        Assert.Equal(HttpStatusCode.OK, pubResp.StatusCode);

        // Verify published state
        using var checkPubMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/assessment-templates/{template.Id}");
        checkPubMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var publishedTemplate = (await (await _client.SendAsync(checkPubMsg)).Content.ReadFromJsonAsync<ApiResponse<AssessmentTemplateDto>>())!.Data!;
        Assert.NotNull(publishedTemplate.CurrentPublishedVersionId);

        // 2. Call Archive API (DELETE /api/v1/assessment-templates/{id})
        using var archiveMsg = new HttpRequestMessage(HttpMethod.Delete, $"/api/v1/assessment-templates/{template.Id}");
        archiveMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var archiveResp = await _client.SendAsync(archiveMsg);
        Assert.Equal(HttpStatusCode.OK, archiveResp.StatusCode);

        // 3. Verify template is archived (IsActive = false)
        using var fetchArchivedMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/assessment-templates/{template.Id}");
        fetchArchivedMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var archivedTemplate = (await (await _client.SendAsync(fetchArchivedMsg)).Content.ReadFromJsonAsync<ApiResponse<AssessmentTemplateDto>>())!.Data!;
        Assert.False(archivedTemplate.IsActive, "Archived template must have IsActive = false");

        // 4. Verify historical published version remains Published (published version protection)
        using var checkVerMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/assessment-templates/{template.Id}/versions/{draftVersion.Id}");
        checkVerMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var historicalVersion = (await (await _client.SendAsync(checkVerMsg)).Content.ReadFromJsonAsync<ApiResponse<TemplateVersionDto>>())!.Data!;
        Assert.Equal(TemplateStatus.Published, historicalVersion.Status);

        // 5. Verify attempting to assign this archived template to a teacher is rejected (HTTP 400 Bad Request)
        using var teacherFormsMsg = new HttpRequestMessage(HttpMethod.Get, "/api/v1/teacher-forms");
        teacherFormsMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", teacherToken);
        var tfList = (await (await _client.SendAsync(teacherFormsMsg)).Content.ReadFromJsonAsync<ApiResponse<List<TeacherFormDto>>>())!.Data!;
        var teacherUserId = tfList.First().TeacherUserId;

        var assignReq = new AssignTeacherFormRequest
        {
            TemplateId = template.Id,
            TeacherUserId = teacherUserId,
            Title = "Unauthorized Assignment of Archived Template",
            DueDate = DateTime.UtcNow.AddDays(7)
        };

        using var assignMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/teacher-forms/assign");
        assignMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        assignMsg.Content = JsonContent.Create(assignReq);
        var assignResp = await _client.SendAsync(assignMsg);

        Assert.Equal(HttpStatusCode.BadRequest, assignResp.StatusCode);
    }

    #endregion
}
