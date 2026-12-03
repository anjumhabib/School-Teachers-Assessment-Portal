using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using EduScope.Contracts.Auth;
using EduScope.Contracts.Common;
using EduScope.Contracts.TeacherForms;
using EduScope.Contracts.Templates;
using EduScope.Domain.Enums;
using EduScope.Web.Services;
using EduScope.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace EduScope.IntegrationTests;

[Collection(EduScopeTestCollection.Name)]
public class Phase4HotfixTests : IClassFixture<EduScopeApiTestFactory>
{
    private readonly HttpClient _client;

    public Phase4HotfixTests(EduScopeApiTestFactory factory)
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

    private async Task<string> GetPrincipalTokenAsync() => await GetTokenAsync("nadia@greenfield.edu.pk");
    private async Task<string> GetTeacherAyeshaTokenAsync() => await GetTokenAsync("ayesha@greenfield.edu.pk");

    [Fact]
    public void Bug405_NavigationService_IncludesTeacherForms_ForAuthorizedRoles()
    {
        var navService = new NavigationService();

        var rolesToTest = new[] { "Principal", "SeniorCoordinator", "Coordinator", "HOD", "SchoolAdmin" };

        foreach (var role in rolesToTest)
        {
            var user = new ClaimsPrincipal(new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
                new Claim(ClaimTypes.Role, role)
            }, "TestAuth"));

            var sections = navService.GetNavigationSections(user, "dashboard");
            var allItems = sections.SelectMany(s => s.Items).ToList();

