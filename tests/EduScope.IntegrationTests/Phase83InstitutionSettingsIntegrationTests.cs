using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using EduScope.Application.Interfaces;
using EduScope.Contracts.Auth;
using EduScope.Contracts.Common;
using EduScope.Contracts.Tenancy;
using EduScope.Domain.Entities.Assessments;
using EduScope.Domain.Entities.Tasks;
using EduScope.Domain.Enums;
using EduScope.Infrastructure.Persistence;
using EduScope.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EduScope.IntegrationTests;

[Collection(EduScopeTestCollection.Name)]
public class Phase83InstitutionSettingsIntegrationTests : IClassFixture<EduScopeApiTestFactory>
{
    private readonly EduScopeApiTestFactory _factory;
    private readonly HttpClient _client;

    private static readonly byte[] ValidPng = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D];

    public Phase83InstitutionSettingsIntegrationTests(EduScopeApiTestFactory factory)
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

    private async Task<Guid> GetPrimarySchoolIdAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
        var sana = await db.Users.IgnoreQueryFilters().FirstAsync(u => u.Email == "sana@greenfield.edu.pk");
        return sana.CurrentSchoolId!.Value;
    }

    [Fact]
    public async Task Settings_AuthorizationMatrix_EnforcesRoleAndSchoolScope()
    {
        var schoolId = await GetPrimarySchoolIdAsync();
        var principalToken = await GetTokenAsync("nadia@greenfield.edu.pk");
        var schoolAdminToken = await GetTokenAsync("zoya@greenfield.edu.pk");
        var coordToken = await GetTokenAsync("sana@greenfield.edu.pk");
        var teacherToken = await GetTokenAsync("ayesha@greenfield.edu.pk");
        var otherTenantToken = await GetTokenAsync("coordinator@beacon.edu.pk");

        // Principal can read & edit
        using (var req = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/schools/{schoolId}/settings"))
        {
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
            var resp = await _client.SendAsync(req);
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
            var dto = (await resp.Content.ReadFromJsonAsync<ApiResponse<SchoolSettingsDto>>())!.Data!;
            Assert.True(dto.CanEdit);
            Assert.Equal("SingleTier", dto.ApprovalMode);
            Assert.Equal("AutoOnApproval", dto.ObservationReleaseMode);
        }

        // SchoolAdmin can read (CanEdit == false), but cannot modify
        using (var req = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/schools/{schoolId}/settings"))
        {
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", schoolAdminToken);
            var resp = await _client.SendAsync(req);
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
            var dto = (await resp.Content.ReadFromJsonAsync<ApiResponse<SchoolSettingsDto>>())!.Data!;
            Assert.False(dto.CanEdit);
        }
        using (var req = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/schools/{schoolId}/profile"))
        {
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", schoolAdminToken);
            req.Content = JsonContent.Create(new UpdateSchoolProfileRequest("Hijacked", null, null, null, "UTC"));
            var resp = await _client.SendAsync(req);
            Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
        }

        // Coordinator & Teacher cannot read or modify settings
        foreach (var tok in new[] { coordToken, teacherToken, otherTenantToken })
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/schools/{schoolId}/settings");
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tok);
            var resp = await _client.SendAsync(req);
            Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
        }
    }

    [Fact]
    public async Task Settings_ProfileLogoDeadlinesNotifications_PersistAndAuditCorrectly()
    {
        var schoolId = await GetPrimarySchoolIdAsync();
        var principalToken = await GetTokenAsync("nadia@greenfield.edu.pk");

        // Snapshot original settings to restore in finally
        SchoolSettingsDto original;
        using (var req = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/schools/{schoolId}/settings"))
        {
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
            var resp = await _client.SendAsync(req);
            resp.EnsureSuccessStatusCode();
            original = (await resp.Content.ReadFromJsonAsync<ApiResponse<SchoolSettingsDto>>())!.Data!;
        }

        try
        {
            // 1. Update profile
            using (var req = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/schools/{schoolId}/profile"))
            {
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
                req.Content = JsonContent.Create(new UpdateSchoolProfileRequest(
                    original.Name,
                    "admin@greenfield.edu.pk",
                    "+92-42-111-222",
                    "123 Campus Road, Lahore",
                    "Pakistan Standard Time"));
                var resp = await _client.SendAsync(req);
                Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
            }

            // 2. Upload valid PNG logo & reject .exe logo
            using (var badReq = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/schools/{schoolId}/logo"))
            {
                badReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
                var form = new MultipartFormDataContent();
                var exe = new ByteArrayContent([0x4D, 0x5A, 0x90, 0x00]);
                exe.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
                form.Add(exe, "file", "bad.exe");
                badReq.Content = form;
                var badResp = await _client.SendAsync(badReq);
                Assert.Equal(HttpStatusCode.BadRequest, badResp.StatusCode);
            }

            using (var logoReq = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/schools/{schoolId}/logo"))
            {
                logoReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
                var form = new MultipartFormDataContent();
                var png = new ByteArrayContent(ValidPng);
                png.Headers.ContentType = new MediaTypeHeaderValue("image/png");
                form.Add(png, "file", "school-crest.png");
                logoReq.Content = form;
                var logoResp = await _client.SendAsync(logoReq);
                Assert.Equal(HttpStatusCode.OK, logoResp.StatusCode);
                var dto = (await logoResp.Content.ReadFromJsonAsync<ApiResponse<SchoolSettingsDto>>())!.Data!;
                Assert.NotNull(dto.LogoFileId);
            }

            // Stream logo with safe headers
            using (var dlReq = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/schools/{schoolId}/logo"))
            {
                dlReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
                var dlResp = await _client.SendAsync(dlReq);
                Assert.Equal(HttpStatusCode.OK, dlResp.StatusCode);
                Assert.Equal("nosniff", dlResp.Headers.GetValues("X-Content-Type-Options").FirstOrDefault());
            }

            // 3. Update deadlines & working days
            using (var req = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/schools/{schoolId}/deadlines-policy"))
            {
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
                req.Content = JsonContent.Create(new UpdateSchoolDeadlinesPolicyRequest(
                    4,
                    ["Mon", "Tue", "Wed", "Thu", "Fri"],
                    ["2026-12-25"]));
                var resp = await _client.SendAsync(req);
                Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
                var dto = (await resp.Content.ReadFromJsonAsync<ApiResponse<SchoolSettingsDto>>())!.Data!;
                Assert.Equal(4, dto.DefaultDueDaysOffset);
                Assert.Contains("2026-12-25", dto.Holidays);
            }

            // 4. Update notification & escalation policy
            using (var req = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/schools/{schoolId}/notification-policy"))
            {
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
                req.Content = JsonContent.Create(new UpdateSchoolNotificationPolicyRequest(
                    EnableDueTomorrowReminders: false,
                    EnableOverdueReminders: true,
                    EnableAcknowledgementReminders: true,
                    EnableCorrectiveActionReminders: true,
                    ReminderLeadDays: 2,
                    OverdueEscalationDays: 5,
                    EscalationRecipientRole: "Both"));
                var resp = await _client.SendAsync(req);
                Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
                var dto = (await resp.Content.ReadFromJsonAsync<ApiResponse<SchoolSettingsDto>>())!.Data!;
                Assert.False(dto.EnableDueTomorrowReminders);
                Assert.Equal(5, dto.OverdueEscalationDays);
                Assert.Equal("Both", dto.EscalationRecipientRole);
            }

            // Verify AuditLogs recorded all changes
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var actions = await db.AuditLogs.IgnoreQueryFilters().AsNoTracking()
                .Where(a => a.EntityId == schoolId.ToString() && a.Action.StartsWith("SchoolSettings."))
                .Select(a => a.Action)
                .ToListAsync();

            Assert.Contains("SchoolSettings.ProfileUpdated", actions);
            Assert.Contains("SchoolSettings.LogoUpdated", actions);
            Assert.Contains("SchoolSettings.DeadlinesUpdated", actions);
            Assert.Contains("SchoolSettings.NotificationsUpdated", actions);
        }
        finally
        {
            // Restore original settings
            using var req1 = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/schools/{schoolId}/profile");
            req1.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
            req1.Content = JsonContent.Create(new UpdateSchoolProfileRequest(
                original.Name, original.ContactEmail, original.ContactPhone, original.Address, original.TimeZoneId));
            await _client.SendAsync(req1);

            using var req2 = new HttpRequestMessage(HttpMethod.Delete, $"/api/v1/schools/{schoolId}/logo");
            req2.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
            await _client.SendAsync(req2);

            using var req3 = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/schools/{schoolId}/deadlines-policy");
            req3.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
            req3.Content = JsonContent.Create(new UpdateSchoolDeadlinesPolicyRequest(
                original.DefaultDueDaysOffset, original.WorkingDays, original.Holidays));
            await _client.SendAsync(req3);

            using var req4 = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/schools/{schoolId}/notification-policy");
            req4.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
            req4.Content = JsonContent.Create(new UpdateSchoolNotificationPolicyRequest(
                original.EnableDueTomorrowReminders,
                original.EnableOverdueReminders,
                original.EnableAcknowledgementReminders,
                original.EnableCorrectiveActionReminders,
                original.ReminderLeadDays,
                original.OverdueEscalationDays,
                original.EscalationRecipientRole));
            await _client.SendAsync(req4);
        }
    }

    [Fact]
    public async Task ReminderService_RespectsSchoolTogglesAndEscalationDeduplication()
    {
        var schoolId = await GetPrimarySchoolIdAsync();
        var principalToken = await GetTokenAsync("nadia@greenfield.edu.pk");

        Guid occId = Guid.Empty;
        try
        {
            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
                var sana = await db.Users.IgnoreQueryFilters().FirstAsync(u => u.Email == "sana@greenfield.edu.pk");
                var tv = await db.TemplateVersions.IgnoreQueryFilters()
                    .FirstAsync(v => v.TenantId == sana.CurrentTenantId && v.Status == TemplateStatus.Published);

                var occ = new TaskOccurrence
                {
                    TenantId = sana.CurrentTenantId!.Value,
                    SchoolId = schoolId,
                    BranchId = sana.CurrentBranchId!.Value,
                    TemplateVersionId = tv.Id,
                    AssigneeUserId = sana.Id,
                    TargetType = AssessmentTargetType.Teacher,
                    TargetId = sana.Id,
                    TargetName = "Escalation Test Teacher",
                    ScheduledDate = DateTime.UtcNow.Date.AddDays(-10),
                    DueDate = DateTime.UtcNow.Date.AddDays(-5),
                    Status = TaskOccurrenceStatus.Scheduled,
                    Title = "TSK-803 Escalation Check",
                    IdempotencyKey = Guid.NewGuid().ToString("N")
                };
                db.TaskOccurrences.Add(occ);
                await db.SaveChangesAsync();
                occId = occ.Id;
            }

            // Set OverdueEscalationDays = 3, EscalationRecipientRole = Principal
            using (var req = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/schools/{schoolId}/notification-policy"))
            {
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", principalToken);
                req.Content = JsonContent.Create(new UpdateSchoolNotificationPolicyRequest(
                    true, true, true, true, 1, 3, "Principal"));
                (await _client.SendAsync(req)).EnsureSuccessStatusCode();
            }

            using (var scope = _factory.Services.CreateScope())
            {
                var reminderSvc = scope.ServiceProvider.GetRequiredService<INotificationReminderService>();
                await reminderSvc.ScanAndEnqueueRemindersAsync();
                // Second scan must not duplicate escalation notifications
                await reminderSvc.ScanAndEnqueueRemindersAsync();

                var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
                var principal = await db.Users.IgnoreQueryFilters().FirstAsync(u => u.Email == "nadia@greenfield.edu.pk");
                var escalations = await db.Notifications.IgnoreQueryFilters()
                    .Where(n => n.RelatedEntityId == occId && n.RecipientUserId == principal.Id)
                    .ToListAsync();
                Assert.Single(escalations);
            }
        }
        finally
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var notifs = await db.Notifications.IgnoreQueryFilters().Where(n => n.RelatedEntityId == occId).ToListAsync();
            if (notifs.Count > 0) db.Notifications.RemoveRange(notifs);
            var outbox = await db.NotificationOutboxMessages.IgnoreQueryFilters()
                .Where(o => o.EventKey.Contains(occId.ToString("N")))
                .ToListAsync();
            if (outbox.Count > 0) db.NotificationOutboxMessages.RemoveRange(outbox);
            var occ = await db.TaskOccurrences.IgnoreQueryFilters().FirstOrDefaultAsync(o => o.Id == occId);
            if (occ != null) db.TaskOccurrences.Remove(occ);
            await db.SaveChangesAsync();
        }
    }
}
