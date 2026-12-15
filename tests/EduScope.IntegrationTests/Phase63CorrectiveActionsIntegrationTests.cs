using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using EduScope.Application.Common.Helpers;
using EduScope.Contracts.Auth;
using EduScope.Contracts.Common;
using EduScope.Contracts.Observations;
using EduScope.Contracts.Quality;
using EduScope.Contracts.Storage;
using EduScope.Contracts.Tasks;
using EduScope.Contracts.Tenancy;
using EduScope.Domain.Enums;
using EduScope.Infrastructure.Persistence;
using EduScope.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EduScope.IntegrationTests;

[Collection(EduScopeTestCollection.Name)]
public class Phase63CorrectiveActionsIntegrationTests : IClassFixture<EduScopeApiTestFactory>
{
    private readonly EduScopeApiTestFactory _factory;
    private readonly HttpClient _client;

    public Phase63CorrectiveActionsIntegrationTests(EduScopeApiTestFactory factory)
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

    private Task<string> GetPrincipalTokenAsync() => GetTokenAsync("nadia@greenfield.edu.pk");
    private Task<string> GetSeniorCoordinatorTokenAsync() => GetTokenAsync("farah@greenfield.edu.pk");
    private Task<string> GetHodTokenAsync() => GetTokenAsync("kamran@greenfield.edu.pk");
    private Task<string> GetCoordinatorTokenAsync() => GetTokenAsync("sana@greenfield.edu.pk");
    private Task<string> GetTeacherAyeshaTokenAsync() => GetTokenAsync("ayesha@greenfield.edu.pk");
    private Task<string> GetTeacherBilalTokenAsync() => GetTokenAsync("bilal@greenfield.edu.pk");
    private Task<string> GetSchoolAdminTokenAsync() => GetTokenAsync("zoya@greenfield.edu.pk");
    private Task<string> GetOwnerTokenAsync() => GetTokenAsync("owner@greenfield.edu.pk");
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

    private async Task<HttpResponseMessage> SendPostAsync(string url, string token, object? payload = null)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (payload != null)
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

    private async Task<FileUploadResponseDto> UploadTextFileAsync(string token, string fileName, string content)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/v1/attachments/upload");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var form = new MultipartFormDataContent();
        using var streamContent = new ByteArrayContent(Encoding.UTF8.GetBytes(content));
        streamContent.Headers.ContentType = new MediaTypeHeaderValue("text/plain");
        form.Add(streamContent, "file", fileName);
        req.Content = form;

