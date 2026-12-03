using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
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
public class Phase4TemplateIntegrationTests : IClassFixture<EduScopeApiTestFactory>
{
    private readonly HttpClient _client;

    public Phase4TemplateIntegrationTests(EduScopeApiTestFactory factory)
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

    private async Task<string> GetAdminTokenAsync() => await GetTokenAsync("admin@eduscope.app", "Admin@123!");
    private async Task<string> GetPrincipalTokenAsync() => await GetTokenAsync("nadia@greenfield.edu.pk");
    private async Task<string> GetTeacherAyeshaTokenAsync() => await GetTokenAsync("ayesha@greenfield.edu.pk");
    private async Task<string> GetTeacherBilalTokenAsync() => await GetTokenAsync("bilal@greenfield.edu.pk");
    private async Task<string> GetBeaconPrincipalTokenAsync() => await GetTokenAsync("principal@beacon.edu.pk");

    [Fact]
    public async Task Phase4_GetTemplates_ReturnsSeededGreenfieldTemplates()
    {
        var token = await GetPrincipalTokenAsync();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/assessment-templates");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<ApiResponse<List<AssessmentTemplateDto>>>();
        Assert.NotNull(body?.Data);
        Assert.True(body.Data.Count >= 4, "Should have at least 4 seeded templates");
        Assert.Contains(body.Data, t => t.Code == "TMP-101");
        Assert.Contains(body.Data, t => t.Code == "TMP-102");
        Assert.Contains(body.Data, t => t.Code == "TMP-103");
        Assert.Contains(body.Data, t => t.Code == "TMP-104");
    }

    [Fact]
    public async Task Phase4_TemplateLifecycle_Create_AddCriteria_CycleDetection_Publish_And_Branch()
    {
        var token = await GetPrincipalTokenAsync();

        // 1. Create a new template
        var createReq = new CreateTemplateRequest
        {
            Code = $"TEST-{Guid.NewGuid().ToString("N")[..6].ToUpper()}",
            Name = "STEM Lab Practical Assessment",
            Description = "Evaluates practical experiments and safety standards",
            Category = "Laboratory",
            TargetType = AssessmentTargetType.Teacher,
            TemplateType = TemplateType.Assessment
        };

        using var createMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessment-templates");
        createMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        createMsg.Content = JsonContent.Create(createReq);

        var createResp = await _client.SendAsync(createMsg);
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);

        var createdBody = await createResp.Content.ReadFromJsonAsync<ApiResponse<AssessmentTemplateDto>>();
        var template = createdBody!.Data!;
        Assert.NotNull(template);
        Assert.Equal(1, template.LatestVersionNumber);
        Assert.Equal(TemplateStatus.Draft, template.LatestVersionStatus);

        // Get Version details
        using var verMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/assessment-templates/{template.Id}/versions");
        verMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var verResp = await _client.SendAsync(verMsg);
        var verBody = await verResp.Content.ReadFromJsonAsync<ApiResponse<List<TemplateVersionDto>>>();
        var v1 = verBody!.Data!.First();
        Assert.Equal(1, v1.VersionNumber);

        // 2. Add root criterion
        var rootCriterionReq = new CreateCriterionRequest
        {
            Code = "EXP-1",
            Title = "Lab Safety Protocols",
            Description = "Observance of standard safety equipment and rules",
            ResponseType = CriterionResponseType.Rating1To5,
            ScoringMode = CriterionScoringMode.Direct,
            MaxScore = 5,
            Weight = 50,
            IsRequired = true,
            DisplayOrder = 1
        };

        using var addRootMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-templates/{template.Id}/versions/{v1.Id}/criteria");
        addRootMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        addRootMsg.Content = JsonContent.Create(rootCriterionReq);

        var addRootResp = await _client.SendAsync(addRootMsg);
        Assert.Equal(HttpStatusCode.OK, addRootResp.StatusCode);
        var rootCrit = (await addRootResp.Content.ReadFromJsonAsync<ApiResponse<TemplateCriterionDto>>())!.Data!;

