using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using EduScope.Application.Interfaces;
using EduScope.Contracts.Auth;
using EduScope.Contracts.Common;
using EduScope.Contracts.Notifications;
using EduScope.Contracts.Quality;
using EduScope.Contracts.Tasks;
using EduScope.Domain.Entities.Notifications;
using EduScope.Domain.Entities.Quality;
using EduScope.Domain.Entities.Tasks;
using EduScope.Domain.Enums;
using EduScope.Infrastructure.Persistence;
using EduScope.Infrastructure.Services.Notifications;
using EduScope.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace EduScope.IntegrationTests;

[Collection(EduScopeTestCollection.Name)]
public class Phase81NotificationsIntegrationTests : IClassFixture<EduScopeApiTestFactory>
{
    private readonly EduScopeApiTestFactory _factory;
    private readonly HttpClient _client;

    public Phase81NotificationsIntegrationTests(EduScopeApiTestFactory factory)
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

    private async Task<T> GetApiAsync<T>(string url, string token)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var resp = await _client.SendAsync(req);
        resp.EnsureSuccessStatusCode();
        var body = await resp.Content.ReadFromJsonAsync<ApiResponse<T>>();
        return body!.Data!;
    }

    private async Task<HttpResponseMessage> PostApiAsync(string url, string token, object? payload = null)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (payload != null)
            req.Content = JsonContent.Create(payload);
        return await _client.SendAsync(req);
    }

    private async Task<HttpResponseMessage> PutApiAsync(string url, string token, object payload)
    {
        using var req = new HttpRequestMessage(HttpMethod.Put, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        req.Content = JsonContent.Create(payload);
        return await _client.SendAsync(req);
    }

    private async Task<HttpResponseMessage> GetRawAsync(string url, string token)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await _client.SendAsync(req);
    }

    [Fact]
    public async Task EndToEnd_Assignment_TwoTierReview_ManualRelease_And_Confidentiality()
    {
        var principalToken = await GetTokenAsync("nadia@greenfield.edu.pk");
        var srCoordToken = await GetTokenAsync("farah@greenfield.edu.pk");
        var coordToken = await GetTokenAsync("sana@greenfield.edu.pk");
        var teacherToken = await GetTokenAsync("ayesha@greenfield.edu.pk");
        var beaconCoordToken = await GetTokenAsync("coordinator@beacon.edu.pk");
        var adminToken = await GetTokenAsync("admin@eduscope.app", "Admin@123!");

        Guid schoolId;
        Guid branchId;
        Guid templateId;
        Guid coordId;
        Guid usmanId;
        Guid teacherId;
        Guid sessionId;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var coord = await db.DomainUsers.FirstAsync(u => u.Email == "sana@greenfield.edu.pk");
            var coordTenantId = await db.UserTenantMemberships.IgnoreQueryFilters()
                .Where(m => m.UserId == coord.Id && !m.IsDeleted)
                .Select(m => m.TenantId)
                .FirstAsync();
            var usman = await db.DomainUsers.FirstAsync(u => u.Email == "usman@greenfield.edu.pk");
            var teacher = await db.DomainUsers.FirstAsync(u => u.Email == "ayesha@greenfield.edu.pk");
            var school = await db.Schools.IgnoreQueryFilters().FirstAsync(s => s.TenantId == coordTenantId && !s.IsDeleted);
            var branch = await db.Branches.IgnoreQueryFilters()
                .Where(b => b.SchoolId == school.Id && !b.IsDeleted && b.IsActive)
                .OrderBy(b => b.CreatedAtUtc)
                .FirstAsync();
            var tmpl = await db.AssessmentTemplates.IgnoreQueryFilters()
                .FirstAsync(t => t.TenantId == coordTenantId && t.TargetType == AssessmentTargetType.Teacher && t.TemplateType == TemplateType.Assessment && !t.IsDeleted);
            var session = await db.AcademicSessions.IgnoreQueryFilters()
                .Where(s => s.BranchId == branch.Id && !s.IsDeleted && !s.IsClosed)
                .OrderByDescending(s => s.IsCurrent)
                .ThenBy(s => s.CreatedAtUtc)
                .FirstAsync();

            // Configure TwoTier + ManualRelease for this test
            school.ApprovalMode = ApprovalMode.TwoTier;
            school.ObservationReleaseMode = ObservationReleaseMode.ManualRelease;
            await db.SaveChangesAsync();

            schoolId = school.Id;
            branchId = branch.Id;
            templateId = tmpl.Id;
            coordId = coord.Id;
            usmanId = usman.Id;
            teacherId = teacher.Id;
            sessionId = session.Id;
        }

        try
        {
            var localToday = DateTime.UtcNow.AddHours(5).Date;
            // 1. Create Assignment Plan with immediate occurrence -> notifies Sana (Coordinator)
            var createResp = await PostApiAsync("/api/v1/assessment-assignments", principalToken, new CreateAssignmentPlanRequest
            {
                TemplateId = templateId,
                AssigneeUserId = coordId,
                TargetType = "Teacher",
                TargetTeacherUserId = teacherId,
                AcademicSessionId = sessionId,
                BranchId = branchId,
                Title = "P81 Notification Observation",
                Frequency = "OneTime",
                StartDate = localToday,
                DueDaysOffset = 2,
                GenerateImmediateOccurrence = true
            });
            createResp.EnsureSuccessStatusCode();
            var planDto = (await createResp.Content.ReadFromJsonAsync<ApiResponse<AssignmentPlanDto>>())!.Data!;

            var coordNotifs = await GetApiAsync<NotificationListResponse>("/api/v1/notifications?filter=unread&pageSize=20", coordToken);
            var assignedNotif = coordNotifs.Items.FirstOrDefault(n => n.Type == NotificationType.AssignmentCreated && n.Title == "New assessment assigned");
            Assert.NotNull(assignedNotif);

            // 2. Reassign plan -> notifies Usman (new coordinator)
            var reassignResp = await PostApiAsync($"/api/v1/assessment-assignments/{planDto.Id}/reassign", principalToken, new ReassignCoordinatorRequest
            {
                NewAssigneeUserId = usmanId,
                UpdateScheduledOccurrences = true
            });
            reassignResp.EnsureSuccessStatusCode();

            var usmanToken = await GetTokenAsync("usman@greenfield.edu.pk");
            var usmanNotifs = await GetApiAsync<NotificationListResponse>("/api/v1/notifications?filter=unread&pageSize=20", usmanToken);
            Assert.Contains(usmanNotifs.Items, n => n.Type == NotificationType.AssignmentReassigned);

            // Find occurrence & instance
            Guid occurrenceId;
            Guid instanceId;
            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
                var occ = await db.TaskOccurrences.IgnoreQueryFilters().FirstAsync(o => o.AssignmentPlanId == planDto.Id);
                var inst = await db.AssessmentInstances.IgnoreQueryFilters().FirstAsync(a => a.TaskOccurrenceId == occ.Id);
                occurrenceId = occ.Id;
                instanceId = inst.Id;
            }

            // 3. Submit assessment by Usman -> notifies Tier 1 (Farah), NOT Principal (Nadia) yet!
            List<SaveResponseInput> responses;
            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
                var inst = await db.AssessmentInstances.IgnoreQueryFilters().FirstAsync(a => a.Id == instanceId);
                var criteria = await db.TemplateCriteria.IgnoreQueryFilters()
                    .Where(c => c.TemplateVersionId == inst.TemplateVersionId)
                    .ToListAsync();

                responses = criteria
                    .Where(c => c.ScoringMode != CriterionScoringMode.NoneGroup && c.ResponseType != CriterionResponseType.Informational)
                    .Select(c =>
                    {
                        bool isTextOrChoice = c.ResponseType is CriterionResponseType.RemarksOnly
                            or CriterionResponseType.ShortText
                            or CriterionResponseType.LongText
                            or CriterionResponseType.Choice
                            or CriterionResponseType.MultipleChoice;
                        decimal? score = isTextOrChoice
                            ? null
                            : (c.ResponseType == CriterionResponseType.YesNo ? 1m : Math.Min(c.MaxScore > 0 ? c.MaxScore : 5m, 4m));
                        return new SaveResponseInput
                        {
                            CriterionId = c.Id,
                            NumericScore = score,
                            StringValue = isTextOrChoice ? "Good delivery" : null,
                            Remarks = "Observed in class"
                        };
                    })
                    .ToList();
            }

            var submitResp = await PostApiAsync($"/api/v1/assessments/{instanceId}/submit", usmanToken, new SubmitAssessmentRequest
            {
                EvaluatorRemarks = "Submitted for P81",
                Responses = responses
            });
            Assert.True(submitResp.IsSuccessStatusCode, $"Submit failed ({submitResp.StatusCode}): {await submitResp.Content.ReadAsStringAsync()}");

            var srNotifs = await GetApiAsync<NotificationListResponse>("/api/v1/notifications?filter=unread&pageSize=20", srCoordToken);
            Assert.Contains(srNotifs.Items, n => n.Type == NotificationType.ReviewAwaitingAction && n.RelatedEntityId == instanceId);

            var principalBeforeTier1 = await GetApiAsync<NotificationListResponse>("/api/v1/notifications?filter=all&pageSize=50", principalToken);
            Assert.DoesNotContain(principalBeforeTier1.Items, n => n.Type == NotificationType.ReviewAwaitingAction && n.RelatedEntityId == instanceId);

            // 4. Tier 1 Return -> notifies Usman WITHOUT leaking internal return reason!
            const string secretReturnReason = "INTERNAL_CONFIDENTIAL_RETURN_REASON_XYZ";
            var returnResp = await PostApiAsync($"/api/v1/assessment-reviews/{instanceId}/return", srCoordToken, new ReturnAssessmentRequest
            {
                ReturnReason = secretReturnReason
            });
            returnResp.EnsureSuccessStatusCode();

            var usmanAfterReturn = await GetApiAsync<NotificationListResponse>("/api/v1/notifications?filter=unread&pageSize=20", usmanToken);
            var returnedNotif = usmanAfterReturn.Items.FirstOrDefault(n => n.Type == NotificationType.AssessmentReturned && n.RelatedEntityId == instanceId);
            Assert.NotNull(returnedNotif);
            Assert.DoesNotContain(secretReturnReason, returnedNotif!.Title, StringComparison.Ordinal);
            Assert.DoesNotContain(secretReturnReason, returnedNotif.Message, StringComparison.Ordinal);

            // 5. Resubmit by Usman -> Tier 1 Approve by Farah -> notifies Tier 2 (Nadia), excludes Farah!
            var resubmitResp = await PostApiAsync($"/api/v1/assessments/{instanceId}/submit", usmanToken, new SubmitAssessmentRequest
            {
                EvaluatorRemarks = "Resubmitted",
                Responses = responses
            });
            resubmitResp.EnsureSuccessStatusCode();

            var tier1ApproveResp = await PostApiAsync($"/api/v1/assessment-reviews/{instanceId}/approve", srCoordToken, new ApproveAssessmentRequest
            {
                Remarks = "Tier 1 internal note SECRET_T1"
            });
            tier1ApproveResp.EnsureSuccessStatusCode();

            var principalAfterTier1 = await GetApiAsync<NotificationListResponse>("/api/v1/notifications?filter=unread&pageSize=20", principalToken);
            Assert.Contains(principalAfterTier1.Items, n => n.Type == NotificationType.ReviewAwaitingAction && n.RelatedEntityId == instanceId);

            // 6. Tier 2 Final Approve by Nadia (ManualRelease mode) -> notifies Usman (Approved), MUST NOT notify Ayesha (Teacher)!
            var tier2ApproveResp = await PostApiAsync($"/api/v1/assessment-reviews/{instanceId}/approve", principalToken, new ApproveAssessmentRequest
            {
                Remarks = "Final internal note SECRET_T2"
            });
            tier2ApproveResp.EnsureSuccessStatusCode();

            var usmanApproved = await GetApiAsync<NotificationListResponse>("/api/v1/notifications?filter=unread&pageSize=20", usmanToken);
            var approvedNotif = usmanApproved.Items.FirstOrDefault(n => n.Type == NotificationType.AssessmentApproved && n.RelatedEntityId == instanceId);
            Assert.NotNull(approvedNotif);
            Assert.DoesNotContain("SECRET_T2", approvedNotif!.Message, StringComparison.Ordinal);

            var teacherBeforeRelease = await GetApiAsync<NotificationListResponse>("/api/v1/notifications?filter=all&pageSize=50", teacherToken);
            Assert.DoesNotContain(teacherBeforeRelease.Items, n => n.RelatedEntityId == instanceId);

            // 7. Manual Release -> NOW notifies Ayesha (Teacher)!
            var releaseResp = await PostApiAsync($"/api/v1/observations/{instanceId}/release", principalToken);
            releaseResp.EnsureSuccessStatusCode();

            var teacherAfterRelease = await GetApiAsync<NotificationListResponse>("/api/v1/notifications?filter=unread&pageSize=20", teacherToken);
            var releasedNotif = teacherAfterRelease.Items.FirstOrDefault(n => n.Type == NotificationType.ObservationReleased && n.RelatedEntityId == instanceId);
            Assert.NotNull(releasedNotif);

            // 8. Security & Tenant Isolation checks on releasedNotif
            // Beacon coordinator cannot read or mark-read Greenfield teacher's notification -> 404
            var crossTenantMark = await PostApiAsync($"/api/v1/notifications/{releasedNotif!.Id}/read", beaconCoordToken);
            Assert.Equal(HttpStatusCode.NotFound, crossTenantMark.StatusCode);

            // Same-tenant another user (Usman) cannot mark-read or open Ayesha's notification -> 404
            var crossUserMark = await PostApiAsync($"/api/v1/notifications/{releasedNotif.Id}/read", usmanToken);
            Assert.Equal(HttpStatusCode.NotFound, crossUserMark.StatusCode);

            var crossUserOpen = await GetRawAsync($"/api/v1/notifications/{releasedNotif.Id}/open", usmanToken);
            Assert.Equal(HttpStatusCode.NotFound, crossUserOpen.StatusCode);

            // PlatformAdmin does NOT see tenant users' notifications
            var adminNotifs = await GetApiAsync<NotificationListResponse>("/api/v1/notifications?filter=all&pageSize=50", adminToken);
            Assert.DoesNotContain(adminNotifs.Items, n => n.Id == releasedNotif.Id);

            // 9. Reauthorization check: if observation is unreleased, /open must deny (403)
            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
                var inst = await db.AssessmentInstances.IgnoreQueryFilters().FirstAsync(a => a.Id == instanceId);
                inst.IsReleased = false;
                await db.SaveChangesAsync();
            }

            var revokedOpen = await GetRawAsync($"/api/v1/notifications/{releasedNotif.Id}/open", teacherToken);
            Assert.Equal(HttpStatusCode.Forbidden, revokedOpen.StatusCode);

            // Restore release & verify /open succeeds and marks read
            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
                var inst = await db.AssessmentInstances.IgnoreQueryFilters().FirstAsync(a => a.Id == instanceId);
                inst.IsReleased = true;
                await db.SaveChangesAsync();
            }

            var validOpen = await GetApiAsync<NotificationOpenResolutionDto>($"/api/v1/notifications/{releasedNotif.Id}/open", teacherToken);
            Assert.True(validOpen.Authorized);
            Assert.Equal($"/observations/{instanceId}", validOpen.DestinationUrl);
        }
        finally
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var school = await db.Schools.IgnoreQueryFilters().FirstAsync(s => s.Id == schoolId);
            school.ApprovalMode = ApprovalMode.SingleTier;
            school.ObservationReleaseMode = ObservationReleaseMode.AutoOnApproval;
            await db.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task CorrectiveActions_Lifecycle_Notifications_And_Confidentiality()
    {
        var principalToken = await GetTokenAsync("nadia@greenfield.edu.pk");
        var coordToken = await GetTokenAsync("sana@greenfield.edu.pk");

        Guid sanaId;
        Guid branchId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var sana = await db.DomainUsers.FirstAsync(u => u.Email == "sana@greenfield.edu.pk");
            var sanaTenantId = await db.UserTenantMemberships.IgnoreQueryFilters()
                .Where(m => m.UserId == sana.Id && !m.IsDeleted)
                .Select(m => m.TenantId)
                .FirstAsync();
            var branch = await db.Branches.IgnoreQueryFilters()
                .Where(b => b.TenantId == sanaTenantId && !b.IsDeleted && b.IsActive)
                .OrderBy(b => b.CreatedAtUtc)
                .FirstAsync();
            sanaId = sana.Id;
            branchId = branch.Id;
        }

        var localToday = DateTime.UtcNow.AddHours(5).Date;
        var createResp = await PostApiAsync("/api/v1/corrective-actions", principalToken, new CreateCorrectiveActionRequest
        {
            Title = "P81 Notebook Follow-up",
            Description = "Verify weekly notebook checks",
            AssignedToUserId = sanaId,
            BranchId = branchId,
            Priority = ActionPriority.High,
            DueDate = localToday.AddDays(3)
        });
        createResp.EnsureSuccessStatusCode();
        var action = (await createResp.Content.ReadFromJsonAsync<ApiResponse<CorrectiveActionDetailDto>>())!.Data!;

        var sanaNotifs = await GetApiAsync<NotificationListResponse>("/api/v1/notifications?filter=unread&pageSize=20", coordToken);
        Assert.Contains(sanaNotifs.Items, n => n.Type == NotificationType.CorrectiveActionAssigned && n.RelatedEntityId == action.Id);

        // Submit for verification -> notifies supervisors (Nadia)
        var submitResp = await PostApiAsync($"/api/v1/corrective-actions/{action.Id}/submit", coordToken, new SubmitCorrectiveActionRequest
        {
            Notes = "Completed all notebook checks"
        });
        submitResp.EnsureSuccessStatusCode();

        var principalNotifs = await GetApiAsync<NotificationListResponse>("/api/v1/notifications?filter=unread&pageSize=20", principalToken);
        Assert.Contains(principalNotifs.Items, n => n.Type == NotificationType.CorrectiveActionSubmitted && n.RelatedEntityId == action.Id);

        // Return for work -> notifies Sana without leaking reason
        const string secretCaReason = "SECRET_CA_RETURN_NOTE_999";
        var returnResp = await PostApiAsync($"/api/v1/corrective-actions/{action.Id}/return", principalToken, new ReturnCorrectiveActionRequest
        {
            Reason = secretCaReason
        });
        returnResp.EnsureSuccessStatusCode();

        var sanaReturned = await GetApiAsync<NotificationListResponse>("/api/v1/notifications?filter=unread&pageSize=20", coordToken);
        var caRetNotif = sanaReturned.Items.FirstOrDefault(n => n.Type == NotificationType.CorrectiveActionReturned && n.RelatedEntityId == action.Id);
        Assert.NotNull(caRetNotif);
        Assert.DoesNotContain(secretCaReason, caRetNotif!.Message, StringComparison.Ordinal);

        // Resubmit & Verify/Close -> notifies Sana
        var resubmitResp = await PostApiAsync($"/api/v1/corrective-actions/{action.Id}/submit", coordToken, new SubmitCorrectiveActionRequest
        {
            Notes = "Updated per feedback"
        });
        resubmitResp.EnsureSuccessStatusCode();

        var verifyResp = await PostApiAsync($"/api/v1/corrective-actions/{action.Id}/verify", principalToken, new VerifyCorrectiveActionRequest
        {
            Remarks = "Verified"
        });
        verifyResp.EnsureSuccessStatusCode();

        var sanaVerified = await GetApiAsync<NotificationListResponse>("/api/v1/notifications?filter=unread&pageSize=20", coordToken);
        Assert.Contains(sanaVerified.Items, n => n.Type == NotificationType.CorrectiveActionVerified && n.RelatedEntityId == action.Id);
    }

    [Fact]
    public async Task InactiveUser_Exclusion_Pagination_And_MarkAllRead()
    {
        var teacherToken = await GetTokenAsync("bilal@greenfield.edu.pk");

        Guid tenantId;
        Guid schoolId;
        Guid branchId;
        Guid bilalId;
        Guid hinaId;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var bilal = await db.DomainUsers.FirstAsync(u => u.Email == "bilal@greenfield.edu.pk");
            var hina = await db.DomainUsers.FirstAsync(u => u.Email == "hina@greenfield.edu.pk");
            var bilalTenantId = await db.UserTenantMemberships.IgnoreQueryFilters()
                .Where(m => m.UserId == bilal.Id && !m.IsDeleted)
                .Select(m => m.TenantId)
                .FirstAsync();
            var bilalIdentity = await db.Users.FirstAsync(u => u.Id == bilal.Id);
            var branch = await db.Branches.IgnoreQueryFilters()
                .Where(b => b.TenantId == bilalTenantId &&
                            (!bilalIdentity.CurrentBranchId.HasValue || b.Id == bilalIdentity.CurrentBranchId.Value) &&
                            !b.IsDeleted && b.IsActive)
                .OrderBy(b => b.CreatedAtUtc)
                .FirstAsync();
            tenantId = bilalTenantId;
            schoolId = branch.SchoolId;
            branchId = branch.Id;
            bilalId = bilal.Id;
            hinaId = hina.Id;

            // Temporarily deactivate Hina
            var hinaIdentity = await db.Users.FirstAsync(u => u.Id == hinaId);
            hinaIdentity.IsActive = false;
            await db.SaveChangesAsync();

            var dispatcher = scope.ServiceProvider.GetRequiredService<INotificationDispatcher>();

            // Enqueue 5 notifications for Bilal + attempt 1 for inactive Hina
            for (int i = 1; i <= 5; i++)
            {
                await dispatcher.EnqueueAsync(new NotificationDispatchRequest
                {
                    TenantId = tenantId,
                    SchoolId = schoolId,
                    BranchId = branchId,
                    RecipientUserIds = new[] { bilalId, hinaId },
                    Type = NotificationType.AssignmentCreated,
                    Title = $"Paginated Alert {i}",
                    Message = $"Alert message {i}",
                    DestinationUrl = "/tasks",
                    EventKeyPrefix = $"p81-page-test:{Guid.NewGuid():N}:{i}"
                });
            }
            await db.SaveChangesAsync();

            // Inactive Hina must NOT have received any of these notifications
            var hinaCount = await db.Notifications.IgnoreQueryFilters()
                .CountAsync(n => n.RecipientUserId == hinaId && n.Title.StartsWith("Paginated Alert"));
            Assert.Equal(0, hinaCount);

            // Restore Hina
            hinaIdentity.IsActive = true;
            await db.SaveChangesAsync();
        }

        // Pagination check (pageSize = 2)
        var page1 = await GetApiAsync<NotificationListResponse>("/api/v1/notifications?filter=unread&page=1&pageSize=2", teacherToken);
        Assert.Equal(2, page1.Items.Count);
        Assert.True(page1.TotalCount >= 5);
        Assert.True(page1.TotalPages >= 3);

        // Mark all as read
        var markAllResp = await PostApiAsync("/api/v1/notifications/read-all", teacherToken);
        markAllResp.EnsureSuccessStatusCode();

        var unreadCount = await GetApiAsync<int>("/api/v1/notifications/unread-count", teacherToken);
        Assert.Equal(0, unreadCount);
    }

    [Fact]
    public async Task Outbox_Retry_PermanentFailure_ConcurrentClaim_And_RestartRecovery()
    {
        Guid tenantId;
        Guid schoolId;
        Guid branchId;
        Guid userId;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var user = await db.DomainUsers.FirstAsync(u => u.Email == "sana@greenfield.edu.pk");
            var userTenantId = await db.UserTenantMemberships.IgnoreQueryFilters()
                .Where(m => m.UserId == user.Id && !m.IsDeleted)
                .Select(m => m.TenantId)
                .FirstAsync();
            var branch = await db.Branches.IgnoreQueryFilters().FirstAsync(b => b.TenantId == userTenantId);
            tenantId = userTenantId;
            schoolId = branch.SchoolId;
            branchId = branch.Id;
            userId = user.Id;

            // Insert two pending outbox items: one fresh, one with expired Processing lease (simulating crash)
            var now = DateTime.UtcNow;
            db.NotificationOutboxMessages.Add(new NotificationOutboxMessage
            {
                TenantId = tenantId,
                SchoolId = schoolId,
                BranchId = branchId,
                RecipientUserId = userId,
                Channel = NotificationChannel.Email,
                Type = NotificationType.AssignmentCreated,
                Subject = "Outbox Retry Test",
                BodyText = "Body",
                EventKey = $"outbox-retry:{Guid.NewGuid():N}",
                Status = NotificationDeliveryState.Pending,
                AttemptCount = 0,
                MaxAttempts = 2,
                NextAttemptAtUtc = now.AddMinutes(-1)
            });

            db.NotificationOutboxMessages.Add(new NotificationOutboxMessage
            {
                TenantId = tenantId,
                SchoolId = schoolId,
                BranchId = branchId,
                RecipientUserId = userId,
                Channel = NotificationChannel.Email,
                Type = NotificationType.AssignmentCreated,
                Subject = "Outbox Crash Recovery Test",
                BodyText = "Body",
                EventKey = $"outbox-crash:{Guid.NewGuid():N}",
                Status = NotificationDeliveryState.Processing,
                LockedUntilUtc = now.AddMinutes(-5),
                LockedByInstance = "dead-instance",
                AttemptCount = 0,
                MaxAttempts = 3,
                NextAttemptAtUtc = now.AddMinutes(-5)
            });

            await db.SaveChangesAsync();
        }

        // 1. Test retryable failure -> FailedRetryable, then permanent failure -> FailedPermanent
        var failingSender = new FakeEmailSender(succeed: false, retryable: true);
        var emailOpts = Options.Create(new NotificationEmailOptions { Enabled = true, Provider = "Fake", MaxAttempts = 2, BaseBackoffSeconds = 5, MaxBackoffSeconds = 30 });
        var bgOpts = Options.Create(new NotificationBackgroundOptions { Enabled = true, LeaseDurationSeconds = 60 });

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var processor = new NotificationOutboxProcessor(
                db,
                failingSender,
                new StaticOptionsMonitor<NotificationEmailOptions>(emailOpts.Value),
                new StaticOptionsMonitor<NotificationBackgroundOptions>(bgOpts.Value),
                NullLogger<NotificationOutboxProcessor>.Instance);

            int processed = await processor.ProcessPendingBatchAsync(50);
            Assert.True(processed >= 2);

            var retryMsg = await db.NotificationOutboxMessages.IgnoreQueryFilters()
                .FirstAsync(m => m.Subject == "Outbox Retry Test");
            Assert.Equal(NotificationDeliveryState.FailedRetryable, retryMsg.Status);
            Assert.Equal(1, retryMsg.AttemptCount);
            Assert.DoesNotContain("SECRET_TOKEN", retryMsg.LastErrorSafe ?? string.Empty);

            // Force NextAttemptAtUtc to past and run again -> hits MaxAttempts=2 -> FailedPermanent
            retryMsg.NextAttemptAtUtc = DateTime.UtcNow.AddSeconds(-1);
            await db.SaveChangesAsync();

            await processor.ProcessPendingBatchAsync(50);
            await db.Entry(retryMsg).ReloadAsync();
            Assert.Equal(NotificationDeliveryState.FailedPermanent, retryMsg.Status);
            Assert.Equal(2, retryMsg.AttemptCount);
        }

        // 2. Concurrent claim test on a fresh Pending item
        Guid concurrentId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var msg = new NotificationOutboxMessage
            {
                TenantId = tenantId,
                SchoolId = schoolId,
                BranchId = branchId,
                RecipientUserId = userId,
                Channel = NotificationChannel.Email,
                Type = NotificationType.AssignmentCreated,
                Subject = "Concurrent Outbox Test",
                BodyText = "Body",
                EventKey = $"outbox-concurrent:{Guid.NewGuid():N}",
                Status = NotificationDeliveryState.Pending,
                AttemptCount = 0,
                MaxAttempts = 3,
                NextAttemptAtUtc = DateTime.UtcNow.AddMinutes(-1)
            };
            db.NotificationOutboxMessages.Add(msg);
            await db.SaveChangesAsync();
            concurrentId = msg.Id;
        }

        var countingSender = new FakeEmailSender(succeed: true, retryable: false);
        using var scope1 = _factory.Services.CreateScope();
        using var scope2 = _factory.Services.CreateScope();
        var proc1 = new NotificationOutboxProcessor(
            scope1.ServiceProvider.GetRequiredService<EduScopeDbContext>(),
            countingSender,
            new StaticOptionsMonitor<NotificationEmailOptions>(emailOpts.Value),
            new StaticOptionsMonitor<NotificationBackgroundOptions>(bgOpts.Value),
            NullLogger<NotificationOutboxProcessor>.Instance);
        var proc2 = new NotificationOutboxProcessor(
            scope2.ServiceProvider.GetRequiredService<EduScopeDbContext>(),
            countingSender,
            new StaticOptionsMonitor<NotificationEmailOptions>(emailOpts.Value),
            new StaticOptionsMonitor<NotificationBackgroundOptions>(bgOpts.Value),
            NullLogger<NotificationOutboxProcessor>.Instance);

        await Task.WhenAll(proc1.ProcessPendingBatchAsync(50), proc2.ProcessPendingBatchAsync(50));

        using (var verifyScope = _factory.Services.CreateScope())
        {
            var db = verifyScope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var msg = await db.NotificationOutboxMessages.IgnoreQueryFilters().FirstAsync(m => m.Id == concurrentId);
            Assert.Equal(NotificationDeliveryState.Delivered, msg.Status);
            Assert.Equal(1, msg.AttemptCount);
        }
    }

    [Fact]
    public async Task ScheduledReminderService_EnqueuesOncePerWindow_AndExcludesCompleted()
    {
        Guid tenantId;
        Guid schoolId;
        Guid branchId;
        Guid sanaId;
        Guid tmplVerId;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var sana = await db.DomainUsers.FirstAsync(u => u.Email == "sana@greenfield.edu.pk");
            var sanaTenantId = await db.UserTenantMemberships.IgnoreQueryFilters()
                .Where(m => m.UserId == sana.Id && !m.IsDeleted)
                .Select(m => m.TenantId)
                .FirstAsync();
            var branch = await db.Branches.IgnoreQueryFilters()
                .Where(b => b.TenantId == sanaTenantId && !b.IsDeleted && b.IsActive)
                .OrderBy(b => b.CreatedAtUtc)
                .FirstAsync();
            var tmplVer = await db.TemplateVersions.IgnoreQueryFilters().FirstAsync(v => v.TenantId == sanaTenantId);

            tenantId = sanaTenantId;
            schoolId = branch.SchoolId;
            branchId = branch.Id;
            sanaId = sana.Id;
            tmplVerId = tmplVer.Id;

            var localToday = DateTime.UtcNow.AddHours(5).Date;

            // Overdue TaskOccurrence
            db.TaskOccurrences.Add(new TaskOccurrence
            {
                TenantId = tenantId,
                SchoolId = schoolId,
                BranchId = branchId,
                TemplateVersionId = tmplVerId,
                AssigneeUserId = sanaId,
                AssigneeName = sana.FullName,
                Title = "P81 Overdue Reminder Task",
                TargetName = "Grade 7-A",
                TargetType = AssessmentTargetType.Class,
                ScheduledDate = localToday.AddDays(-3),
                DueDate = localToday.AddDays(-1),
                Status = TaskOccurrenceStatus.Scheduled,
                IdempotencyKey = $"p81-rem-occ:{Guid.NewGuid():N}"
            });

            // Approved TaskOccurrence with past due date (must be EXCLUDED)
            db.TaskOccurrences.Add(new TaskOccurrence
            {
                TenantId = tenantId,
                SchoolId = schoolId,
                BranchId = branchId,
                TemplateVersionId = tmplVerId,
                AssigneeUserId = sanaId,
                AssigneeName = sana.FullName,
                Title = "P81 Completed Task Excluded",
                TargetName = "Grade 7-B",
                TargetType = AssessmentTargetType.Class,
                ScheduledDate = localToday.AddDays(-4),
                DueDate = localToday.AddDays(-2),
                Status = TaskOccurrenceStatus.Approved,
                IdempotencyKey = $"p81-rem-occ-done:{Guid.NewGuid():N}"
            });

            // Due-tomorrow CorrectiveAction
            db.CorrectiveActions.Add(new CorrectiveAction
            {
                TenantId = tenantId,
                SchoolId = schoolId,
                BranchId = branchId,
                Title = "P81 CA Due Tomorrow",
                Description = "Action due tomorrow",
                AssignedToUserId = sanaId,
                AssignedToName = sana.FullName,
                CreatedByUserId = sanaId,
                CreatedByName = sana.FullName,
                Status = ActionStatus.Open,
                DueDate = localToday.AddDays(1)
            });

            await db.SaveChangesAsync();

            var reminderSvc = scope.ServiceProvider.GetRequiredService<INotificationReminderService>();
            await reminderSvc.ScanAndEnqueueRemindersAsync();
            await reminderSvc.ScanAndEnqueueRemindersAsync(); // Second run in same window must NOT duplicate!

            var overdueNotifs = await db.Notifications.IgnoreQueryFilters()
                .Where(n => n.RecipientUserId == sanaId &&
                            n.Type == NotificationType.AssignmentOverdue &&
                            n.Message.Contains("P81 Overdue Reminder Task"))
                .ToListAsync();
            Assert.Single(overdueNotifs);

            var excludedNotifs = await db.Notifications.IgnoreQueryFilters()
                .Where(n => n.RecipientUserId == sanaId &&
                            n.Message.Contains("P81 Completed Task Excluded"))
                .ToListAsync();
            Assert.Empty(excludedNotifs);

            var caDueNotifs = await db.Notifications.IgnoreQueryFilters()
                .Where(n => n.RecipientUserId == sanaId &&
                            n.Type == NotificationType.CorrectiveActionDueSoon &&
                            n.Message.Contains("P81 CA Due Tomorrow"))
                .ToListAsync();
            Assert.Single(caDueNotifs);
        }
    }

    private static List<TaskCriterionDto> FlattenCriteria(IEnumerable<TaskCriterionDto> nodes)
    {
        var list = new List<TaskCriterionDto>();
        foreach (var node in nodes)
        {
            list.Add(node);
            if (node.Children != null && node.Children.Count > 0)
                list.AddRange(FlattenCriteria(node.Children));
        }
        return list;
    }

    private sealed class FakeEmailSender : INotificationEmailSender
    {
        private readonly bool _succeed;
        private readonly bool _retryable;

        public FakeEmailSender(bool succeed, bool retryable)
        {
            _succeed = succeed;
            _retryable = retryable;
        }

        public Task<EmailSendResult> SendAsync(NotificationEmailMessage message, CancellationToken ct = default)
        {
            if (_succeed)
            {
                return Task.FromResult(new EmailSendResult
                {
                    Succeeded = true,
                    ProviderMessageId = $"fake:{Guid.NewGuid():N}"
                });
            }

            return Task.FromResult(new EmailSendResult
            {
                Succeeded = false,
                IsRetryable = _retryable,
                FailureCategory = NotificationFailureCategory.TransientNetwork,
                SafeErrorMessage = "Simulated transient failure token=SECRET_TOKEN"
            });
        }
    }

    private sealed class StaticOptionsMonitor<T> : IOptionsMonitor<T>
    {
        public StaticOptionsMonitor(T value) => CurrentValue = value;
        public T CurrentValue { get; }
        public T Get(string? name) => CurrentValue;
        public IDisposable? OnChange(Action<T, string?> listener) => null;
    }
}
