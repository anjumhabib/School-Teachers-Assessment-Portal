using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using EduScope.Contracts.Academic;
using EduScope.Contracts.Audit;
using EduScope.Contracts.Auth;
using EduScope.Contracts.Common;
using EduScope.Contracts.Tenancy;
using EduScope.Domain.Entities.Audit;
using EduScope.Infrastructure.Persistence;
using EduScope.IntegrationTests.Infrastructure;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EduScope.IntegrationTests;

[Collection(EduScopeTestCollection.Name)]
public class Phase84AuditTrailAndSupportAccessIntegrationTests : IClassFixture<EduScopeApiTestFactory>
{
    private readonly EduScopeApiTestFactory _factory;
    private readonly HttpClient _client;

    public Phase84AuditTrailAndSupportAccessIntegrationTests(EduScopeApiTestFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    private async Task<(string Token, UserProfileDto User)> LoginAsync(string email, string password = "Password123!")
    {
        var resp = await _client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, password));
        resp.EnsureSuccessStatusCode();
        var body = await resp.Content.ReadFromJsonAsync<ApiResponse<LoginResponse>>();
        Assert.NotNull(body?.Data);
        return (body!.Data!.Token, body.Data.User);
    }

    private async Task<HttpResponseMessage> SendAuthorizedAsync(
        HttpMethod method,
        string url,
        string token,
        object? body = null,
        string? supportSessionId = null)
    {
        using var req = new HttpRequestMessage(method, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (!string.IsNullOrWhiteSpace(supportSessionId))
        {
            req.Headers.Add("X-Support-Session", supportSessionId);
        }
        if (body != null)
        {
            req.Content = JsonContent.Create(body);
        }
        return await _client.SendAsync(req);
    }

    [Fact]
    public async Task AppendOnly_EfCoreAndSqlTrigger_PreventUpdateAndDeleteOfAuditLogs()
    {
        var (token, user) = await LoginAsync("nadia@greenfield.edu.pk");
        Assert.NotNull(user.SchoolId);

        // Trigger a legitimate audit entry
        var updateResp = await SendAuthorizedAsync(
            HttpMethod.Put,
            $"/api/v1/schools/{user.SchoolId}/approval-policy",
            token,
            new UpdateSchoolApprovalPolicyRequest("TwoTier"));
        Assert.Equal(HttpStatusCode.OK, updateResp.StatusCode);

        Guid logId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var latest = await db.AuditLogs
                .OrderByDescending(a => a.TimestampUtc)
                .FirstAsync(a => a.Action == "SchoolSettings.ApprovalPolicyUpdated");
            logId = latest.Id;

            // 1. EF Core SaveChangesAsync must reject modification
            latest.Action = "Tampered.Action";
            await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());

            db.ChangeTracker.Clear();
            var toDelete = await db.AuditLogs.FirstAsync(a => a.Id == logId);
            db.AuditLogs.Remove(toDelete);
            await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());

            // 2. SQL Server trigger TR_AuditLogs_AppendOnly must reject raw SQL UPDATE and DELETE
            db.ChangeTracker.Clear();
            await Assert.ThrowsAsync<SqlException>(() =>
                db.Database.ExecuteSqlInterpolatedAsync($"UPDATE dbo.AuditLogs SET Action = 'SqlTampered' WHERE Id = {logId}"));

            await Assert.ThrowsAsync<SqlException>(() =>
                db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM dbo.AuditLogs WHERE Id = {logId}"));

            // Verify row remained intact
            var intact = await db.AuditLogs.AsNoTracking().FirstAsync(a => a.Id == logId);
            Assert.Equal("SchoolSettings.ApprovalPolicyUpdated", intact.Action);
        }

        // Restore approval policy back to SingleTier so other tests are unaffected
        await SendAuthorizedAsync(
            HttpMethod.Put,
            $"/api/v1/schools/{user.SchoolId}/approval-policy",
            token,
            new UpdateSchoolApprovalPolicyRequest("SingleTier"));
    }

    [Fact]
    public async Task AuditApi_DisallowsMutationEndpoints_AndEnforcesRoleAndTenantIsolation()
    {
        var (gfPrincipalToken, gfPrincipal) = await LoginAsync("nadia@greenfield.edu.pk");
        var (gfCoordinatorToken, _) = await LoginAsync("sana@greenfield.edu.pk");
        var (gfTeacherToken, _) = await LoginAsync("ayesha@greenfield.edu.pk");
        var (beaconOwnerToken, beaconOwner) = await LoginAsync("owner@beacon.edu.pk");

        // 1. Ordinary users cannot modify or delete audit logs via API
        var delResp = await SendAuthorizedAsync(HttpMethod.Delete, $"/api/v1/audit/{Guid.NewGuid()}", gfPrincipalToken);
        Assert.True(delResp.StatusCode == HttpStatusCode.MethodNotAllowed || delResp.StatusCode == HttpStatusCode.NotFound);

        var putResp = await SendAuthorizedAsync(HttpMethod.Put, $"/api/v1/audit/{Guid.NewGuid()}", gfPrincipalToken, new { });
        Assert.True(putResp.StatusCode == HttpStatusCode.MethodNotAllowed || putResp.StatusCode == HttpStatusCode.NotFound);

        // 2. Coordinator and Teacher are denied (403 Forbidden)
        var coordResp = await SendAuthorizedAsync(HttpMethod.Get, "/api/v1/audit", gfCoordinatorToken);
        Assert.Equal(HttpStatusCode.Forbidden, coordResp.StatusCode);

        var teacherResp = await SendAuthorizedAsync(HttpMethod.Get, "/api/v1/audit", gfTeacherToken);
        Assert.Equal(HttpStatusCode.Forbidden, teacherResp.StatusCode);

        // 3. Cross-tenant isolation: Greenfield Principal only sees Greenfield logs, never Beacon logs
        var gfAuditResp = await SendAuthorizedAsync(HttpMethod.Get, "/api/v1/audit?pageSize=50", gfPrincipalToken);
        Assert.Equal(HttpStatusCode.OK, gfAuditResp.StatusCode);
        var gfPage = (await gfAuditResp.Content.ReadFromJsonAsync<ApiResponse<AuditLogPageResponse>>())!.Data!;
        Assert.All(gfPage.Items, item => Assert.Equal(gfPrincipal.TenantId, item.TenantId));

        // 4. Greenfield Principal cannot filter by Beacon's SchoolId
        if (beaconOwner.SchoolId.HasValue)
        {
            var crossSchoolResp = await SendAuthorizedAsync(
                HttpMethod.Get,
                $"/api/v1/audit?schoolId={beaconOwner.SchoolId.Value}",
                gfPrincipalToken);
            Assert.Equal(HttpStatusCode.Forbidden, crossSchoolResp.StatusCode);
        }

        // Beacon Owner sees only Beacon tenant logs
        var bcAuditResp = await SendAuthorizedAsync(HttpMethod.Get, "/api/v1/audit?pageSize=25", beaconOwnerToken);
        Assert.Equal(HttpStatusCode.OK, bcAuditResp.StatusCode);
        var bcPage = (await bcAuditResp.Content.ReadFromJsonAsync<ApiResponse<AuditLogPageResponse>>())!.Data!;
        Assert.All(bcPage.Items, item => Assert.Equal(beaconOwner.TenantId, item.TenantId));
    }

    [Fact]
    public async Task FailedLogin_AndFailedBusinessMutation_DoNotLeakSecretsOrCreateMisleadingSuccessAudit()
    {
        const string secretAttempt = "WrongSecretPassword!987";
        var badLogin = await _client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("nadia@greenfield.edu.pk", secretAttempt));
        Assert.Equal(HttpStatusCode.Unauthorized, badLogin.StatusCode);

        var (token, user) = await LoginAsync("nadia@greenfield.edu.pk");

        // Verify Auth.LoginFailed recorded without password
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var failedLoginLog = await db.AuditLogs.AsNoTracking()
                .Where(a => a.Action == "Auth.LoginFailed" && a.UserEmail == "nadia@greenfield.edu.pk")
                .OrderByDescending(a => a.TimestampUtc)
                .FirstOrDefaultAsync();

            Assert.NotNull(failedLoginLog);
            Assert.Equal("Failed", failedLoginLog!.Outcome);
            Assert.DoesNotContain(secretAttempt, failedLoginLog.NewValuesJson ?? string.Empty);
            Assert.DoesNotContain(secretAttempt, failedLoginLog.Summary ?? string.Empty);
        }

        // Invalid business mutation must NOT write a success audit log
        var beforeCount = await CountAuditActionAsync("SchoolSettings.ApprovalPolicyUpdated");
        var badPolicyResp = await SendAuthorizedAsync(
            HttpMethod.Put,
            $"/api/v1/schools/{user.SchoolId}/approval-policy",
            token,
            new UpdateSchoolApprovalPolicyRequest("InvalidModeXYZ"));
        Assert.Equal(HttpStatusCode.BadRequest, badPolicyResp.StatusCode);
        var afterCount = await CountAuditActionAsync("SchoolSettings.ApprovalPolicyUpdated");
        Assert.Equal(beforeCount, afterCount);
    }

    [Fact]
    public async Task SupportAccessSession_Lifecycle_IsAudited_TimeLimited_AndImmediatelyRevokedOnEnd()
    {
        var (adminToken, _) = await LoginAsync("admin@eduscope.app", "Admin@123!");
        var (principalToken, principal) = await LoginAsync("nadia@greenfield.edu.pk");
        Assert.NotNull(principal.TenantId);

        // 1. Non-PlatformAdmin cannot start support session
        var forbiddenStart = await SendAuthorizedAsync(
            HttpMethod.Post,
            "/api/v1/support-access/sessions",
            principalToken,
            new StartSupportSessionRequest(principal.TenantId!.Value, principal.SchoolId, null, "Unauthorized attempt", 30));
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenStart.StatusCode);

        // 2. PlatformAdmin starts audited support session for Greenfield
        var startResp = await SendAuthorizedAsync(
            HttpMethod.Post,
            "/api/v1/support-access/sessions",
            adminToken,
            new StartSupportSessionRequest(principal.TenantId!.Value, principal.SchoolId, null, "Investigating audit history ticket #804", 30));
        Assert.Equal(HttpStatusCode.Created, startResp.StatusCode);
        var session = (await startResp.Content.ReadFromJsonAsync<ApiResponse<SupportSessionDto>>())!.Data!;
        Assert.True(session.IsActiveNow);
        Assert.Equal("ReadOnly", session.AccessMode);

        // 3. Using X-Support-Session scopes audit query to target tenant
        var scopedAuditResp = await SendAuthorizedAsync(
            HttpMethod.Get,
            "/api/v1/audit?pageSize=20",
            adminToken,
            supportSessionId: session.Id.ToString());
        Assert.Equal(HttpStatusCode.OK, scopedAuditResp.StatusCode);
        var scopedPage = (await scopedAuditResp.Content.ReadFromJsonAsync<ApiResponse<AuditLogPageResponse>>())!.Data!;
        Assert.Contains(scopedPage.Items, i => i.Action == "SupportAccess.Activated" && i.SupportSessionId == session.Id);
        Assert.All(scopedPage.Items, i => Assert.Equal(principal.TenantId, i.TenantId));

        // 4. End support session -> SupportAccess.Ended logged
        var endResp = await SendAuthorizedAsync(
            HttpMethod.Post,
            $"/api/v1/support-access/sessions/{session.Id}/end",
            adminToken,
            new EndSupportSessionRequest("Ticket resolved"));
        Assert.Equal(HttpStatusCode.OK, endResp.StatusCode);
        var ended = (await endResp.Content.ReadFromJsonAsync<ApiResponse<SupportSessionDto>>())!.Data!;
        Assert.False(ended.IsActiveNow);
        Assert.Equal("Ended", ended.Status);

        // 5. Ended session no longer resolves as active
        var activeCheck = await SendAuthorizedAsync(
            HttpMethod.Get,
            $"/api/v1/support-access/sessions/active?sessionId={session.Id}",
            adminToken);
        Assert.Equal(HttpStatusCode.OK, activeCheck.StatusCode);
        var activeBody = await activeCheck.Content.ReadFromJsonAsync<ApiResponse<SupportSessionDto?>>();
        Assert.Null(activeBody!.Data);
    }

    [Fact]
    public async Task HistoricalAuditCompatibility_AndFilteringPagination_WorkCleanly()
    {
        var (token, user) = await LoginAsync("nadia@greenfield.edu.pk");

        // Insert a legacy-shaped AuditLog row (null Category, Summary, ActorRole)
        var legacyId = Guid.NewGuid();
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            db.AuditLogs.Add(new AuditLog
            {
                Id = legacyId,
                TenantId = user.TenantId,
                SchoolId = user.SchoolId,
                BranchId = user.BranchId,
                UserId = user.Id,
                UserEmail = user.Email,
                Action = "SchoolSettings.ProfileUpdated",
                EntityType = "School",
                EntityId = user.SchoolId.ToString(),
                OldValuesJson = "{\"Name\":\"Old School\",\"Password\":\"secret123\"}",
                NewValuesJson = "{\"Name\":\"Greenfield Academy\",\"Password\":\"secret456\"}",
                TimestampUtc = DateTime.UtcNow.AddMinutes(-5)
            });
            await db.SaveChangesAsync();
        }

        var resp = await SendAuthorizedAsync(
            HttpMethod.Get,
            "/api/v1/audit?category=Settings&entityType=School&page=1&pageSize=100",
            token);
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var page = (await resp.Content.ReadFromJsonAsync<ApiResponse<AuditLogPageResponse>>())!.Data!;

        var legacyDto = page.Items.FirstOrDefault(i => i.Id == legacyId);
        Assert.NotNull(legacyDto);
        Assert.Equal("Settings", legacyDto!.Category);
        Assert.False(string.IsNullOrWhiteSpace(legacyDto.Summary));
        Assert.DoesNotContain("secret123", legacyDto.RedactedOldValuesJson ?? string.Empty);
        Assert.DoesNotContain("secret456", legacyDto.RedactedNewValuesJson ?? string.Empty);
    }

    [Fact]
    public async Task BlockerA1_PlatformAdminWithoutSupportSession_CannotReadTenantLogsOrFilters_AndForgedSessionsFailClosed()
    {
        var (adminToken, _) = await LoginAsync("admin@eduscope.app", "Admin@123!");
        var (gfPrincipalToken, gfPrincipal) = await LoginAsync("nadia@greenfield.edu.pk");
        var (_, beaconOwner) = await LoginAsync("owner@beacon.edu.pk");
        Assert.NotNull(gfPrincipal.SchoolId);

        // Ensure Greenfield has at least one tenant audit log
        var policyResp = await SendAuthorizedAsync(
            HttpMethod.Put,
            $"/api/v1/schools/{gfPrincipal.SchoolId}/approval-policy",
            gfPrincipalToken,
            new UpdateSchoolApprovalPolicyRequest("SingleTier"));
        Assert.Equal(HttpStatusCode.OK, policyResp.StatusCode);

        // 1. PlatformAdmin WITHOUT support session: /api/v1/audit must NOT return any tenant-scoped rows
        var noSupportAudit = await SendAuthorizedAsync(HttpMethod.Get, "/api/v1/audit?pageSize=100", adminToken);
        Assert.Equal(HttpStatusCode.OK, noSupportAudit.StatusCode);
        var noSupportPage = (await noSupportAudit.Content.ReadFromJsonAsync<ApiResponse<AuditLogPageResponse>>())!.Data!;
        Assert.All(noSupportPage.Items, item => Assert.Null(item.TenantId));

        // 2. PlatformAdmin WITHOUT support session: /api/v1/audit/filters must NOT enumerate tenant schools/branches/users
        var noSupportFilters = await SendAuthorizedAsync(HttpMethod.Get, "/api/v1/audit/filters", adminToken);
        Assert.Equal(HttpStatusCode.OK, noSupportFilters.StatusCode);
        var filterOptions = (await noSupportFilters.Content.ReadFromJsonAsync<ApiResponse<AuditFilterOptionsDto>>())!.Data!;
        Assert.Empty(filterOptions.Schools);
        Assert.Empty(filterOptions.Branches);
        Assert.Empty(filterOptions.Users);

        // 3. PlatformAdmin WITHOUT support session: filtering by tenant SchoolId -> 403 Forbidden
        var schoolFilterNoSupport = await SendAuthorizedAsync(
            HttpMethod.Get,
            $"/api/v1/audit?schoolId={gfPrincipal.SchoolId}",
            adminToken);
        Assert.Equal(HttpStatusCode.Forbidden, schoolFilterNoSupport.StatusCode);

        // 4. Random / forged X-Support-Session -> 403 Forbidden (fail-closed)
        var forgedResp = await SendAuthorizedAsync(
            HttpMethod.Get,
            "/api/v1/audit",
            adminToken,
            supportSessionId: Guid.NewGuid().ToString());
        Assert.Equal(HttpStatusCode.Forbidden, forgedResp.StatusCode);

        // 5. School-scoped SupportSession for Greenfield cannot query Beacon's SchoolId
        var startResp = await SendAuthorizedAsync(
            HttpMethod.Post,
            "/api/v1/support-access/sessions",
            adminToken,
            new StartSupportSessionRequest(gfPrincipal.TenantId!.Value, gfPrincipal.SchoolId, null, "A1 scope test for Greenfield", 30));
        Assert.Equal(HttpStatusCode.Created, startResp.StatusCode);
        var session = (await startResp.Content.ReadFromJsonAsync<ApiResponse<SupportSessionDto>>())!.Data!;

        if (beaconOwner.SchoolId.HasValue)
        {
            var crossSchoolInSupport = await SendAuthorizedAsync(
                HttpMethod.Get,
                $"/api/v1/audit?schoolId={beaconOwner.SchoolId.Value}",
                adminToken,
                supportSessionId: session.Id.ToString());
            Assert.Equal(HttpStatusCode.Forbidden, crossSchoolInSupport.StatusCode);
        }

        // Clean up session
        await SendAuthorizedAsync(
            HttpMethod.Post,
            $"/api/v1/support-access/sessions/{session.Id}/end",
            adminToken,
            new EndSupportSessionRequest("A1 test complete"));
    }

    [Fact]
    public async Task BlockerA2_ReadOnlySupportSession_BlocksTenantMutations_WithZeroSqlSideEffects()
    {
        var (adminToken, _) = await LoginAsync("admin@eduscope.app", "Admin@123!");
        var (_, gfPrincipal) = await LoginAsync("nadia@greenfield.edu.pk");
        var (_, gfCoordinator) = await LoginAsync("sana@greenfield.edu.pk");
        Assert.NotNull(gfPrincipal.TenantId);
        Assert.NotNull(gfPrincipal.SchoolId);

        // Start ReadOnly support session for Greenfield
        var startResp = await SendAuthorizedAsync(
            HttpMethod.Post,
            "/api/v1/support-access/sessions",
            adminToken,
            new StartSupportSessionRequest(gfPrincipal.TenantId!.Value, gfPrincipal.SchoolId, null, "A2 read-only enforcement test", 30));
        Assert.Equal(HttpStatusCode.Created, startResp.StatusCode);
        var session = (await startResp.Content.ReadFromJsonAsync<ApiResponse<SupportSessionDto>>())!.Data!;
        var sid = session.Id.ToString();

        // Capture SQL before-state
        EduScope.Domain.Enums.ApprovalMode beforeMode;
        string beforeSchoolName;
        int beforeSessionCount;
        int beforeTemplateCount;
        int beforePolicyAuditCount;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var school = await db.Schools.IgnoreQueryFilters().AsNoTracking().FirstAsync(s => s.Id == gfPrincipal.SchoolId.Value);
            beforeMode = school.ApprovalMode;
            beforeSchoolName = school.Name;
            beforeSessionCount = await db.AcademicSessions.IgnoreQueryFilters().CountAsync();
            beforeTemplateCount = await db.AssessmentTemplates.IgnoreQueryFilters().CountAsync();
            beforePolicyAuditCount = await db.AuditLogs.AsNoTracking().CountAsync(a => a.Action == "SchoolSettings.ApprovalPolicyUpdated");
        }

        // Attempt mutations during ReadOnly support session -> ALL must return 403 Forbidden
        var policyMutation = await SendAuthorizedAsync(
            HttpMethod.Put,
            $"/api/v1/schools/{gfPrincipal.SchoolId}/approval-policy",
            adminToken,
            new UpdateSchoolApprovalPolicyRequest("TwoTier"),
            supportSessionId: sid);
        Assert.Equal(HttpStatusCode.Forbidden, policyMutation.StatusCode);

        var profileMutation = await SendAuthorizedAsync(
            HttpMethod.Put,
            $"/api/v1/schools/{gfPrincipal.SchoolId}/profile",
            adminToken,
            new UpdateSchoolProfileRequest("Hijacked School Name", null, null, null, "Pakistan Standard Time"),
            supportSessionId: sid);
        Assert.Equal(HttpStatusCode.Forbidden, profileMutation.StatusCode);

        var staffMutation = await SendAuthorizedAsync(
            HttpMethod.Put,
            $"/api/v1/staff/{gfCoordinator.Id}",
            adminToken,
            new { FullName = "Hijacked Staff", Email = gfCoordinator.Email, Role = "Coordinator", IsActive = true },
            supportSessionId: sid);
        Assert.Equal(HttpStatusCode.Forbidden, staffMutation.StatusCode);

        var academicMutation = await SendAuthorizedAsync(
            HttpMethod.Post,
            "/api/v1/academic/sessions",
            adminToken,
            new { BranchId = gfPrincipal.BranchId, Name = "2099-2100", Code = "2099", StartDate = DateTime.UtcNow, EndDate = DateTime.UtcNow.AddMonths(9), IsCurrent = false },
            supportSessionId: sid);
        Assert.Equal(HttpStatusCode.Forbidden, academicMutation.StatusCode);

        var templateMutation = await SendAuthorizedAsync(
            HttpMethod.Post,
            "/api/v1/assessment-templates",
            adminToken,
            new { Code = "HIJACK-TPL", Name = "Hijack Template", Category = "General", TargetType = "Teacher", TemplateType = "Observation" },
            supportSessionId: sid);
        Assert.Equal(HttpStatusCode.Forbidden, templateMutation.StatusCode);

        // Verify SQL after-state: ZERO mutations, ZERO misleading success audit logs, MutationDenied recorded
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var schoolAfter = await db.Schools.IgnoreQueryFilters().AsNoTracking().FirstAsync(s => s.Id == gfPrincipal.SchoolId.Value);
            Assert.Equal(beforeMode, schoolAfter.ApprovalMode);
            Assert.Equal(beforeSchoolName, schoolAfter.Name);
            Assert.Equal(beforeSessionCount, await db.AcademicSessions.IgnoreQueryFilters().CountAsync());
            Assert.Equal(beforeTemplateCount, await db.AssessmentTemplates.IgnoreQueryFilters().CountAsync());
            Assert.Equal(beforePolicyAuditCount, await db.AuditLogs.AsNoTracking().CountAsync(a => a.Action == "SchoolSettings.ApprovalPolicyUpdated"));
            Assert.True(await db.AuditLogs.AsNoTracking().AnyAsync(a => a.Action == "SupportAccess.MutationDenied" && a.SupportSessionId == session.Id));
        }

        // Legitimate platform-level read without support session still works
        var orgsResp = await SendAuthorizedAsync(HttpMethod.Get, "/api/v1/organizations", adminToken);
        Assert.Equal(HttpStatusCode.OK, orgsResp.StatusCode);

        // Ending the support session WHILE X-Support-Session header is present must still succeed
        var endResp = await SendAuthorizedAsync(
            HttpMethod.Post,
            $"/api/v1/support-access/sessions/{session.Id}/end",
            adminToken,
            new EndSupportSessionRequest("A2 test complete"),
            supportSessionId: sid);
        Assert.Equal(HttpStatusCode.OK, endResp.StatusCode);

        // Subsequent request with ended X-Support-Session must fail closed (403)
        var afterEndResp = await SendAuthorizedAsync(
            HttpMethod.Get,
            "/api/v1/audit",
            adminToken,
            supportSessionId: sid);
        Assert.Equal(HttpStatusCode.Forbidden, afterEndResp.StatusCode);
    }

    [Fact]
    public async Task FinalSecurityGate_HeaderOmission_AndBranchContext_CannotBypassActiveReadOnlySupportSession()
    {
        var (adminToken, _) = await LoginAsync("admin@eduscope.app", "Admin@123!");
        var (_, gfPrincipal) = await LoginAsync("nadia@greenfield.edu.pk");
        var (_, beaconOwner) = await LoginAsync("owner@beacon.edu.pk");
        Assert.NotNull(gfPrincipal.TenantId);
        Assert.NotNull(gfPrincipal.SchoolId);
        Assert.NotNull(gfPrincipal.BranchId);
        Assert.NotNull(beaconOwner.BranchId);

        // Start ReadOnly support session for Tenant A (Greenfield)
        var startResp = await SendAuthorizedAsync(
            HttpMethod.Post,
            "/api/v1/support-access/sessions",
            adminToken,
            new StartSupportSessionRequest(gfPrincipal.TenantId!.Value, gfPrincipal.SchoolId, null, "Final security gate test", 30));
        Assert.Equal(HttpStatusCode.Created, startResp.StatusCode);
        var session = (await startResp.Content.ReadFromJsonAsync<ApiResponse<SupportSessionDto>>())!.Data!;
        var sid = session.Id.ToString();

        EduScope.Domain.Enums.ApprovalMode beforeMode;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            beforeMode = (await db.Schools.IgnoreQueryFilters().AsNoTracking().FirstAsync(s => s.Id == gfPrincipal.SchoolId.Value)).ApprovalMode;
        }

        var url = $"/api/v1/schools/{gfPrincipal.SchoolId}/approval-policy";
        var payload = new UpdateSchoolApprovalPolicyRequest("TwoTier");

        // 1. Valid X-Support-Session -> 403
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAuthorizedAsync(HttpMethod.Put, url, adminToken, payload, sid)).StatusCode);

        // 2. X-Support-Session omitted -> 403 (bound to active ReadOnly session in SQL)
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAuthorizedAsync(HttpMethod.Put, url, adminToken, payload)).StatusCode);

        // 3. X-Support-Session omitted + X-Branch-Context targeting Tenant A -> 403
        using (var req3 = new HttpRequestMessage(HttpMethod.Put, url))
        {
            req3.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
            req3.Headers.Add("X-Branch-Context", gfPrincipal.BranchId.Value.ToString());
            req3.Content = JsonContent.Create(payload);
            Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(req3)).StatusCode);
        }

        // 4. X-Branch-Context targeting Tenant B -> 403
        using (var req4 = new HttpRequestMessage(HttpMethod.Put, url))
        {
            req4.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
            req4.Headers.Add("X-Branch-Context", beaconOwner.BranchId.Value.ToString());
            req4.Content = JsonContent.Create(payload);
            Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(req4)).StatusCode);
        }

        // 5. Invalid/random X-Support-Session -> 403
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAuthorizedAsync(HttpMethod.Put, url, adminToken, payload, Guid.NewGuid().ToString())).StatusCode);

        // 6. Freshly issued PlatformAdmin JWT without X-Support-Session while session is active -> 403
        var (freshAdminToken, _) = await LoginAsync("admin@eduscope.app", "Admin@123!");
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAuthorizedAsync(HttpMethod.Put, url, freshAdminToken, payload)).StatusCode);

        // 7. End support session and verify SQL ApprovalMode remained unchanged
        var endResp = await SendAuthorizedAsync(
            HttpMethod.Post,
            $"/api/v1/support-access/sessions/{session.Id}/end",
            adminToken,
            new EndSupportSessionRequest("Final gate complete"));
        Assert.Equal(HttpStatusCode.OK, endResp.StatusCode);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var afterMode = (await db.Schools.IgnoreQueryFilters().AsNoTracking().FirstAsync(s => s.Id == gfPrincipal.SchoolId.Value)).ApprovalMode;
            Assert.Equal(beforeMode, afterMode);
        }
    }

    private async Task<int> CountAuditActionAsync(string action)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
        return await db.AuditLogs.AsNoTracking().CountAsync(a => a.Action == action);
    }
}
