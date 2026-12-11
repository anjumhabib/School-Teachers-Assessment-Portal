using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using EduScope.Application.Common.Helpers;
using EduScope.Contracts.Auth;
using EduScope.Contracts.Common;
using EduScope.Contracts.Students;
using EduScope.Contracts.Tasks;
using EduScope.Contracts.Templates;
using EduScope.Contracts.Tenancy;
using EduScope.Domain.Enums;
using EduScope.IntegrationTests.Infrastructure;
using Xunit;

namespace EduScope.IntegrationTests;

[Collection(EduScopeTestCollection.Name)]
public class PrintDebt01To04IntegrationTests : IClassFixture<EduScopeApiTestFactory>
{
    private readonly EduScopeApiTestFactory _factory;
    private readonly HttpClient _client;

    public PrintDebt01To04IntegrationTests(EduScopeApiTestFactory factory)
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

    [Fact]
    public async Task PrintDebt01_FourStudentMixedStatusBatch_PreservesIdentityStatusNumericZeroAndNaReason()
    {
        var principalToken = await GetTokenAsync("nadia@greenfield.edu.pk");
        var srCoordToken = await GetTokenAsync("farah@greenfield.edu.pk");
        var coordToken = await GetTokenAsync("sana@greenfield.edu.pk");
        var teacherToken = await GetTokenAsync("ayesha@greenfield.edu.pk");
        var beaconCoordToken = await GetTokenAsync("coordinator@beacon.edu.pk");

        var schools = await SendGetAsync<List<SchoolDto>>("/api/v1/schools", principalToken);
        var school = schools.First();
        var branch = school.Branches.First();
        var staff = await SendGetAsync<List<EduScope.Contracts.Staff.StaffDto>>("/api/v1/staff", principalToken);
        var sana = staff.First(s => s.Email.Equals("sana@greenfield.edu.pk", StringComparison.OrdinalIgnoreCase));

        var sessions = await SendGetAsync<List<EduScope.Contracts.Academic.AcademicSessionDto>>("/api/v1/academic/sessions", principalToken);
        var currentSession = sessions.First(s => s.IsCurrent);
        var grades = await SendGetAsync<List<EduScope.Contracts.Academic.GradeClassDto>>("/api/v1/academic/grades", principalToken);
        var grade = grades.First();
        var subjects = await SendGetAsync<List<EduScope.Contracts.Academic.SubjectDto>>("/api/v1/academic/subjects", principalToken);
        var subject = subjects.First();

        // Create section with 4 students
        var secResp = await SendPostAsync("/api/v1/academic/sections", principalToken, new
        {
            gradeClassId = grade.Id,
            sectionName = $"PrintSec-{Guid.NewGuid().ToString("N")[..4]}",
            capacity = 30,
            roomNumber = "P-101"
        });
        secResp.EnsureSuccessStatusCode();
        var section = (await secResp.Content.ReadFromJsonAsync<ApiResponse<EduScope.Contracts.Academic.ClassSectionDto>>())!.Data!;

        var names = new[] { ("Print Alpha", "PR-01"), ("Print Beta", "PR-02"), ("Print Gamma", "PR-03"), ("Print Delta", "PR-04") };
        foreach (var (fullName, roll) in names)
        {
            var stResp = await SendPostAsync("/api/v1/students", principalToken, new CreateStudentRequest
            {
                SchoolId = school.Id,
                BranchId = branch.Id,
                FullName = fullName,
                RollNumber = roll,
                Gender = "Female",
                GuardianName = "Guardian",
                GuardianPhone = "0300-1111111",
                AcademicSessionId = currentSession.Id,
                ClassSectionId = section.Id
            });
            stResp.EnsureSuccessStatusCode();
        }

        // Create student template
        var tplResp = await SendPostAsync("/api/v1/assessment-templates", principalToken, new CreateTemplateRequest
        {
            Code = $"PRT-{Guid.NewGuid().ToString("N")[..5].ToUpper()}",
            Name = "Print Debt Integration Rubric",
            Category = "Student",
            TargetType = AssessmentTargetType.Student,
            TemplateType = TemplateType.Assessment
        });
        tplResp.EnsureSuccessStatusCode();
        var tpl = (await tplResp.Content.ReadFromJsonAsync<ApiResponse<AssessmentTemplateDto>>())!.Data!;
        var verId = (await SendGetAsync<List<TemplateVersionDto>>($"/api/v1/assessment-templates/{tpl.Id}/versions", principalToken)).First().Id;

        var cNumResp = await SendPostAsync($"/api/v1/assessment-templates/{tpl.Id}/versions/{verId}/criteria", principalToken, new CreateCriterionRequest
        {
            Code = "NUM-1",
            Title = "Numeric Marks",
            ResponseType = CriterionResponseType.NumericMarks,
            ScoringMode = CriterionScoringMode.Direct,
            MinScore = 0,
            MaxScore = 10,
            Weight = 1,
            IsRequired = true,
            AllowNotApplicable = true,
            AllowRemarks = true,
            DisplayOrder = 1
        });
        cNumResp.EnsureSuccessStatusCode();
        var cNum = (await cNumResp.Content.ReadFromJsonAsync<ApiResponse<TemplateCriterionDto>>())!.Data!;
        (await SendPostAsync($"/api/v1/assessment-templates/{tpl.Id}/versions/{verId}/publish", principalToken, new { })).EnsureSuccessStatusCode();

        var today = SchoolDateTimeHelper.GetLocalToday(branch.TimeZoneId);
        var planResp = await SendPostAsync("/api/v1/assessment-assignments", principalToken, new CreateAssignmentPlanRequest
        {
            Title = "Print Debt 4-Student Batch",
            TemplateId = tpl.Id,
            SchoolId = school.Id,
            BranchId = branch.Id,
            AcademicSessionId = currentSession.Id,
            AssigneeUserId = sana.UserId,
            TargetType = "Student",
            GradeClassId = grade.Id,
            ClassSectionId = section.Id,
            SubjectId = subject.Id,
            ExecutionMode = "PerStudent",
            Frequency = "OneTime",
            StartDate = today,
            GenerateImmediateOccurrence = true
        });
        planResp.EnsureSuccessStatusCode();
        var plan = (await planResp.Content.ReadFromJsonAsync<ApiResponse<AssignmentPlanDto>>())!.Data!;

        var tasks = await SendGetAsync<List<TaskDto>>("/api/v1/tasks/my", coordToken);
        var batchTask = tasks.First(t => t.AssignmentPlanId == plan.Id);
        var detail = await SendGetAsync<TaskDetailDto>($"/api/v1/tasks/{batchTask.Id}/details", coordToken);
        Assert.Equal(4, detail.AssessmentInstances.Count);

        var alpha = detail.AssessmentInstances.First(i => i.TargetDisplayName.Contains("Alpha"));
        var beta = detail.AssessmentInstances.First(i => i.TargetDisplayName.Contains("Beta"));
        var gamma = detail.AssessmentInstances.First(i => i.TargetDisplayName.Contains("Gamma"));
        var delta = detail.AssessmentInstances.First(i => i.TargetDisplayName.Contains("Delta"));

        // Alpha -> Approved (10/10)
        (await SendPostAsync($"/api/v1/assessments/{alpha.Id}/submit", coordToken, new SubmitAssessmentRequest
        {
            EvaluatorRemarks = "Alpha Approved Remarks",
            Responses = new() { new SaveResponseInput { CriterionId = cNum.Id, NumericScore = 10m, StringValue = "10", Remarks = "Alpha Note" } }
        })).EnsureSuccessStatusCode();
        (await SendPostAsync($"/api/v1/assessment-reviews/{alpha.Id}/approve", principalToken, new ApproveAssessmentRequest { Remarks = "Approved by Principal" })).EnsureSuccessStatusCode();

        // Beta -> Submitted (numeric 0)
        (await SendPostAsync($"/api/v1/assessments/{beta.Id}/submit", coordToken, new SubmitAssessmentRequest
        {
            EvaluatorRemarks = "Beta Submitted Zero",
            Responses = new() { new SaveResponseInput { CriterionId = cNum.Id, NumericScore = 0m, StringValue = "0", Remarks = "Beta Zero Note" } }
        })).EnsureSuccessStatusCode();

        // Gamma -> Returned (N/A with reason)
        (await SendPostAsync($"/api/v1/assessments/{gamma.Id}/submit", coordToken, new SubmitAssessmentRequest
        {
            EvaluatorRemarks = "Gamma Returned",
            Responses = new() { new SaveResponseInput { CriterionId = cNum.Id, IsNotApplicable = true, NotApplicableReason = "Student absent for practical" } }
        })).EnsureSuccessStatusCode();
        (await SendPostAsync($"/api/v1/assessment-reviews/{gamma.Id}/return", srCoordToken, new ReturnAssessmentRequest { ReturnReason = "Verify absence documentation" })).EnsureSuccessStatusCode();

        // Delta -> Draft (null score)

        // Verify per-instance identity, status, session, numeric 0, N/A reason
        var refreshed = await SendGetAsync<TaskDetailDto>($"/api/v1/tasks/{batchTask.Id}/details?instanceId={beta.Id}", coordToken);
        var rAlpha = refreshed.AssessmentInstances.First(i => i.Id == alpha.Id);
        var rBeta = refreshed.AssessmentInstances.First(i => i.Id == beta.Id);
        var rGamma = refreshed.AssessmentInstances.First(i => i.Id == gamma.Id);
        var rDelta = refreshed.AssessmentInstances.First(i => i.Id == delta.Id);

        Assert.Equal("Approved", rAlpha.Status);
        Assert.Equal("Print Alpha", rAlpha.StudentFullName);
        Assert.Equal("PR-01", rAlpha.StudentRollNumber);
        Assert.Equal(currentSession.Name, rAlpha.AcademicSessionName);
        Assert.Equal(100m, rAlpha.NormalizedPercentage);
        Assert.Equal("Nadia Siddiqui", rAlpha.ApprovedByName);

        Assert.Equal("Submitted", rBeta.Status);
        Assert.Equal("Print Beta", rBeta.StudentFullName);
        Assert.Equal("PR-02", rBeta.StudentRollNumber);
        Assert.Equal(0m, rBeta.NormalizedPercentage);
        Assert.Equal(0m, rBeta.Responses.Single().NumericScore);

        Assert.Equal("Returned", rGamma.Status);
        Assert.Equal("Print Gamma", rGamma.StudentFullName);
        Assert.True(rGamma.Responses.Single().IsNotApplicable);
        Assert.Equal("Student absent for practical", rGamma.Responses.Single().NotApplicableReason);
        Assert.Equal("Verify absence documentation", rGamma.ReturnReason);

        Assert.Equal("Draft", rDelta.Status);
        Assert.Null(rDelta.NormalizedPercentage);

        // Cross-tenant & teacher confidentiality denial
        using var beaconReq = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/tasks/{batchTask.Id}/details");
        beaconReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", beaconCoordToken);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.SendAsync(beaconReq)).StatusCode);

        using var teacherReq = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/tasks/{batchTask.Id}/details");
        teacherReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", teacherToken);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.SendAsync(teacherReq)).StatusCode);

        // Forged or cross-occurrence instanceId must return 404 NotFound (never fall back to another student)
        using var forgedInstReq = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/tasks/{batchTask.Id}/details?instanceId={Guid.NewGuid()}");
        forgedInstReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", coordToken);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.SendAsync(forgedInstReq)).StatusCode);
    }

