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

    private async Task<int> CountAuditActionAsync(string action)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
        return await db.AuditLogs.AsNoTracking().CountAsync(a => a.Action == action);
    }
}