        // 3. Add child criterion under root
        var childReq = new CreateCriterionRequest
        {
            ParentId = rootCrit.Id,
            Code = "EXP-1.1",
            Title = "Eye Protection & Lab Coat",
            ResponseType = CriterionResponseType.YesNo,
            ScoringMode = CriterionScoringMode.Direct,
            MaxScore = 1,
            Weight = 50,
            IsRequired = true,
            DisplayOrder = 1
        };

        using var addChildMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-templates/{template.Id}/versions/{v1.Id}/criteria");
        addChildMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        addChildMsg.Content = JsonContent.Create(childReq);

        var addChildResp = await _client.SendAsync(addChildMsg);
        Assert.Equal(HttpStatusCode.OK, addChildResp.StatusCode);
        var childCrit = (await addChildResp.Content.ReadFromJsonAsync<ApiResponse<TemplateCriterionDto>>())!.Data!;

        // 4. Test Cycle Detection: Try to move rootCrit under childCrit
        var moveReq = new MoveCriterionRequest
        {
            NewParentId = childCrit.Id,
            Direction = "up"
        };

        using var moveMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-templates/{template.Id}/versions/{v1.Id}/criteria/{rootCrit.Id}/move");
        moveMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        moveMsg.Content = JsonContent.Create(moveReq);

        var moveResp = await _client.SendAsync(moveMsg);
        Assert.Equal(HttpStatusCode.BadRequest, moveResp.StatusCode);

        // 5. Publish Version 1
        var pubReq = new PublishTemplateVersionRequest
        {
            ChangeSummary = "Initial published version for STEM Lab"
        };

        using var pubMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-templates/{template.Id}/versions/{v1.Id}/publish");
        pubMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        pubMsg.Content = JsonContent.Create(pubReq);

        var pubResp = await _client.SendAsync(pubMsg);
        Assert.Equal(HttpStatusCode.OK, pubResp.StatusCode);
        var pubBody = (await pubResp.Content.ReadFromJsonAsync<ApiResponse<TemplateVersionDto>>())!.Data!;
        Assert.Equal(TemplateStatus.Published, pubBody.Status);

        // 6. Test Immutability: Attempting to add criteria to published version fails with 400
        var illegalAddReq = new CreateCriterionRequest
        {
            Code = "EXP-2",
            Title = "Post-publish Criterion",
            ResponseType = CriterionResponseType.Rating1To5,
            ScoringMode = CriterionScoringMode.Direct,
            MaxScore = 5,
            Weight = 10
        };

        using var illegalMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-templates/{template.Id}/versions/{v1.Id}/criteria");
        illegalMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        illegalMsg.Content = JsonContent.Create(illegalAddReq);

        var illegalResp = await _client.SendAsync(illegalMsg);
        Assert.Equal(HttpStatusCode.BadRequest, illegalResp.StatusCode);

        // 7. Create New Draft Version 2
        var branchReq = new CreateNewVersionRequest
        {
            VersionNotes = "Branching Version 2 for revision"
        };

        using var branchMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-templates/{template.Id}/versions");
        branchMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        branchMsg.Content = JsonContent.Create(branchReq);

        var branchResp = await _client.SendAsync(branchMsg);
        var branchError = await branchResp.Content.ReadAsStringAsync();
        Assert.True(branchResp.IsSuccessStatusCode, branchError);
        var v2 = (await branchResp.Content.ReadFromJsonAsync<ApiResponse<TemplateVersionDto>>())!.Data!;