            Assert.Contains(allItems, item => item.Title == "Teacher Forms" && item.Url == "/teacher-forms");
        }
    }

    [Fact]
    public async Task Bug401_TemplateUpdate_PersistsModifiedMetadata()
    {
        var token = await GetPrincipalTokenAsync();

        // 1. Create a draft template
        var createReq = new CreateTemplateRequest
        {
            Name = "Template Prior to Edit",
            Code = $"TMP-EDIT-{Guid.NewGuid().ToString("N")[..6]}",
            Category = "General Pedagogy",
            TargetType = AssessmentTargetType.Teacher,
            TemplateType = TemplateType.Assessment,
            Description = "Original description before update"
        };

        using var createMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessment-templates");
        createMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        createMsg.Content = JsonContent.Create(createReq);
        var createResp = await _client.SendAsync(createMsg);
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var created = (await createResp.Content.ReadFromJsonAsync<ApiResponse<AssessmentTemplateDto>>())!.Data!;

        // 2. Update the template metadata (BUG-401)
        var updateReq = new UpdateTemplateRequest
        {
            Name = "Template After Successful Edit",
            Category = "Advanced Pedagogy",
            TargetType = AssessmentTargetType.Teacher,
            TemplateType = TemplateType.Assessment,
            Description = "Updated description with new rubric guidelines",
            IsActive = true
        };

        using var updateMsg = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/assessment-templates/{created.Id}");
        updateMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        updateMsg.Content = JsonContent.Create(updateReq);
        var updateResp = await _client.SendAsync(updateMsg);
        Assert.Equal(HttpStatusCode.OK, updateResp.StatusCode);
        var updated = (await updateResp.Content.ReadFromJsonAsync<ApiResponse<AssessmentTemplateDto>>())!.Data!;

        Assert.Equal("Template After Successful Edit", updated.Name);
        Assert.Equal("Advanced Pedagogy", updated.Category);
        Assert.Equal("Updated description with new rubric guidelines", updated.Description);
    }

    [Fact]
    public async Task Bug402_CriterionUpdate_PersistsModifiedFields()
    {
        var token = await GetPrincipalTokenAsync();

        // Create template
        var createReq = new CreateTemplateRequest
        {
            Name = "Template For Criterion Edit",
            Code = $"TMP-CRIT-{Guid.NewGuid().ToString("N")[..6]}",
            Category = "Evaluation",
            TargetType = AssessmentTargetType.Teacher,
            TemplateType = TemplateType.Assessment
        };
        using var createMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessment-templates");
        createMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        createMsg.Content = JsonContent.Create(createReq);
        var created = (await (await _client.SendAsync(createMsg)).Content.ReadFromJsonAsync<ApiResponse<AssessmentTemplateDto>>())!.Data!;

        // Get draft version ID
        using var getVersMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/assessment-templates/{created.Id}/versions");
        getVersMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var vers = (await (await _client.SendAsync(getVersMsg)).Content.ReadFromJsonAsync<ApiResponse<List<TemplateVersionDto>>>())!.Data!;
        var versionId = vers.First().Id;

        // Add criterion
        var addCritReq = new CreateCriterionRequest
        {
            Code = "C1",
            Title = "Original Criterion Title",
            Description = "Original instructions",
            ResponseType = CriterionResponseType.Rating1To5,
            ScoringMode = CriterionScoringMode.Direct,
            MinScore = 1,
            MaxScore = 5,
            Weight = 1.0m,
            IsRequired = true
        };
        using var addMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-templates/{created.Id}/versions/{versionId}/criteria");
        addMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        addMsg.Content = JsonContent.Create(addCritReq);
        var addedCrit = (await (await _client.SendAsync(addMsg)).Content.ReadFromJsonAsync<ApiResponse<TemplateCriterionDto>>())!.Data!;

        // Update criterion (BUG-402)
        var updateCritReq = new UpdateCriterionRequest
        {
            Code = "C1.REV",
            Title = "Updated Criterion Title After Edit",
            Description = "Updated instructions for evaluator",
            ResponseType = CriterionResponseType.Rating1To5,
            ScoringMode = CriterionScoringMode.Direct,
            MinScore = 0,
            MaxScore = 10,
            Weight = 2.5m,
            IsRequired = true,
            AllowRemarks = true,
            RequireRemarks = true
        };
        using var updateCritMsg = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/assessment-templates/{created.Id}/versions/{versionId}/criteria/{addedCrit.Id}");
        updateCritMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        updateCritMsg.Content = JsonContent.Create(updateCritReq);
        var updateCritResp = await _client.SendAsync(updateCritMsg);
        Assert.Equal(HttpStatusCode.OK, updateCritResp.StatusCode);
        var updatedCrit = (await updateCritResp.Content.ReadFromJsonAsync<ApiResponse<TemplateCriterionDto>>())!.Data!;

        Assert.Equal("C1.REV", updatedCrit.Code);
        Assert.Equal("Updated Criterion Title After Edit", updatedCrit.Title);
        Assert.Equal(10, updatedCrit.MaxScore);
        Assert.Equal(2.5m, updatedCrit.Weight);
        Assert.True(updatedCrit.AllowRemarks);
        Assert.True(updatedCrit.RequireRemarks);
    }

    [Fact]
    public async Task Bug403_MoveCriterion_UpAndDown_PreservesSubtreeHierarchy_WithoutReparenting()
    {
        var token = await GetPrincipalTokenAsync();

        // 1. Create template
        var createReq = new CreateTemplateRequest
        {
            Name = "Template Hierarchy Reorder Test",
            Code = $"TMP-TREE-{Guid.NewGuid().ToString("N")[..6]}",
            Category = "Quality",
            TargetType = AssessmentTargetType.Teacher,
            TemplateType = TemplateType.Assessment
        };
        using var createMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessment-templates");
        createMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        createMsg.Content = JsonContent.Create(createReq);
        var created = (await (await _client.SendAsync(createMsg)).Content.ReadFromJsonAsync<ApiResponse<AssessmentTemplateDto>>())!.Data!;
        
        using var getVersMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/assessment-templates/{created.Id}/versions");
        getVersMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var vers = (await (await _client.SendAsync(getVersMsg)).Content.ReadFromJsonAsync<ApiResponse<List<TemplateVersionDto>>>())!.Data!;
        var versionId = vers.First().Id;

        // 2. Add Parent Category Node (Root Level)
        var rootReq = new CreateCriterionRequest
        {
            Code = "1.0",
            Title = "Domain 1: Planning",
            ResponseType = CriterionResponseType.RemarksOnly,
            ScoringMode = CriterionScoringMode.Derived,
            Weight = 1.0m
        };
        using var rootMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-templates/{created.Id}/versions/{versionId}/criteria");
        rootMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        rootMsg.Content = JsonContent.Create(rootReq);
        var rootNode = (await (await _client.SendAsync(rootMsg)).Content.ReadFromJsonAsync<ApiResponse<TemplateCriterionDto>>())!.Data!;

        // 3. Add Child 1.1 under 1.0
        var child1Req = new CreateCriterionRequest
        {
            ParentId = rootNode.Id,
            Code = "1.1",
            Title = "Learning Goals",
            ResponseType = CriterionResponseType.Rating1To5,
            ScoringMode = CriterionScoringMode.Direct,
            MaxScore = 5,
            Weight = 1.0m
        };
        using var child1Msg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-templates/{created.Id}/versions/{versionId}/criteria");
        child1Msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        child1Msg.Content = JsonContent.Create(child1Req);
        var child1 = (await (await _client.SendAsync(child1Msg)).Content.ReadFromJsonAsync<ApiResponse<TemplateCriterionDto>>())!.Data!;

        // 4. Add Child 1.2 under 1.0
        var child2Req = new CreateCriterionRequest
        {
            ParentId = rootNode.Id,
            Code = "1.2",
            Title = "Materials Prepared",
            ResponseType = CriterionResponseType.Rating1To5,
            ScoringMode = CriterionScoringMode.Direct,
            MaxScore = 5,
            Weight = 1.0m
        };
        using var child2Msg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-templates/{created.Id}/versions/{versionId}/criteria");
        child2Msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        child2Msg.Content = JsonContent.Create(child2Req);
        var child2 = (await (await _client.SendAsync(child2Msg)).Content.ReadFromJsonAsync<ApiResponse<TemplateCriterionDto>>())!.Data!;

        // 5. Move Child 1.2 UP (BUG-403 check)
        // BUG-403 previously cleared ParentId because NewParentId was null!
        var moveUpReq = new MoveCriterionRequest { Direction = "up" };
        using var moveUpMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/assessment-templates/{created.Id}/versions/{versionId}/criteria/{child2.Id}/move");
        moveUpMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        moveUpMsg.Content = JsonContent.Create(moveUpReq);
        var moveUpResp = await _client.SendAsync(moveUpMsg);
        Assert.Equal(HttpStatusCode.OK, moveUpResp.StatusCode);

        // 6. Inspect version hierarchy
        using var getVerMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/assessment-templates/{created.Id}/versions/{versionId}");
        getVerMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var version = (await (await _client.SendAsync(getVerMsg)).Content.ReadFromJsonAsync<ApiResponse<TemplateVersionDto>>())!.Data!;

        // There should STILL be only 1 root criterion (1.0), NOT 2 or 3!
        Assert.Single(version.Criteria);
        var rootAfterMove = version.Criteria[0];
        Assert.Equal(rootNode.Id, rootAfterMove.Id);
        Assert.Equal("1.0", rootAfterMove.Code);

        // Root 1.0 should STILL have both children!
        Assert.Equal(2, rootAfterMove.Children.Count);

        // Child 1.2 should now be first (index 0), Child 1.1 should now be second (index 1)
        Assert.Equal(child2.Id, rootAfterMove.Children[0].Id);
        Assert.Equal("1.2", rootAfterMove.Children[0].Code);
        Assert.Equal(rootNode.Id, rootAfterMove.Children[0].ParentId);

        Assert.Equal(child1.Id, rootAfterMove.Children[1].Id);
        Assert.Equal("1.1", rootAfterMove.Children[1].Code);
        Assert.Equal(rootNode.Id, rootAfterMove.Children[1].ParentId);
    }

    [Fact]
    public async Task Bug404_PreviewCalculateScore_ReturnsCalculatedPercentage()
    {
        var token = await GetPrincipalTokenAsync();

        // Fetch TMP-101
        using var listMsg = new HttpRequestMessage(HttpMethod.Get, "/api/v1/assessment-templates");
        listMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var templates = (await (await _client.SendAsync(listMsg)).Content.ReadFromJsonAsync<ApiResponse<List<AssessmentTemplateDto>>>())!.Data!;
        var tmp101 = templates.First(t => t.Code == "TMP-101");

        // Fetch version details to get criteria IDs
        using var verMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/assessment-templates/{tmp101.Id}/versions/{tmp101.CurrentPublishedVersionId}");
        verMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var ver = (await (await _client.SendAsync(verMsg)).Content.ReadFromJsonAsync<ApiResponse<TemplateVersionDto>>())!.Data!;

        // Flatten criteria to find direct scoring criteria
        var allCriteria = FlattenCriteria(ver.Criteria);
        var directCrit = allCriteria.Where(c => c.ScoringMode == CriterionScoringMode.Direct).ToList();
        Assert.NotEmpty(directCrit);

        var calcReq = new ScoreCalculationPreviewRequest
        {
            TemplateVersionId = ver.Id,
            Responses = directCrit.Select(c => new CriterionResponseSample
            {
                CriterionId = c.Id,
                NumericScore = c.MaxScore // Full marks
            }).ToList()
        };

        using var calcMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/assessment-templates/preview-calculate");
        calcMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        calcMsg.Content = JsonContent.Create(calcReq);

        var calcResp = await _client.SendAsync(calcMsg);
        Assert.Equal(HttpStatusCode.OK, calcResp.StatusCode);
        var result = (await calcResp.Content.ReadFromJsonAsync<ApiResponse<ScoreCalculationPreviewResponse>>())!.Data!;

        Assert.NotNull(result);
        Assert.True(result.NormalizedPercentage >= 90m, $"Expected >= 90% when full marks given, got {result.NormalizedPercentage}");
        Assert.True(result.RawScoreEarned > 0);
    }

    [Fact]
    public async Task Bug406_TeacherForm_AssignWithGradeSectionAndSubject_PersistsCorrectMetadata()
    {
        var token = await GetPrincipalTokenAsync();
        var ayeshaToken = await GetTeacherAyeshaTokenAsync();

        // 1. Get published form template
        using var listMsg = new HttpRequestMessage(HttpMethod.Get, "/api/v1/assessment-templates");
        listMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var templates = (await (await _client.SendAsync(listMsg)).Content.ReadFromJsonAsync<ApiResponse<List<AssessmentTemplateDto>>>())!.Data!;
        var sylTemplate = templates.First(t => t.Code == "TMP-103");

        // 2. Get sections and subjects
        using var secMsg = new HttpRequestMessage(HttpMethod.Get, "/api/v1/academic/sections");
        secMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var sections = (await (await _client.SendAsync(secMsg)).Content.ReadFromJsonAsync<ApiResponse<List<EduScope.Contracts.Academic.ClassSectionDto>>>())!.Data!;
        var section = sections.FirstOrDefault();

        using var subMsg = new HttpRequestMessage(HttpMethod.Get, "/api/v1/academic/subjects");
        subMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var subjects = (await (await _client.SendAsync(subMsg)).Content.ReadFromJsonAsync<ApiResponse<List<EduScope.Contracts.Academic.SubjectDto>>>())!.Data!;
        var subject = subjects.FirstOrDefault();

        // 3. Get Ayesha's user ID
        using var ayeshaFormsMsg = new HttpRequestMessage(HttpMethod.Get, "/api/v1/teacher-forms");
        ayeshaFormsMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ayeshaToken);
        var ayeshaForms = (await (await _client.SendAsync(ayeshaFormsMsg)).Content.ReadFromJsonAsync<ApiResponse<List<TeacherFormDto>>>())!.Data!;
        var ayeshaUserId = ayeshaForms.First().TeacherUserId;

        // 4. Assign form with Section & Subject
        var assignReq = new AssignTeacherFormRequest
        {
            TemplateId = sylTemplate.Id,
            TeacherUserId = ayeshaUserId,
            ClassSectionId = section?.Id,
            SubjectId = subject?.Id,
            Title = "Mathematics Progress Checklist Week 16",
            ReportingPeriod = "Week 16 (Nov 2026)",
            DueDate = DateTime.UtcNow.AddDays(5),
            InitialRemarks = "Assigned for weekly curriculum tracking"
        };

        using var assignMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/teacher-forms/assign");
        assignMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        assignMsg.Content = JsonContent.Create(assignReq);
        var assignResp = await _client.SendAsync(assignMsg);
        Assert.Equal(HttpStatusCode.Created, assignResp.StatusCode);
        var form = (await assignResp.Content.ReadFromJsonAsync<ApiResponse<TeacherFormDto>>())!.Data!;

        Assert.Equal("Mathematics Progress Checklist Week 16", form.Title);
        Assert.Equal(ayeshaUserId, form.TeacherUserId);
        Assert.Equal("Draft", form.Status);

        if (section != null)
        {
            Assert.Equal(section.Id, form.ClassSectionId);
            Assert.False(string.IsNullOrWhiteSpace(form.GradeName));
        }

        if (subject != null)
        {
            Assert.Equal(subject.Id, form.SubjectId);
            Assert.Equal(subject.Name, form.SubjectName);
        }
    }

    [Fact]
    public async Task Bug407_Bug408_Bug409_TeacherForm_CompleteLifecycle_Draft_Submit_And_Review()
    {
        var principalToken = await GetPrincipalTokenAsync();
        var ayeshaToken = await GetTeacherAyeshaTokenAsync();

        // 1. Get TMP-103
        using var listMsg = new HttpRequestMessage(HttpMethod.Get, "/api/v1/assessment-templates");
        listMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var templates = (await (await _client.SendAsync(listMsg)).Content.ReadFromJsonAsync<ApiResponse<List<AssessmentTemplateDto>>>())!.Data!;
        var sylTemplate = templates.First(t => t.Code == "TMP-103");

        // 2. Get Ayesha's user ID
        using var ayeshaFormsMsg = new HttpRequestMessage(HttpMethod.Get, "/api/v1/teacher-forms");
        ayeshaFormsMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ayeshaToken);
        var ayeshaForms = (await (await _client.SendAsync(ayeshaFormsMsg)).Content.ReadFromJsonAsync<ApiResponse<List<TeacherFormDto>>>())!.Data!;
        var ayeshaUserId = ayeshaForms.First().TeacherUserId;

        // 3. Assign new form to Ayesha
        var assignReq = new AssignTeacherFormRequest
        {
            TemplateId = sylTemplate.Id,
            TeacherUserId = ayeshaUserId,
            Title = "Week 18 Syllabus Tracking Report",
            ReportingPeriod = "Week 18 (Nov 2026)",
            DueDate = DateTime.UtcNow.AddDays(7),
            InitialRemarks = "Please complete by Friday"
        };
        using var assignMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/teacher-forms/assign");
        assignMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        assignMsg.Content = JsonContent.Create(assignReq);
        var assignedForm = (await (await _client.SendAsync(assignMsg)).Content.ReadFromJsonAsync<ApiResponse<TeacherFormDto>>())!.Data!;

        // 4. Ayesha saves draft (BUG-407)
        var draftReq = new SaveTeacherFormDraftRequest
        {
            CoveragePercentage = 82.5m,
            GeneralRemarks = "Algebra unit 3 completed on schedule; practice worksheets given.",
            Responses = assignedForm.Responses.Select(r => new TeacherFormResponseItem
            {
                CriterionId = r.CriterionId,
                StringValue = "Completed",
                Remarks = "No delays noted"
            }).ToList()
        };

        using var draftMsg = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/teacher-forms/{assignedForm.Id}/draft");
        draftMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ayeshaToken);
        draftMsg.Content = JsonContent.Create(draftReq);
        var draftResp = await _client.SendAsync(draftMsg);
        Assert.Equal(HttpStatusCode.OK, draftResp.StatusCode);
        var draftSaved = (await draftResp.Content.ReadFromJsonAsync<ApiResponse<TeacherFormDto>>())!.Data!;

        Assert.Equal(82.5m, draftSaved.CoveragePercentage);
        Assert.Equal("Algebra unit 3 completed on schedule; practice worksheets given.", draftSaved.Remarks);
        Assert.Equal("Draft", draftSaved.Status);

        // Verify draft was genuinely persisted in DB by refetching
        using var fetchDraftMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/teacher-forms/{assignedForm.Id}");
        fetchDraftMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ayeshaToken);
        var fetchedDraft = (await (await _client.SendAsync(fetchDraftMsg)).Content.ReadFromJsonAsync<ApiResponse<TeacherFormDto>>())!.Data!;
        Assert.Equal(82.5m, fetchedDraft.CoveragePercentage);
        Assert.Equal("Algebra unit 3 completed on schedule; practice worksheets given.", fetchedDraft.Remarks);

        // 5. Ayesha submits form (BUG-408)
        var submitReq = new SubmitTeacherFormRequest
        {
            CoveragePercentage = 85.0m,
            GeneralRemarks = "Finalized syllabus report for Week 18 - all goals achieved.",
            Responses = draftReq.Responses
        };

        using var submitMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/teacher-forms/{assignedForm.Id}/submit");
        submitMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ayeshaToken);
        submitMsg.Content = JsonContent.Create(submitReq);
        var submitResp = await _client.SendAsync(submitMsg);
        Assert.Equal(HttpStatusCode.OK, submitResp.StatusCode);
        var submittedForm = (await submitResp.Content.ReadFromJsonAsync<ApiResponse<TeacherFormDto>>())!.Data!;

        Assert.Equal("Submitted", submittedForm.Status);
        Assert.NotNull(submittedForm.SubmittedAtUtc);
        Assert.Equal(85.0m, submittedForm.CoveragePercentage);

        // 6. Supervisor reviews form (BUG-409)
        using var reviewMsg = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/teacher-forms/{assignedForm.Id}/review");
        reviewMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        reviewMsg.Content = JsonContent.Create("Great work on completing Algebra unit 3 on time. Approved.");
        var reviewResp = await _client.SendAsync(reviewMsg);
        Assert.Equal(HttpStatusCode.OK, reviewResp.StatusCode);
        var reviewedForm = (await reviewResp.Content.ReadFromJsonAsync<ApiResponse<TeacherFormDto>>())!.Data!;

        Assert.Equal("Reviewed", reviewedForm.Status);
        Assert.NotNull(reviewedForm.ReviewedAtUtc);

        // Verify that submitted / reviewed form appears in the submitted queries
        using var submittedListMsg = new HttpRequestMessage(HttpMethod.Get, "/api/v1/teacher-forms");
        submittedListMsg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
        var listResp = await _client.SendAsync(submittedListMsg);
        var listBody = await listResp.Content.ReadAsStringAsync();
        Assert.True(listResp.StatusCode == HttpStatusCode.OK, $"GetTeacherForms failed with {listResp.StatusCode}: {listBody}");
        var allFormsResp = await listResp.Content.ReadFromJsonAsync<ApiResponse<List<TeacherFormDto>>>();
        var allForms = allFormsResp?.Data;
        Assert.NotNull(allForms);
        Assert.Contains(allForms, f => f.Id == assignedForm.Id && f.Status == "Reviewed");
    }

    private static List<TemplateCriterionDto> FlattenCriteria(IReadOnlyList<TemplateCriterionDto> rootList)
    {
        var result = new List<TemplateCriterionDto>();
        foreach (var c in rootList)
        {
            result.Add(c);
            if (c.Children.Count > 0)
            {
                result.AddRange(FlattenCriteria(c.Children));
            }
        }
        return result;
    }
}