    [Fact]
    public async Task PrintDebt_TwoTierTeacherObservation_EnforcesReleasePrivacyAndHistoryAttribution()
    {
        var principalToken = await GetTokenAsync("nadia@greenfield.edu.pk");
        var srCoordToken = await GetTokenAsync("farah@greenfield.edu.pk");
        var coordToken = await GetTokenAsync("sana@greenfield.edu.pk");
        var teacherToken = await GetTokenAsync("hina@greenfield.edu.pk");
        var beaconPrincipalToken = await GetTokenAsync("principal@beacon.edu.pk");

        var schools = await SendGetAsync<List<SchoolDto>>("/api/v1/schools", principalToken);
        var school = schools.First();
        var branch = school.Branches.First();
        var staff = await SendGetAsync<List<EduScope.Contracts.Staff.StaffDto>>("/api/v1/staff", principalToken);
        var sana = staff.First(s => s.Email.Equals("sana@greenfield.edu.pk", StringComparison.OrdinalIgnoreCase));
        var targetTeacher = staff.First(s => s.Email.Equals("hina@greenfield.edu.pk", StringComparison.OrdinalIgnoreCase));

        // Configure TwoTier + ManualRelease for this test, then restore defaults
        var origAppMode = school.ApprovalMode;
        var origRelMode = school.ObservationReleaseMode;
        (await _client.SendAsync(new HttpRequestMessage(HttpMethod.Put, $"/api/v1/schools/{school.Id}/approval-policy")
        {
            Headers = { Authorization = new AuthenticationHeaderValue("Bearer", principalToken) },
            Content = JsonContent.Create(new { approvalMode = "TwoTier" })
        })).EnsureSuccessStatusCode();
        (await _client.SendAsync(new HttpRequestMessage(HttpMethod.Put, $"/api/v1/schools/{school.Id}/release-policy")
        {
            Headers = { Authorization = new AuthenticationHeaderValue("Bearer", principalToken) },
            Content = JsonContent.Create(new { observationReleaseMode = "ManualRelease" })
        })).EnsureSuccessStatusCode();

        try
        {
            var tplResp = await SendPostAsync("/api/v1/assessment-templates", principalToken, new CreateTemplateRequest
            {
                Code = $"PRTT-{Guid.NewGuid().ToString("N")[..5].ToUpper()}",
                Name = "Print Debt Teacher Observation Rubric",
                Category = "Teacher",
                TargetType = AssessmentTargetType.Teacher,
                TemplateType = TemplateType.Assessment
            });
            tplResp.EnsureSuccessStatusCode();
            var teacherTpl = (await tplResp.Content.ReadFromJsonAsync<ApiResponse<AssessmentTemplateDto>>())!.Data!;
            var verId = (await SendGetAsync<List<TemplateVersionDto>>($"/api/v1/assessment-templates/{teacherTpl.Id}/versions", principalToken)).First().Id;
            (await SendPostAsync($"/api/v1/assessment-templates/{teacherTpl.Id}/versions/{verId}/criteria", principalToken, new CreateCriterionRequest
            {
                Code = "OBS-1",
                Title = "Instructional Clarity",
                ResponseType = CriterionResponseType.Rating1To5,
                ScoringMode = CriterionScoringMode.Direct,
                MinScore = 1,
                MaxScore = 5,
                Weight = 1,
                IsRequired = true,
                AllowRemarks = true,
                DisplayOrder = 1
            })).EnsureSuccessStatusCode();
            (await SendPostAsync($"/api/v1/assessment-templates/{teacherTpl.Id}/versions/{verId}/publish", principalToken, new { })).EnsureSuccessStatusCode();

            var today = SchoolDateTimeHelper.GetLocalToday(branch.TimeZoneId);
            var planResp = await SendPostAsync("/api/v1/assessment-assignments", principalToken, new CreateAssignmentPlanRequest
            {
                Title = "Print Debt Unreleased Teacher Obs",
                TemplateId = teacherTpl.Id,
                SchoolId = school.Id,
                BranchId = branch.Id,
                AssigneeUserId = sana.UserId,
                TargetType = "Teacher",
                TargetTeacherUserId = targetTeacher.UserId,
                ExecutionMode = "SingleTarget",
                Frequency = "OneTime",
                StartDate = today,
                GenerateImmediateOccurrence = true
            });
            planResp.EnsureSuccessStatusCode();
            var plan = (await planResp.Content.ReadFromJsonAsync<ApiResponse<AssignmentPlanDto>>())!.Data!;

            var tasks = await SendGetAsync<List<TaskDto>>("/api/v1/tasks/my", coordToken);
            var tTask = tasks.First(t => t.AssignmentPlanId == plan.Id);
            var tDetail = await SendGetAsync<TaskDetailDto>($"/api/v1/tasks/{tTask.Id}/details", coordToken);
            var inst = tDetail.AssessmentInstances.Single();

            var criteria = FlattenAnswerable(tDetail.CriteriaTree);
            var submitInputs = criteria.Select(c => new SaveResponseInput
            {
                CriterionId = c.CriterionId!.Value,
                NumericScore = c.ResponseType == "YesNo" ? 1m : 4m,
                StringValue = c.ResponseType == "YesNo" ? "Yes" : "4",
                Remarks = "Teacher obs note"
            }).ToList();

            (await SendPostAsync($"/api/v1/assessments/{inst.Id}/submit", coordToken, new SubmitAssessmentRequest
            {
                EvaluatorRemarks = "Confidential teacher observation remarks",
                Responses = submitInputs
            })).EnsureSuccessStatusCode();

            // Tier 1 approval -> UnderReview (Tier 2 pending)
            (await SendPostAsync($"/api/v1/assessment-reviews/{inst.Id}/approve", srCoordToken, new ApproveAssessmentRequest
            {
                Remarks = "Tier 1 endorsed"
            })).EnsureSuccessStatusCode();

            var underRev = await SendGetAsync<TaskDetailDto>($"/api/v1/tasks/{tTask.Id}/details?instanceId={inst.Id}", principalToken);
            Assert.Equal("UnderReview", underRev.AssessmentInstances.Single().Status);
            Assert.Equal(2, underRev.AssessmentInstances.Single().CurrentApprovalTier);

            // Tier 2 final approval -> Approved, still IsReleased = false (ManualRelease)
            (await SendPostAsync($"/api/v1/assessment-reviews/{inst.Id}/approve", principalToken, new ApproveAssessmentRequest
            {
                Remarks = "Tier 2 final approval"
            })).EnsureSuccessStatusCode();

            var supDetail = await SendGetAsync<TaskDetailDto>($"/api/v1/tasks/{tTask.Id}/details?instanceId={inst.Id}", principalToken);
            var supInst = supDetail.AssessmentInstances.Single();
            Assert.Equal("Approved", supInst.Status);
            Assert.False(supInst.IsReleased);
            Assert.Equal(2, supInst.ApprovalHistory.Count);

            // Unreleased observation MUST be denied to Target Teacher
            using var unrelObsReq = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/observations/{inst.Id}");
            unrelObsReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", teacherToken);
            Assert.Equal(HttpStatusCode.NotFound, (await _client.SendAsync(unrelObsReq)).StatusCode);

            using var unrelTaskReq = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/tasks/{tTask.Id}/details");
            unrelTaskReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", teacherToken);
            Assert.Equal(HttpStatusCode.NotFound, (await _client.SendAsync(unrelTaskReq)).StatusCode);

            // Cross-tenant supervisor denied
            using var beaconObsReq = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/observations/{inst.Id}");
            beaconObsReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", beaconPrincipalToken);
            Assert.Equal(HttpStatusCode.NotFound, (await _client.SendAsync(beaconObsReq)).StatusCode);

            // Release to teacher -> teacher can now view /api/v1/observations/{inst.Id}, without supervisor approval history
            (await SendPostAsync($"/api/v1/observations/{inst.Id}/release", principalToken, new { })).EnsureSuccessStatusCode();
            var relObs = await SendGetAsync<EduScope.Contracts.Observations.ObservationDetailDto>($"/api/v1/observations/{inst.Id}", teacherToken);
            Assert.True(relObs.IsReleased);
            Assert.Equal(targetTeacher.FullName, relObs.TeacherName);
            Assert.Empty(relObs.ApprovalHistory);
        }
        finally
        {
            await _client.SendAsync(new HttpRequestMessage(HttpMethod.Put, $"/api/v1/schools/{school.Id}/approval-policy")
            {
                Headers = { Authorization = new AuthenticationHeaderValue("Bearer", principalToken) },
                Content = JsonContent.Create(new { approvalMode = origAppMode })
            });
            await _client.SendAsync(new HttpRequestMessage(HttpMethod.Put, $"/api/v1/schools/{school.Id}/release-policy")
            {
                Headers = { Authorization = new AuthenticationHeaderValue("Bearer", principalToken) },
                Content = JsonContent.Create(new { observationReleaseMode = origRelMode })
            });
        }
    }