        var resp = await _client.SendAsync(req);
        resp.EnsureSuccessStatusCode();
        var body = await resp.Content.ReadFromJsonAsync<ApiResponse<FileUploadResponseDto>>();
        return body!.Data!;
    }

    private async Task<(Guid approvedTeacherInstanceId, Guid unapprovedInstanceId, Guid studentInstanceId, Guid ayeshaUserId, Guid bilalUserId, Guid sanaUserId, Guid criterionId, Guid schoolId)> GetSeededContextAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();

        var ayesha = await db.DomainUsers.IgnoreQueryFilters().FirstAsync(u => u.Email == "ayesha@greenfield.edu.pk");
        var bilal = await db.DomainUsers.IgnoreQueryFilters().FirstAsync(u => u.Email == "bilal@greenfield.edu.pk");
        var sana = await db.DomainUsers.IgnoreQueryFilters().FirstAsync(u => u.Email == "sana@greenfield.edu.pk");
        var sanaAppUser = await db.Users.IgnoreQueryFilters().FirstAsync(u => u.Email == "sana@greenfield.edu.pk");
        var school = await db.Schools.IgnoreQueryFilters().FirstAsync(s => s.Id == sanaAppUser.CurrentSchoolId!.Value);

        var approvedTeacherInst = await db.AssessmentInstances.IgnoreQueryFilters()
            .FirstOrDefaultAsync(a => !a.IsDeleted
                && a.TenantId == school.TenantId
                && a.SchoolId == school.Id
                && a.TargetType == AssessmentTargetType.Teacher
                && a.Status == AssessmentStatus.Approved
                && a.TargetId == ayesha.Id
                && db.TemplateCriteria.IgnoreQueryFilters().Any(c => c.TemplateVersionId == a.TemplateVersionId && c.ScoringMode != CriterionScoringMode.NoneGroup));
        if (approvedTeacherInst == null)
        {
            approvedTeacherInst = await db.AssessmentInstances.IgnoreQueryFilters()
                .FirstAsync(a => !a.IsDeleted
                    && a.TenantId == school.TenantId
                    && a.SchoolId == school.Id
                    && a.TargetType == AssessmentTargetType.Teacher
                    && db.TemplateCriteria.IgnoreQueryFilters().Any(c => c.TemplateVersionId == a.TemplateVersionId && c.ScoringMode != CriterionScoringMode.NoneGroup));
            approvedTeacherInst.TargetId = ayesha.Id;
            approvedTeacherInst.TargetDisplayName = ayesha.FullName;
            approvedTeacherInst.Status = AssessmentStatus.Approved;
            approvedTeacherInst.IsReleased = true;
            approvedTeacherInst.ApprovedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync();
        }

        var unapprovedInst = await db.AssessmentInstances.IgnoreQueryFilters()
            .FirstAsync(a => !a.IsDeleted && a.TenantId == school.TenantId && a.SchoolId == school.Id && a.Status != AssessmentStatus.Approved);

        var studentInst = await db.AssessmentInstances.IgnoreQueryFilters()
            .FirstOrDefaultAsync(a => !a.IsDeleted && a.TenantId == school.TenantId && a.SchoolId == school.Id && a.TargetType == AssessmentTargetType.Student && a.Status == AssessmentStatus.Approved);
        if (studentInst == null)
        {
            studentInst = await db.AssessmentInstances.IgnoreQueryFilters()
                .FirstOrDefaultAsync(a => !a.IsDeleted && a.TenantId == school.TenantId && a.SchoolId == school.Id && a.TargetType == AssessmentTargetType.Student && a.Id != unapprovedInst.Id);
            if (studentInst != null)
            {
                studentInst.Status = AssessmentStatus.Approved;
                studentInst.ApprovedAtUtc = DateTime.UtcNow;
                await db.SaveChangesAsync();
            }
            else
            {
                var student = await db.Students.IgnoreQueryFilters().FirstAsync(s => s.TenantId == school.TenantId);
                studentInst = new Domain.Entities.Assessments.AssessmentInstance
                {
                    TenantId = school.TenantId,
                    SchoolId = school.Id,
                    BranchId = approvedTeacherInst.BranchId,
                    TaskOccurrenceId = approvedTeacherInst.TaskOccurrenceId,
                    TemplateVersionId = approvedTeacherInst.TemplateVersionId,
                    TargetId = student.Id,
                    TargetType = AssessmentTargetType.Student,
                    TargetDisplayName = student.FullName,
                    EvaluatorUserId = sana.Id,
                    Status = AssessmentStatus.Approved,
                    ApprovedAtUtc = DateTime.UtcNow
                };
                db.AssessmentInstances.Add(studentInst);
                await db.SaveChangesAsync();
            }
        }

        var criterion = await db.TemplateCriteria.IgnoreQueryFilters()
            .FirstAsync(c => c.TemplateVersionId == approvedTeacherInst.TemplateVersionId && c.ScoringMode != CriterionScoringMode.NoneGroup);

        return (approvedTeacherInst.Id, unapprovedInst.Id, studentInst.Id, ayesha.Id, bilal.Id, sana.Id, criterion.Id, school.Id);
    }

    [Fact]
    public async Task Migration_Phase63Schema_CreatesTablesAndColumnsCleanly()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();

        var applied = await db.Database.GetAppliedMigrationsAsync();
        Assert.Contains("20261206170811_Phase63CorrectiveActionsTracker", applied);

        var updatesCount = await db.CorrectiveActionUpdates.IgnoreQueryFilters().CountAsync();
        var historyCount = await db.CorrectiveActionHistories.IgnoreQueryFilters().CountAsync();
        Assert.True(updatesCount >= 0);
        Assert.True(historyCount >= 0);
    }

    [Fact]
    public async Task Creation_ValidatesSourceApproval_Authorization_And_PastDueDate()
    {
        var ctx = await GetSeededContextAsync();
        var principalToken = await GetPrincipalTokenAsync();
        var teacherToken = await GetTeacherAyeshaTokenAsync();
        var coordToken = await GetCoordinatorTokenAsync();
        var adminToken = await GetSchoolAdminTokenAsync();
        var ownerToken = await GetOwnerTokenAsync();
        var otherTenantToken = await GetOtherTenantCoordTokenAsync();
        var localToday = SchoolDateTimeHelper.GetLocalToday();

        // 1. Unauthorized roles rejected (403)
        var req = new CreateCorrectiveActionRequest
        {
            AssessmentInstanceId = ctx.approvedTeacherInstanceId,
            CriterionId = ctx.criterionId,
            Title = "Unauthorized Create",
            Description = "Should fail",
            AssignedToUserId = ctx.ayeshaUserId,
            Priority = ActionPriority.High,
            DueDate = localToday.AddDays(5)
        };

        Assert.Equal(HttpStatusCode.Forbidden, (await SendPostAsync("/api/v1/corrective-actions", teacherToken, req)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendPostAsync("/api/v1/corrective-actions", coordToken, req)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendPostAsync("/api/v1/corrective-actions", adminToken, req)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendPostAsync("/api/v1/corrective-actions", ownerToken, req)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendPostAsync("/api/v1/corrective-actions", otherTenantToken, req)).StatusCode);

        // 2. Unapproved source assessment rejected (400)
        var unapprovedReq = new CreateCorrectiveActionRequest
        {
            AssessmentInstanceId = ctx.unapprovedInstanceId,
            Title = "From Unapproved Assessment",
            Description = "Must be rejected",
            AssignedToUserId = ctx.ayeshaUserId,
            Priority = ActionPriority.Medium,
            DueDate = localToday.AddDays(5)
        };
        Assert.Equal(HttpStatusCode.BadRequest, (await SendPostAsync("/api/v1/corrective-actions", principalToken, unapprovedReq)).StatusCode);

        // 3. Past due date rejected (400)
        var pastReq = new CreateCorrectiveActionRequest
        {
            AssessmentInstanceId = ctx.approvedTeacherInstanceId,
            Title = "Past Due Date",
            Description = "Must be rejected",
            AssignedToUserId = ctx.ayeshaUserId,
            Priority = ActionPriority.Medium,
            DueDate = localToday.AddDays(-1)
        };
        Assert.Equal(HttpStatusCode.BadRequest, (await SendPostAsync("/api/v1/corrective-actions", principalToken, pastReq)).StatusCode);

        // 4. Valid creation by Principal succeeds with CriterionId
        var validReq = new CreateCorrectiveActionRequest
        {
            AssessmentInstanceId = ctx.approvedTeacherInstanceId,
            CriterionId = ctx.criterionId,
            Title = "Improve weekly lesson planning",
            Description = "Prepare structured weekly lesson plans.",
            ExpectedOutcome = "Upload 2 consecutive weekly plans.",
            AssignedToUserId = ctx.ayeshaUserId,
            Priority = ActionPriority.High,
            DueDate = localToday.AddDays(7)
        };
        var createResp = await SendPostAsync("/api/v1/corrective-actions", principalToken, validReq);
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var created = (await createResp.Content.ReadFromJsonAsync<ApiResponse<CorrectiveActionDetailDto>>())!.Data!;
        Assert.Equal(ctx.approvedTeacherInstanceId, created.AssessmentInstanceId);
        Assert.Equal(ctx.criterionId, created.CriterionId);
        Assert.Equal("Open", created.Status);
        Assert.Equal("High", created.Priority);
        Assert.Single(created.History);
    }

    [Fact]
    public async Task FullLifecycle_ReturnResubmit_VerifyClose_Reopen_And_EvidenceSecurity()
    {
        var ctx = await GetSeededContextAsync();
        var principalToken = await GetPrincipalTokenAsync();
        var ayeshaToken = await GetTeacherAyeshaTokenAsync();
        var bilalToken = await GetTeacherBilalTokenAsync();
        var otherTenantToken = await GetOtherTenantCoordTokenAsync();
        var localToday = SchoolDateTimeHelper.GetLocalToday();

        // Create action assigned to Ayesha
        var createResp = await SendPostAsync("/api/v1/corrective-actions", principalToken, new CreateCorrectiveActionRequest
        {
            AssessmentInstanceId = ctx.approvedTeacherInstanceId,
            Title = "Enhance classroom questioning",
            Description = "Use open-ended questions during math warmups.",
            ExpectedOutcome = "Submit observation reflection and sample question bank.",
            AssignedToUserId = ctx.ayeshaUserId,
            Priority = ActionPriority.Critical,
            DueDate = localToday.AddDays(3)
        });
        createResp.EnsureSuccessStatusCode();
        var action = (await createResp.Content.ReadFromJsonAsync<ApiResponse<CorrectiveActionDetailDto>>())!.Data!;

        // Privacy: Bilal cannot view or download Ayesha's action
        Assert.Equal(HttpStatusCode.NotFound, (await SendGetRawAsync($"/api/v1/corrective-actions/{action.Id}", bilalToken)).StatusCode);
        var bilalList = await SendGetAsync<List<CorrectiveActionSummaryDto>>("/api/v1/corrective-actions/my", bilalToken);
        Assert.DoesNotContain(bilalList, x => x.Id == action.Id);

        // Start Work (Open -> InProgress)
        var startResp = await SendPostAsync($"/api/v1/corrective-actions/{action.Id}/start", ayeshaToken);
        startResp.EnsureSuccessStatusCode();
        var started = (await startResp.Content.ReadFromJsonAsync<ApiResponse<CorrectiveActionDetailDto>>())!.Data!;
        Assert.Equal("InProgress", started.Status);

        // Upload evidence & post progress update
        var uploaded = await UploadTextFileAsync(ayeshaToken, "question-bank.txt", "Sample open-ended questions.");
        var updateResp = await SendPostAsync($"/api/v1/corrective-actions/{action.Id}/updates", ayeshaToken, new AddCorrectiveActionUpdateRequest
        {
            Notes = "Drafted initial question bank.",
            EvidenceFileId = uploaded.FileId
        });
        updateResp.EnsureSuccessStatusCode();

        // Evidence download authorized for Ayesha & Principal, denied for Bilal & other tenant
        Assert.Equal(HttpStatusCode.OK, (await SendGetRawAsync($"/api/v1/corrective-actions/{action.Id}/evidence/{uploaded.FileId}", ayeshaToken)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendGetRawAsync($"/api/v1/corrective-actions/{action.Id}/evidence/{uploaded.FileId}", principalToken)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SendGetRawAsync($"/api/v1/corrective-actions/{action.Id}/evidence/{uploaded.FileId}", bilalToken)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SendGetRawAsync($"/api/v1/corrective-actions/{action.Id}/evidence/{uploaded.FileId}", otherTenantToken)).StatusCode);

        // Submit for Verification (InProgress -> UnderReview)
        var submitResp = await SendPostAsync($"/api/v1/corrective-actions/{action.Id}/submit", ayeshaToken, new SubmitCorrectiveActionRequest
        {
            Notes = "Ready for review."
        });
        submitResp.EnsureSuccessStatusCode();

        // Teacher cannot self-verify
        Assert.Equal(HttpStatusCode.Forbidden, (await SendPostAsync($"/api/v1/corrective-actions/{action.Id}/verify", ayeshaToken, new VerifyCorrectiveActionRequest())).StatusCode);

        // Return requires mandatory reason
        Assert.Equal(HttpStatusCode.BadRequest, (await SendPostAsync($"/api/v1/corrective-actions/{action.Id}/return", principalToken, new ReturnCorrectiveActionRequest { Reason = "   " })).StatusCode);

        // Principal returns for more work
        var returnResp = await SendPostAsync($"/api/v1/corrective-actions/{action.Id}/return", principalToken, new ReturnCorrectiveActionRequest
        {
            Reason = "Please include differentiation examples."
        });
        returnResp.EnsureSuccessStatusCode();
        var returned = (await returnResp.Content.ReadFromJsonAsync<ApiResponse<CorrectiveActionDetailDto>>())!.Data!;
        Assert.Equal("ReturnedForWork", returned.Status);
        Assert.Equal("Please include differentiation examples.", returned.LastReturnReason);

        // Ayesha resubmits
        var resubmitResp = await SendPostAsync($"/api/v1/corrective-actions/{action.Id}/submit", ayeshaToken, new SubmitCorrectiveActionRequest
        {
            Notes = "Added differentiation examples."
        });
        resubmitResp.EnsureSuccessStatusCode();

        // Principal verifies & closes
        var verifyResp = await SendPostAsync($"/api/v1/corrective-actions/{action.Id}/verify", principalToken, new VerifyCorrectiveActionRequest
        {
            Remarks = "Verified and accepted."
        });
        verifyResp.EnsureSuccessStatusCode();
        var closed = (await verifyResp.Content.ReadFromJsonAsync<ApiResponse<CorrectiveActionDetailDto>>())!.Data!;
        Assert.Equal("Closed", closed.Status);
        Assert.NotNull(closed.VerifiedAtUtc);
        Assert.NotNull(closed.ClosedAtUtc);

        // Closed action cannot be silently edited or re-verified
        Assert.Equal(HttpStatusCode.BadRequest, (await SendPutAsync($"/api/v1/corrective-actions/{action.Id}", principalToken, new UpdateCorrectiveActionRequest
        {
            Title = "Silent Edit",
            Description = "Should fail",
            Priority = ActionPriority.Low,
            DueDate = localToday.AddDays(5)
        })).StatusCode);

        // Reopen requires mandatory reason & preserves history
        Assert.Equal(HttpStatusCode.BadRequest, (await SendPostAsync($"/api/v1/corrective-actions/{action.Id}/reopen", principalToken, new ReopenCorrectiveActionRequest { Reason = "" })).StatusCode);
        var reopenResp = await SendPostAsync($"/api/v1/corrective-actions/{action.Id}/reopen", principalToken, new ReopenCorrectiveActionRequest
        {
            Reason = "Follow-up check requested."
        });
        reopenResp.EnsureSuccessStatusCode();
        var reopened = (await reopenResp.Content.ReadFromJsonAsync<ApiResponse<CorrectiveActionDetailDto>>())!.Data!;
        Assert.Equal("InProgress", reopened.Status);
        Assert.True(reopened.History.Count >= 6);
    }

    [Fact]
    public async Task TeacherObservationPrivacy_HidesActionUntilParentObservationIsReleased()
    {
        var ctx = await GetSeededContextAsync();
        var principalToken = await GetPrincipalTokenAsync();
        var ayeshaToken = await GetTeacherAyeshaTokenAsync();
        var localToday = SchoolDateTimeHelper.GetLocalToday();

        // Temporarily mark the approved teacher observation as unreleased (simulating ManualRelease pre-release state)
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var inst = await db.AssessmentInstances.IgnoreQueryFilters().FirstAsync(a => a.Id == ctx.approvedTeacherInstanceId);
            inst.IsReleased = false;
            inst.ReleasePolicySnapshot = ObservationReleaseMode.ManualRelease;
            await db.SaveChangesAsync();
        }

        try
        {
            // Principal creates corrective action linked to the unreleased approved observation
            var createResp = await SendPostAsync("/api/v1/corrective-actions", principalToken, new CreateCorrectiveActionRequest
            {
                AssessmentInstanceId = ctx.approvedTeacherInstanceId,
                Title = "Confidential Pre-Release Action",
                Description = "Must not leak to teacher before observation release.",
                AssignedToUserId = ctx.ayeshaUserId,
                Priority = ActionPriority.High,
                DueDate = localToday.AddDays(5)
            });
            createResp.EnsureSuccessStatusCode();
            var created = (await createResp.Content.ReadFromJsonAsync<ApiResponse<CorrectiveActionDetailDto>>())!.Data!;

            // Before release: Ayesha must NOT see the action in list or detail
            var myBefore = await SendGetAsync<List<CorrectiveActionSummaryDto>>("/api/v1/corrective-actions/my", ayeshaToken);
            Assert.DoesNotContain(myBefore, x => x.Id == created.Id);
            Assert.Equal(HttpStatusCode.NotFound, (await SendGetRawAsync($"/api/v1/corrective-actions/{created.Id}", ayeshaToken)).StatusCode);

            // Release observation
            var releaseResp = await SendPostAsync($"/api/v1/observations/{ctx.approvedTeacherInstanceId}/release", principalToken);
            releaseResp.EnsureSuccessStatusCode();

            // After release: Ayesha sees the action and can open it
            var myAfter = await SendGetAsync<List<CorrectiveActionSummaryDto>>("/api/v1/corrective-actions/my", ayeshaToken);
            Assert.Contains(myAfter, x => x.Id == created.Id);
            Assert.Equal(HttpStatusCode.OK, (await SendGetRawAsync($"/api/v1/corrective-actions/{created.Id}", ayeshaToken)).StatusCode);
        }
        finally
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var inst = await db.AssessmentInstances.IgnoreQueryFilters().FirstAsync(a => a.Id == ctx.approvedTeacherInstanceId);
            inst.IsReleased = true;
            await db.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task CoordinatorCannotSelfVerify_And_StudentAssessmentActionLinksCorrectly()
    {
        var ctx = await GetSeededContextAsync();
        var principalToken = await GetPrincipalTokenAsync();
        var sanaToken = await GetCoordinatorTokenAsync();
        var hodToken = await GetHodTokenAsync();
        var localToday = SchoolDateTimeHelper.GetLocalToday();

        // Principal creates action on approved student assessment and assigns to Coordinator Sana
        var createResp = await SendPostAsync("/api/v1/corrective-actions", principalToken, new CreateCorrectiveActionRequest
        {
            AssessmentInstanceId = ctx.studentInstanceId,
            Title = "Follow up on student notebook remediation",
            Description = "Verify student notebook corrections.",
            AssignedToUserId = ctx.sanaUserId,
            Priority = ActionPriority.Medium,
            DueDate = localToday.AddDays(4)
        });
        createResp.EnsureSuccessStatusCode();
        var created = (await createResp.Content.ReadFromJsonAsync<ApiResponse<CorrectiveActionDetailDto>>())!.Data!;
        Assert.Equal("Student", created.SourceTargetType);
        Assert.Equal(ctx.studentInstanceId, created.AssessmentInstanceId);

        // Sana submits
        var submitResp = await SendPostAsync($"/api/v1/corrective-actions/{created.Id}/submit", sanaToken, new SubmitCorrectiveActionRequest
        {
            Notes = "Student notebooks re-checked."
        });
        submitResp.EnsureSuccessStatusCode();

        // Sana (Coordinator) cannot self-verify
        Assert.Equal(HttpStatusCode.Forbidden, (await SendPostAsync($"/api/v1/corrective-actions/{created.Id}/verify", sanaToken, new VerifyCorrectiveActionRequest())).StatusCode);

        // HOD Kamran can verify and close within branch scope
        var verifyResp = await SendPostAsync($"/api/v1/corrective-actions/{created.Id}/verify", hodToken, new VerifyCorrectiveActionRequest
        {
            Remarks = "Approved by HOD."
        });
        verifyResp.EnsureSuccessStatusCode();
        var verified = (await verifyResp.Content.ReadFromJsonAsync<ApiResponse<CorrectiveActionDetailDto>>())!.Data!;
        Assert.Equal("Closed", verified.Status);
    }

    [Fact]
    public async Task CancelAndReassign_PreserveAuditHistory()
    {
        var ctx = await GetSeededContextAsync();
        var principalToken = await GetPrincipalTokenAsync();
        var seniorCoordToken = await GetSeniorCoordinatorTokenAsync();
        var localToday = SchoolDateTimeHelper.GetLocalToday();

        var createResp = await SendPostAsync("/api/v1/corrective-actions", seniorCoordToken, new CreateCorrectiveActionRequest
        {
            AssessmentInstanceId = ctx.approvedTeacherInstanceId,
            Title = "Action to Reassign and Cancel",
            Description = "Testing reassignment and cancellation history.",
            AssignedToUserId = ctx.ayeshaUserId,
            Priority = ActionPriority.Low,
            DueDate = localToday.AddDays(6)
        });
        createResp.EnsureSuccessStatusCode();
        var created = (await createResp.Content.ReadFromJsonAsync<ApiResponse<CorrectiveActionDetailDto>>())!.Data!;

        // Reassign to Bilal
        var assignResp = await SendPostAsync($"/api/v1/corrective-actions/{created.Id}/assign", principalToken, new AssignCorrectiveActionRequest
        {
            AssignedToUserId = ctx.bilalUserId,
            Reason = "Teacher schedule change"
        });
        assignResp.EnsureSuccessStatusCode();

        // Cancel requires mandatory reason
        Assert.Equal(HttpStatusCode.BadRequest, (await SendPostAsync($"/api/v1/corrective-actions/{created.Id}/cancel", principalToken, new CancelCorrectiveActionRequest { Reason = "" })).StatusCode);

        var cancelResp = await SendPostAsync($"/api/v1/corrective-actions/{created.Id}/cancel", principalToken, new CancelCorrectiveActionRequest
        {
            Reason = "Superseded by term review"
        });
        cancelResp.EnsureSuccessStatusCode();
        var cancelled = (await cancelResp.Content.ReadFromJsonAsync<ApiResponse<CorrectiveActionDetailDto>>())!.Data!;
        Assert.Equal("Cancelled", cancelled.Status);
        Assert.Contains(cancelled.History, h => h.EventType == "Reassigned");
        Assert.Contains(cancelled.History, h => h.EventType == "Cancelled");
    }

    [Fact]
    public async Task P63_01_SubmittedWorkLocked_AssigneeProgressAndEvidenceRejectedInUnderReview_UnlockedAfterReturn()
    {
        var ctx = await GetSeededContextAsync();
        var principalToken = await GetPrincipalTokenAsync();
        var ayeshaToken = await GetTeacherAyeshaTokenAsync();
        var localToday = SchoolDateTimeHelper.GetLocalToday();

        var createResp = await SendPostAsync("/api/v1/corrective-actions", principalToken, new CreateCorrectiveActionRequest
        {
            AssessmentInstanceId = ctx.approvedTeacherInstanceId,
            Title = "P63-01 Lock Test",
            Description = "Verify submitted work locks during UnderReview",
            AssignedToUserId = ctx.ayeshaUserId,
            Priority = ActionPriority.High,
            DueDate = localToday.AddDays(5)
        });
        createResp.EnsureSuccessStatusCode();
        var action = (await createResp.Content.ReadFromJsonAsync<ApiResponse<CorrectiveActionDetailDto>>())!.Data!;

        // Submit for verification
        var submitResp = await SendPostAsync($"/api/v1/corrective-actions/{action.Id}/submit", ayeshaToken, new SubmitCorrectiveActionRequest
        {
            Notes = "Initial attempt 1 submission."
        });
        submitResp.EnsureSuccessStatusCode();
        var submitted = (await submitResp.Content.ReadFromJsonAsync<ApiResponse<CorrectiveActionDetailDto>>())!.Data!;
        Assert.Equal("UnderReview", submitted.Status);
        Assert.False(submitted.CanAddAssigneeProgress);
        Assert.False(submitted.CanSubmitForVerification);

        // 1. Assignee progress rejected in UnderReview (409 Conflict)
        var lockedProgressResp = await SendPostAsync($"/api/v1/corrective-actions/{action.Id}/updates", ayeshaToken, new AddCorrectiveActionUpdateRequest
        {
            Notes = "Should be blocked while UnderReview"
        });
        Assert.Equal(HttpStatusCode.Conflict, lockedProgressResp.StatusCode);

        // 2. Evidence linkage rejected in UnderReview (409 Conflict)
        var evidence = await UploadTextFileAsync(ayeshaToken, "late-evidence.txt", "Should not link in UnderReview");
        var lockedEvidenceResp = await SendPostAsync($"/api/v1/corrective-actions/{action.Id}/updates", ayeshaToken, new AddCorrectiveActionUpdateRequest
        {
            Notes = "",
            EvidenceFileId = evidence.FileId
        });
        Assert.Equal(HttpStatusCode.Conflict, lockedEvidenceResp.StatusCode);

        // Duplicate submit also rejected (409 Conflict)
        var dupSubmitResp = await SendPostAsync($"/api/v1/corrective-actions/{action.Id}/submit", ayeshaToken, new SubmitCorrectiveActionRequest
        {
            Notes = "Duplicate submit"
        });
        Assert.Equal(HttpStatusCode.Conflict, dupSubmitResp.StatusCode);

        // 3. Return for more work unlocks assignee progress
        var returnResp = await SendPostAsync($"/api/v1/corrective-actions/{action.Id}/return", principalToken, new ReturnCorrectiveActionRequest
        {
            Reason = "Need attempt 2 improvements"
        });
        returnResp.EnsureSuccessStatusCode();

        var unlockedResp = await SendPostAsync($"/api/v1/corrective-actions/{action.Id}/updates", ayeshaToken, new AddCorrectiveActionUpdateRequest
        {
            Notes = "Attempt 2 progress after return",
            EvidenceFileId = evidence.FileId
        });
        unlockedResp.EnsureSuccessStatusCode();
        var updated = (await unlockedResp.Content.ReadFromJsonAsync<ApiResponse<CorrectiveActionDetailDto>>())!.Data!;
        Assert.Contains(updated.Updates, u => u.Notes == "Attempt 2 progress after return" && u.SubmissionAttemptNumber == 2);
    }

    [Fact]
    public async Task P63_02_SupervisorComment_PermittedInUnderReview_DistinctFromProgress_And_CannotAttachAssigneeEvidence()
    {
        var ctx = await GetSeededContextAsync();
        var principalToken = await GetPrincipalTokenAsync();
        var hodToken = await GetHodTokenAsync();
        var ayeshaToken = await GetTeacherAyeshaTokenAsync();
        var localToday = SchoolDateTimeHelper.GetLocalToday();

        var createResp = await SendPostAsync("/api/v1/corrective-actions", principalToken, new CreateCorrectiveActionRequest
        {
            AssessmentInstanceId = ctx.approvedTeacherInstanceId,
            Title = "P63-02 Supervisor Comment Test",
            Description = "Verify supervisor comments are distinct from assignee work",
            AssignedToUserId = ctx.ayeshaUserId,
            Priority = ActionPriority.Medium,
            DueDate = localToday.AddDays(5)
        });
        createResp.EnsureSuccessStatusCode();
        var action = (await createResp.Content.ReadFromJsonAsync<ApiResponse<CorrectiveActionDetailDto>>())!.Data!;

        var submitResp = await SendPostAsync($"/api/v1/corrective-actions/{action.Id}/submit", ayeshaToken, new SubmitCorrectiveActionRequest
        {
            Notes = "Teacher submitted work"
        });
        submitResp.EnsureSuccessStatusCode();

        // Supervisor comment permitted in UnderReview
        var supCommentResp = await SendPostAsync($"/api/v1/corrective-actions/{action.Id}/updates", hodToken, new AddCorrectiveActionUpdateRequest
        {
            Notes = "HOD review note: check rubric alignment."
        });
        supCommentResp.EnsureSuccessStatusCode();
        var afterComment = (await supCommentResp.Content.ReadFromJsonAsync<ApiResponse<CorrectiveActionDetailDto>>())!.Data!;
        Assert.Equal("UnderReview", afterComment.Status);

        var supEntry = afterComment.Updates.First(u => u.Notes == "HOD review note: check rubric alignment.");
        Assert.True(supEntry.IsSupervisorComment);
        Assert.Equal("SupervisorComment", supEntry.UpdateType);
        Assert.Equal("Review Comment", supEntry.UpdateTypeLabel);
        Assert.Equal("Kamran Saeed", supEntry.AuthorName);
        Assert.Null(supEntry.SubmissionAttemptNumber);

        // Supervisor cannot attach/replace assignee evidence via comment
        var supFile = await UploadTextFileAsync(hodToken, "sup-file.txt", "Not allowed");
        var supEvidenceResp = await SendPostAsync($"/api/v1/corrective-actions/{action.Id}/updates", hodToken, new AddCorrectiveActionUpdateRequest
        {
            Notes = "Trying to attach file",
            EvidenceFileId = supFile.FileId
        });
        Assert.Equal(HttpStatusCode.BadRequest, supEvidenceResp.StatusCode);
    }

    [Fact]
    public async Task P63_03_SelfAssignedSupervisor_CannotManageOwnAction_OrVerifyAfterReassignment()
    {
        var ctx = await GetSeededContextAsync();
        var principalToken = await GetPrincipalTokenAsync();
        var farahToken = await GetSeniorCoordinatorTokenAsync();
        var localToday = SchoolDateTimeHelper.GetLocalToday();

        Guid farahUserId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            farahUserId = (await db.DomainUsers.IgnoreQueryFilters().FirstAsync(u => u.Email == "farah@greenfield.edu.pk")).Id;
        }

        // Nadia assigns an action to SeniorCoordinator Farah
        var createResp = await SendPostAsync("/api/v1/corrective-actions", principalToken, new CreateCorrectiveActionRequest
        {
            AssessmentInstanceId = ctx.approvedTeacherInstanceId,
            Title = "P63-03 Self-Management Guard",
            Description = "Farah must not self-manage or self-verify",
            AssignedToUserId = farahUserId,
            Priority = ActionPriority.Medium,
            DueDate = localToday.AddDays(5)
        });
        createResp.EnsureSuccessStatusCode();
        var action = (await createResp.Content.ReadFromJsonAsync<ApiResponse<CorrectiveActionDetailDto>>())!.Data!;

        // Farah views detail: self-management flags must be false
        var farahDetail = await SendGetAsync<CorrectiveActionDetailDto>($"/api/v1/corrective-actions/{action.Id}", farahToken);
        Assert.True(farahDetail.IsAssignedToCurrentUser);
        Assert.True(farahDetail.CanStart);
        Assert.True(farahDetail.CanAddAssigneeProgress);
        Assert.True(farahDetail.CanSubmitForVerification);
        Assert.False(farahDetail.CanEditDetails);
        Assert.False(farahDetail.CanReassign);
        Assert.False(farahDetail.CanCancel);
        Assert.False(farahDetail.CanVerifyAndClose);
        Assert.False(farahDetail.CanReturnForWork);

        // Farah cannot reassign, edit, or cancel her own action (403 Forbidden)
        Assert.Equal(HttpStatusCode.Forbidden, (await SendPostAsync($"/api/v1/corrective-actions/{action.Id}/assign", farahToken, new AssignCorrectiveActionRequest { AssignedToUserId = ctx.ayeshaUserId })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendPutAsync($"/api/v1/corrective-actions/{action.Id}", farahToken, new UpdateCorrectiveActionRequest { Title = "Self Edited", Description = "Blocked", Priority = ActionPriority.Low, DueDate = localToday.AddDays(10) })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendPostAsync($"/api/v1/corrective-actions/{action.Id}/cancel", farahToken, new CancelCorrectiveActionRequest { Reason = "Self cancel blocked" })).StatusCode);

        // Farah submits work
        var submitResp = await SendPostAsync($"/api/v1/corrective-actions/{action.Id}/submit", farahToken, new SubmitCorrectiveActionRequest { Notes = "Farah submitted" });
        submitResp.EnsureSuccessStatusCode();

        // Nadia reassigns the submitted action to Ayesha, yet Farah STILL cannot verify her own submitted work!
        var reassignResp = await SendPostAsync($"/api/v1/corrective-actions/{action.Id}/assign", principalToken, new AssignCorrectiveActionRequest
        {
            AssignedToUserId = ctx.ayeshaUserId,
            Reason = "Reassigned after submission"
        });
        reassignResp.EnsureSuccessStatusCode();

        var farahAfterReassign = await SendGetAsync<CorrectiveActionDetailDto>($"/api/v1/corrective-actions/{action.Id}", farahToken);
        Assert.True(farahAfterReassign.IsCurrentAttemptSubmitter);
        Assert.False(farahAfterReassign.CanVerifyAndClose);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendPostAsync($"/api/v1/corrective-actions/{action.Id}/verify", farahToken, new VerifyCorrectiveActionRequest { Remarks = "Bypass attempt" })).StatusCode);

        // Nadia (eligible non-submitter supervisor) CAN verify & close
        var verifyResp = await SendPostAsync($"/api/v1/corrective-actions/{action.Id}/verify", principalToken, new VerifyCorrectiveActionRequest { Remarks = "Verified by Principal" });
        verifyResp.EnsureSuccessStatusCode();
        var closed = (await verifyResp.Content.ReadFromJsonAsync<ApiResponse<CorrectiveActionDetailDto>>())!.Data!;
        Assert.Equal("Closed", closed.Status);

        // Closed action rejects edit/reassign/cancel
        Assert.Equal(HttpStatusCode.BadRequest, (await SendPostAsync($"/api/v1/corrective-actions/{action.Id}/assign", principalToken, new AssignCorrectiveActionRequest { AssignedToUserId = farahUserId })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendPutAsync($"/api/v1/corrective-actions/{action.Id}", principalToken, new UpdateCorrectiveActionRequest { Title = "Closed Edit", Description = "Blocked", Priority = ActionPriority.Low, DueDate = localToday.AddDays(10) })).StatusCode);

        // Reassign back to Farah? No, reopen by Nadia works, while Farah (if assigned) cannot reopen her own closed action.
        // Test Farah cannot reopen a closed action assigned to her (create a 2nd closed action assigned to Farah)
        var create2Resp = await SendPostAsync("/api/v1/corrective-actions", principalToken, new CreateCorrectiveActionRequest
        {
            AssessmentInstanceId = ctx.approvedTeacherInstanceId,
            Title = "P63-03 Closed Self-Reopen Guard",
            Description = "Farah cannot reopen own closed action",
            AssignedToUserId = farahUserId,
            Priority = ActionPriority.Low,
            DueDate = localToday.AddDays(4)
        });
        var a2 = (await create2Resp.Content.ReadFromJsonAsync<ApiResponse<CorrectiveActionDetailDto>>())!.Data!;
        await SendPostAsync($"/api/v1/corrective-actions/{a2.Id}/submit", farahToken, new SubmitCorrectiveActionRequest { Notes = "Done" });
        await SendPostAsync($"/api/v1/corrective-actions/{a2.Id}/verify", principalToken, new VerifyCorrectiveActionRequest { Remarks = "Closed" });

        Assert.Equal(HttpStatusCode.Forbidden, (await SendPostAsync($"/api/v1/corrective-actions/{a2.Id}/reopen", farahToken, new ReopenCorrectiveActionRequest { Reason = "Self reopen blocked" })).StatusCode);
    }

    [Fact]
    public async Task P63_04_StudentBatch_LinksExactSelectedStudentInstance_And_PreservesDeepLink()
    {
        var ctx = await GetSeededContextAsync();
        var principalToken = await GetPrincipalTokenAsync();
        var localToday = SchoolDateTimeHelper.GetLocalToday();

        Guid secondStudentInstId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var firstInst = await db.AssessmentInstances.IgnoreQueryFilters().FirstAsync(a => a.Id == ctx.studentInstanceId);
            var secondInst = new Domain.Entities.Assessments.AssessmentInstance
            {
                TenantId = firstInst.TenantId,
                SchoolId = firstInst.SchoolId,
                BranchId = firstInst.BranchId,
                TaskOccurrenceId = firstInst.TaskOccurrenceId,
                TemplateVersionId = firstInst.TemplateVersionId,
                TargetId = Guid.NewGuid(),
                TargetType = AssessmentTargetType.Student,
                TargetDisplayName = "Hamza Ali (Roll: 12346)",
                EvaluatorUserId = ctx.sanaUserId,
                Status = AssessmentStatus.Approved,
                ApprovedAtUtc = DateTime.UtcNow
            };
            db.AssessmentInstances.Add(secondInst);
            await db.SaveChangesAsync();
            secondStudentInstId = secondInst.Id;
        }

        var createResp = await SendPostAsync("/api/v1/corrective-actions", principalToken, new CreateCorrectiveActionRequest
        {
            AssessmentInstanceId = secondStudentInstId,
            Title = "Follow-up for Hamza Ali",
            Description = "Must link strictly to Hamza Ali AssessmentInstance",
            AssignedToUserId = ctx.sanaUserId,
            Priority = ActionPriority.Medium,
            DueDate = localToday.AddDays(5)
        });
        createResp.EnsureSuccessStatusCode();
        var created = (await createResp.Content.ReadFromJsonAsync<ApiResponse<CorrectiveActionDetailDto>>())!.Data!;

        Assert.Equal(secondStudentInstId, created.AssessmentInstanceId);
        Assert.NotEqual(ctx.studentInstanceId, created.AssessmentInstanceId);
        Assert.Equal("Hamza Ali (Roll: 12346)", created.SourceTargetName);
        Assert.Contains($"instanceId={secondStudentInstId}", created.SourceAssessmentUrl);
    }
}