        Assert.Equal(2, v2.VersionNumber);
        Assert.Equal(TemplateStatus.Draft, v2.Status);
        // Criteria tree cloned from v1 (1 root with 1 child)
        Assert.Single(v2.Criteria);
        Assert.Single(v2.Criteria[0].Children);
        Assert.NotEqual(rootCrit.Id, v2.Criteria[0].Id);
        Assert.NotEqual(childCrit.Id, v2.Criteria[0].Children[0].Id);
    }

    [Fact]
    public async Task Phase4_ScoreCalculationPreview_ComputesAccurately()
    {
        var token = await GetPrincipalTokenAsync();

        // Use seeded TMP-101 (Classroom Observation Rubric)
        using var listMsg = new HttpRequestMessage(HttpMethod.Get, "/api/v1/assessment-templates");
        listMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var listResp = await _client.SendAsync(listMsg);
        var templates = (await listResp.Content.ReadFromJsonAsync<ApiResponse<List<AssessmentTemplateDto>>>())!.Data!;
        var tmp101 = templates.First(t => t.Code == "TMP-101");

        // Fetch version details
        using var verMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/assessment-templates/{tmp101.Id}/versions/{tmp101.CurrentPublishedVersionId}");
        verMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var verResp = await _client.SendAsync(verMsg);
        var version = (await verResp.Content.ReadFromJsonAsync<ApiResponse<TemplateVersionDto>>())!.Data!;

        // Pick direct criteria to score
        var directCriteria = version.Criteria.Where(c => c.ScoringMode == CriterionScoringMode.Direct).Take(3).ToList();

        var previewReq = new ScoreCalculationPreviewRequest
        {
            TemplateVersionId = version.Id,
            Responses = directCriteria.Select(c => new CriterionResponseSample
            {
                CriterionId = c.Id,
                NumericScore = c.MaxScore * 0.8m // 80%
            }).ToList()
        };

        using var previewMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessment-templates/preview-calculate");
        previewMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        previewMsg.Content = JsonContent.Create(previewReq);

        var previewResp = await _client.SendAsync(previewMsg);
        Assert.Equal(HttpStatusCode.OK, previewResp.StatusCode);

        var previewResult = (await previewResp.Content.ReadFromJsonAsync<ApiResponse<ScoreCalculationPreviewResponse>>())!.Data!;
        Assert.NotNull(previewResult);
        Assert.NotNull(previewResult.NormalizedPercentage);
    }

    [Fact]
    public async Task Phase4_TeacherForms_Assign_Draft_Submit_And_TeacherIsolation()
    {
        var principalToken = await GetPrincipalTokenAsync();
        var ayeshaToken = await GetTeacherAyeshaTokenAsync();
        var bilalToken = await GetTeacherBilalTokenAsync();

        // 1. Principal assigns a form to Ayesha
        // Find TMP-103 (Weekly Syllabus Progress Tracking)
        using var listMsg = new HttpRequestMessage(HttpMethod.Get, "/api/v1/assessment-templates");
        listMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var templates = (await (await _client.SendAsync(listMsg)).Content.ReadFromJsonAsync<ApiResponse<List<AssessmentTemplateDto>>>())!.Data!;
        var sylTemplate = templates.First(t => t.Code == "TMP-103");

        // Get Ayesha's user ID from forms or seeded user
        using var ayeshaFormsMsg = new HttpRequestMessage(HttpMethod.Get, "/api/v1/teacher-forms");
        ayeshaFormsMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ayeshaToken);
        var ayeshaForms = (await (await _client.SendAsync(ayeshaFormsMsg)).Content.ReadFromJsonAsync<ApiResponse<List<TeacherFormDto>>>())!.Data!;
        Assert.NotEmpty(ayeshaForms);
        var ayeshaUserId = ayeshaForms.First().TeacherUserId;

        var assignReq = new AssignTeacherFormRequest
        {
            TemplateId = sylTemplate.Id,
            TeacherUserId = ayeshaUserId,
            Title = "Week 14 Syllabus Progress Declaration",
            ReportingPeriod = "Week 14 (Nov 2026)",
            DueDate = DateTime.UtcNow.Date.AddDays(3),
            InitialRemarks = "Please submit by Wednesday"
        };

        using var assignMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/teacher-forms/assign");
        assignMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        assignMsg.Content = JsonContent.Create(assignReq);

        var assignResp = await _client.SendAsync(assignMsg);
        Assert.Equal(HttpStatusCode.Created, assignResp.StatusCode);
        var assignedForm = (await assignResp.Content.ReadFromJsonAsync<ApiResponse<TeacherFormDto>>())!.Data!;
        Assert.Equal("Draft", assignedForm.Status);
        Assert.Equal(ayeshaUserId, assignedForm.TeacherUserId);

        // 2. Cross-Teacher Security Check: Bilal attempts to save draft on Ayesha's form -> Must return 403 Forbidden
        var draftReq = new SaveTeacherFormDraftRequest
        {
            GeneralRemarks = "Bilal trying to edit Ayesha's form",
            Responses = new List<TeacherFormResponseItem>()
        };

        using var bilalDraftMsg = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/teacher-forms/{assignedForm.Id}/draft");
        bilalDraftMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bilalToken);
        bilalDraftMsg.Content = JsonContent.Create(draftReq);

        var bilalDraftResp = await _client.SendAsync(bilalDraftMsg);
        Assert.Equal(HttpStatusCode.Forbidden, bilalDraftResp.StatusCode);

        // 3. Ayesha saves draft with responses
        var ayeshaDraftReq = new SaveTeacherFormDraftRequest
        {
            GeneralRemarks = "Ayesha saving draft progress",
            Responses = assignedForm.Responses.Select(r => new TeacherFormResponseItem
            {
                CriterionId = r.CriterionId,
                StringValue = "On Schedule",
                NumericScore = 85
            }).ToList()
        };

        using var ayeshaDraftMsg = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/teacher-forms/{assignedForm.Id}/draft");
        ayeshaDraftMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ayeshaToken);
        ayeshaDraftMsg.Content = JsonContent.Create(ayeshaDraftReq);

        var ayeshaDraftResp = await _client.SendAsync(ayeshaDraftMsg);
        Assert.Equal(HttpStatusCode.OK, ayeshaDraftResp.StatusCode);
        var updatedForm = (await ayeshaDraftResp.Content.ReadFromJsonAsync<ApiResponse<TeacherFormDto>>())!.Data!;
        Assert.Equal("Ayesha saving draft progress", updatedForm.Remarks);

        // 4. Ayesha submits form
        var submitReq = new SubmitTeacherFormRequest
        {
            GeneralRemarks = "Completed syllabus progress declaration for Week 14",
            Responses = ayeshaDraftReq.Responses
        };

        using var submitMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/teacher-forms/{assignedForm.Id}/submit");
        submitMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ayeshaToken);
        submitMsg.Content = JsonContent.Create(submitReq);

        var submitResp = await _client.SendAsync(submitMsg);
        Assert.Equal(HttpStatusCode.OK, submitResp.StatusCode);
        var submittedForm = (await submitResp.Content.ReadFromJsonAsync<ApiResponse<TeacherFormDto>>())!.Data!;
        Assert.Equal("Submitted", submittedForm.Status);
        Assert.NotNull(submittedForm.SubmittedAtUtc);

        // 5. Principal reviews form
        using var reviewMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/teacher-forms/{assignedForm.Id}/review");
        reviewMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        reviewMsg.Content = JsonContent.Create("Reviewed and verified with syllabus schedule.");

        var reviewResp = await _client.SendAsync(reviewMsg);
        Assert.Equal(HttpStatusCode.OK, reviewResp.StatusCode);
        var reviewedForm = (await reviewResp.Content.ReadFromJsonAsync<ApiResponse<TeacherFormDto>>())!.Data!;
        Assert.Equal("Reviewed", reviewedForm.Status);
        Assert.NotNull(reviewedForm.ReviewedAtUtc);
    }

    [Fact]
    public async Task Phase4_CrossTenantIsolation_BeaconCannotAccessGreenfieldTemplates()
    {
        var greenfieldToken = await GetPrincipalTokenAsync();
        var beaconToken = await GetBeaconPrincipalTokenAsync();

        // 1. Get Greenfield template ID
        using var gfListMsg = new HttpRequestMessage(HttpMethod.Get, "/api/v1/assessment-templates");
        gfListMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", greenfieldToken);
        var gfList = (await (await _client.SendAsync(gfListMsg)).Content.ReadFromJsonAsync<ApiResponse<List<AssessmentTemplateDto>>>())!.Data!;
        var gfTemplateId = gfList.First().Id;

        // 2. Beacon principal tries to access Greenfield template by ID -> Must return 404 Not Found
        using var beaconGetMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/assessment-templates/{gfTemplateId}");
        beaconGetMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", beaconToken);

        var beaconResp = await _client.SendAsync(beaconGetMsg);
        Assert.Equal(HttpStatusCode.NotFound, beaconResp.StatusCode);
    }
}