    [Fact]
    public async Task TeacherObservation_AlternateRoutes_HideInternalApprovalHistory_WhilePreservingSupervisorAndStudentHistory()
    {
        var principalToken = await GetTokenAsync("nadia@greenfield.edu.pk");
        var srCoordToken = await GetTokenAsync("farah@greenfield.edu.pk");
        var coordToken = await GetTokenAsync("sana@greenfield.edu.pk");
        var targetTeacherToken = await GetTokenAsync("hina@greenfield.edu.pk");
        var otherTeacherToken = await GetTokenAsync("ayesha@greenfield.edu.pk");
        var beaconPrincipalToken = await GetTokenAsync("principal@beacon.edu.pk");

        var schools = await SendGetAsync<List<SchoolDto>>("/api/v1/schools", principalToken);
        var school = schools.First();
        var branch = school.Branches.First();
        var staff = await SendGetAsync<List<EduScope.Contracts.Staff.StaffDto>>("/api/v1/staff", principalToken);
        var sana = staff.First(s => s.Email.Equals("sana@greenfield.edu.pk", StringComparison.OrdinalIgnoreCase));
        var targetTeacher = staff.First(s => s.Email.Equals("hina@greenfield.edu.pk", StringComparison.OrdinalIgnoreCase));

        var templates = await SendGetAsync<List<AssessmentTemplateDto>>("/api/v1/assessment-templates", principalToken);
        var teacherTmpl = templates.First(t => t.TargetType == AssessmentTargetType.Teacher);

        var origAppMode = school.ApprovalMode;
        var origRelMode = school.ObservationReleaseMode;

        const string restrictedReturnMarker = "RESTRICTED_RETURN_MARKER_8472";
        const string restrictedTier1Marker = "RESTRICTED_TIER1_MARKER_9381";
        const string visibleEvaluatorFeedback = "Visible evaluator feedback for Hina";
        const string visibleFinalFeedback = "Teacher-facing final praise 1029";

        try
        {
            await _client.SendAsync(new HttpRequestMessage(HttpMethod.Put, $"/api/v1/schools/{school.Id}/approval-policy")
            {
                Headers = { Authorization = new AuthenticationHeaderValue("Bearer", principalToken) },
                Content = JsonContent.Create(new { approvalMode = "TwoTier" })
            });
            await _client.SendAsync(new HttpRequestMessage(HttpMethod.Put, $"/api/v1/schools/{school.Id}/release-policy")
            {
                Headers = { Authorization = new AuthenticationHeaderValue("Bearer", principalToken) },
                Content = JsonContent.Create(new { observationReleaseMode = "ManualRelease" })
            });

            var today = SchoolDateTimeHelper.GetLocalToday(branch.TimeZoneId);
            var planResp = await SendPostAsync("/api/v1/assessment-assignments", principalToken, new CreateAssignmentPlanRequest
            {
                Title = "Hotfix Privacy Obs " + Guid.NewGuid().ToString("N")[..6],
                TemplateId = teacherTmpl.Id,
                SchoolId = school.Id,
                BranchId = branch.Id,
                AssigneeUserId = sana.UserId,
                TargetType = "Teacher",
                TargetTeacherUserId = targetTeacher.UserId,
                ExecutionMode = "SingleTarget",
                Frequency = "OneTime",
                StartDate = today,
                GenerateImmediateOccurrence = true
            });
            planResp.EnsureSuccessStatusCode();
            var plan = (await planResp.Content.ReadFromJsonAsync<ApiResponse<AssignmentPlanDto>>())!.Data!;

            var tasks = await SendGetAsync<List<TaskDto>>("/api/v1/tasks/my", coordToken);
            var tTask = tasks.First(t => t.AssignmentPlanId == plan.Id);
            var tDetail = await SendGetAsync<TaskDetailDto>($"/api/v1/tasks/{tTask.Id}/details", coordToken);
            var inst = tDetail.AssessmentInstances.Single();

            var criteria = FlattenAnswerable(tDetail.CriteriaTree);
            var submitInputs = criteria.Select(c => new SaveResponseInput
            {
                CriterionId = c.CriterionId!.Value,
                NumericScore = c.ResponseType == "YesNo" ? 1m : 4m,
                StringValue = c.ResponseType == "YesNo" ? "Yes" : "4",
                Remarks = "Observation evidence note"
            }).ToList();

            (await SendPostAsync($"/api/v1/assessments/{inst.Id}/submit", coordToken, new SubmitAssessmentRequest
            {
                EvaluatorRemarks = visibleEvaluatorFeedback,
                Responses = submitInputs
            })).EnsureSuccessStatusCode();

            // Tier 1 Return with distinctive restricted marker
            (await SendPostAsync($"/api/v1/assessment-reviews/{inst.Id}/return", srCoordToken, new ReturnAssessmentRequest
            {
                ReturnReason = restrictedReturnMarker
            })).EnsureSuccessStatusCode();

            // Resubmit
            (await SendPostAsync($"/api/v1/assessments/{inst.Id}/submit", coordToken, new SubmitAssessmentRequest
            {
                EvaluatorRemarks = visibleEvaluatorFeedback,
                Responses = submitInputs
            })).EnsureSuccessStatusCode();

            // Tier 1 Approve with distinctive restricted marker
            (await SendPostAsync($"/api/v1/assessment-reviews/{inst.Id}/approve", srCoordToken, new ApproveAssessmentRequest
            {
                Remarks = restrictedTier1Marker
            })).EnsureSuccessStatusCode();

            // Tier 2 Final Approve & Release
            (await SendPostAsync($"/api/v1/assessment-reviews/{inst.Id}/approve", principalToken, new ApproveAssessmentRequest
            {
                Remarks = visibleFinalFeedback
            })).EnsureSuccessStatusCode();
            (await SendPostAsync($"/api/v1/observations/{inst.Id}/release", principalToken, new { })).EnsureSuccessStatusCode();

            // 1. Observed Teacher: /api/v1/observations/{id}
            using var tObsReq = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/observations/{inst.Id}");
            tObsReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", targetTeacherToken);
            var tObsResp = await _client.SendAsync(tObsReq);
            tObsResp.EnsureSuccessStatusCode();
            var tObsJson = await tObsResp.Content.ReadAsStringAsync();
            Assert.DoesNotContain(restrictedReturnMarker, tObsJson, StringComparison.Ordinal);
            Assert.DoesNotContain(restrictedTier1Marker, tObsJson, StringComparison.Ordinal);
            Assert.Contains(visibleEvaluatorFeedback, tObsJson, StringComparison.Ordinal);
            Assert.Contains(visibleFinalFeedback, tObsJson, StringComparison.Ordinal);

            // 2. Observed Teacher: /api/v1/tasks/{id}/details (alternate route!)
            using var tTaskReq = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/tasks/{tTask.Id}/details");
            tTaskReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", targetTeacherToken);
            var tTaskResp = await _client.SendAsync(tTaskReq);
            tTaskResp.EnsureSuccessStatusCode();
            var tTaskJson = await tTaskResp.Content.ReadAsStringAsync();
            Assert.DoesNotContain(restrictedReturnMarker, tTaskJson, StringComparison.Ordinal);
            Assert.DoesNotContain(restrictedTier1Marker, tTaskJson, StringComparison.Ordinal);
            Assert.Contains(visibleEvaluatorFeedback, tTaskJson, StringComparison.Ordinal);
            Assert.Contains(visibleFinalFeedback, tTaskJson, StringComparison.Ordinal);
            var tTaskDto = System.Text.Json.JsonSerializer.Deserialize<ApiResponse<TaskDetailDto>>(tTaskJson, new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true })!.Data!;
            var tTaskInst = tTaskDto.AssessmentInstances.Single();
            Assert.Empty(tTaskInst.ApprovalHistory);
            Assert.Null(tTaskInst.ReturnReason);
            Assert.Null(tTaskInst.ReturnedByName);
            Assert.Null(tTaskInst.ReturnedByRole);

            // 3. Observed Teacher: /api/v1/assessments/{id}
            using var tAssReq = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/assessments/{inst.Id}");
            tAssReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", targetTeacherToken);
            var tAssResp = await _client.SendAsync(tAssReq);
            tAssResp.EnsureSuccessStatusCode();
            var tAssJson = await tAssResp.Content.ReadAsStringAsync();
            Assert.DoesNotContain(restrictedReturnMarker, tAssJson, StringComparison.Ordinal);
            Assert.DoesNotContain(restrictedTier1Marker, tAssJson, StringComparison.Ordinal);
            Assert.Contains(visibleEvaluatorFeedback, tAssJson, StringComparison.Ordinal);

            // 4. Observed Teacher: /api/v1/assessments?targetType=Teacher
            using var tListReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/assessments?targetType=Teacher");
            tListReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", targetTeacherToken);
            var tListResp = await _client.SendAsync(tListReq);
            tListResp.EnsureSuccessStatusCode();
            var tListJson = await tListResp.Content.ReadAsStringAsync();
            Assert.DoesNotContain(restrictedReturnMarker, tListJson, StringComparison.Ordinal);
            Assert.DoesNotContain(restrictedTier1Marker, tListJson, StringComparison.Ordinal);

            // 5. Other Teacher MUST be denied on all routes
            foreach (var path in new[] { $"/api/v1/observations/{inst.Id}", $"/api/v1/tasks/{tTask.Id}/details", $"/api/v1/assessments/{inst.Id}" })
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, path);
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", otherTeacherToken);
                Assert.Equal(HttpStatusCode.NotFound, (await _client.SendAsync(req)).StatusCode);
            }

            // 6. Cross-tenant Principal MUST be denied
            foreach (var path in new[] { $"/api/v1/observations/{inst.Id}", $"/api/v1/tasks/{tTask.Id}/details", $"/api/v1/assessments/{inst.Id}" })
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, path);
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", beaconPrincipalToken);
                Assert.Equal(HttpStatusCode.NotFound, (await _client.SendAsync(req)).StatusCode);
            }

            // 7. Forged instanceId returns 404
            using var forgedReq = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/assessments/{Guid.NewGuid()}");
            forgedReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
            Assert.Equal(HttpStatusCode.NotFound, (await _client.SendAsync(forgedReq)).StatusCode);

            // 8. Authorized Supervisor retains complete ApprovalHistory across all routes
            var supTaskDetail = await SendGetAsync<TaskDetailDto>($"/api/v1/tasks/{tTask.Id}/details", principalToken);
            var supTaskInst = supTaskDetail.AssessmentInstances.Single();
            Assert.Equal(3, supTaskInst.ApprovalHistory.Count);
            Assert.Contains(supTaskInst.ApprovalHistory, h => h.Remarks == restrictedReturnMarker);
            Assert.Contains(supTaskInst.ApprovalHistory, h => h.Remarks == restrictedTier1Marker);

            var supAssInst = await SendGetAsync<AssessmentInstanceDto>($"/api/v1/assessments/{inst.Id}", principalToken);
            Assert.Equal(3, supAssInst.ApprovalHistory.Count);
            Assert.Contains(supAssInst.ApprovalHistory, h => h.Remarks == restrictedTier1Marker);

            var supObs = await SendGetAsync<EduScope.Contracts.Observations.ObservationDetailDto>($"/api/v1/observations/{inst.Id}", principalToken);
            Assert.Equal(3, supObs.ApprovalHistory.Count);
            Assert.Contains(supObs.ApprovalHistory, h => h.Remarks == restrictedTier1Marker);
        }
        finally
        {
            await _client.SendAsync(new HttpRequestMessage(HttpMethod.Put, $"/api/v1/schools/{school.Id}/approval-policy")
            {
                Headers = { Authorization = new AuthenticationHeaderValue("Bearer", principalToken) },
                Content = JsonContent.Create(new { approvalMode = origAppMode })
            });
            await _client.SendAsync(new HttpRequestMessage(HttpMethod.Put, $"/api/v1/schools/{school.Id}/release-policy")
            {
                Headers = { Authorization = new AuthenticationHeaderValue("Bearer", principalToken) },
                Content = JsonContent.Create(new { observationReleaseMode = origRelMode })
            });
        }
    }

    private static List<TaskCriterionDto> FlattenAnswerable(IEnumerable<TaskCriterionDto> nodes)
    {
        var list = new List<TaskCriterionDto>();
        foreach (var n in nodes)
        {
            if (n.ScoringMode != "NoneGroup" && n.ResponseType != "Informational")
                list.Add(n);
            if (n.Children != null && n.Children.Count > 0)
                list.AddRange(FlattenAnswerable(n.Children));
        }
        return list;
    }
}
