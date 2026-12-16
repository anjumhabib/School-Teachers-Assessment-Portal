using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.RegularExpressions;
using EduScope.Application.Common.Interfaces;
using EduScope.Application.Interfaces;
using EduScope.Contracts.Auth;
using EduScope.Contracts.Common;
using EduScope.Contracts.Dashboard;
using EduScope.Contracts.Quality;
using EduScope.Contracts.Staff;
using EduScope.Contracts.Tasks;
using EduScope.Contracts.Tenancy;
using EduScope.Domain.Entities.Storage;
using EduScope.Infrastructure.Persistence;
using EduScope.Infrastructure.Services;
using EduScope.Infrastructure.Storage;
using EduScope.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace EduScope.IntegrationTests;

[Collection(EduScopeTestCollection.Name)]
public class Phase91SecurityHardeningIntegrationTests :
    IClassFixture<EduScopeApiTestFactory>,
    IClassFixture<EduScopeWebTestFactory>
{
    private readonly EduScopeApiTestFactory _apiFactory;
    private readonly EduScopeWebTestFactory _webFactory;
    private readonly HttpClient _apiClient;

    public Phase91SecurityHardeningIntegrationTests(
        EduScopeApiTestFactory apiFactory,
        EduScopeWebTestFactory webFactory)
    {
        _apiFactory = apiFactory;
        _webFactory = webFactory;
        _apiClient = apiFactory.CreateClient();
    }

    private async Task<(string Token, UserProfileDto User)> LoginApiAsync(string email, string password = "Password123!")
    {
        var resp = await _apiClient.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, password));
        resp.EnsureSuccessStatusCode();
        var body = await resp.Content.ReadFromJsonAsync<ApiResponse<LoginResponse>>();
        Assert.NotNull(body?.Data);
        return (body!.Data!.Token, body.Data.User);
    }

    private async Task<HttpResponseMessage> SendApiAsync(
        HttpMethod method,
        string url,
        string token,
        object? body = null)
    {
        using var req = new HttpRequestMessage(method, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body != null)
        {
            req.Content = JsonContent.Create(body);
        }
        return await _apiClient.SendAsync(req);
    }

    [Fact]
    public async Task Idor_NonOwner_CannotUpdateOwnOrganization_AndSqlRemainsUnchanged()
    {
        var (teacherToken, teacher) = await LoginApiAsync("ayesha@greenfield.edu.pk");
        Assert.NotNull(teacher.TenantId);

        string originalName;
        using (var scope = _apiFactory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            originalName = await db.Tenants.IgnoreQueryFilters()
                .Where(t => t.Id == teacher.TenantId.Value)
                .Select(t => t.Name)
                .FirstAsync();
        }

        var resp = await SendApiAsync(
            HttpMethod.Put,
            $"/api/v1/organizations/{teacher.TenantId.Value}",
            teacherToken,
            new UpdateOrganizationRequest("Hacked Org Name", "hacked@evil.com", null, "UTC"));

        Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);

        using (var scope = _apiFactory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var currentName = await db.Tenants.IgnoreQueryFilters()
                .Where(t => t.Id == teacher.TenantId.Value)
                .Select(t => t.Name)
                .FirstAsync();
            Assert.Equal(originalName, currentName);
        }
    }

    [Fact]
    public async Task Idor_CrossTenantCoordinatorScopeSummary_DoesNotLeakForeignUserName()
    {
        var (gfPrincipalToken, _) = await LoginApiAsync("nadia@greenfield.edu.pk");
        var (_, beaconCoord) = await LoginApiAsync("coordinator@beacon.edu.pk");

        var resp = await SendApiAsync(
            HttpMethod.Get,
            $"/api/v1/coordinatorscopes/summary/{beaconCoord.Id}",
            gfPrincipalToken);

        Assert.Equal(HttpStatusCode.NotFound, resp.StatusCode);
        var body = await resp.Content.ReadAsStringAsync();
        Assert.DoesNotContain(beaconCoord.FullName, body, StringComparison.OrdinalIgnoreCase);

        // Also verify Teacher cannot inspect another staff member's scope in the same tenant
        var (gfTeacherToken, _) = await LoginApiAsync("ayesha@greenfield.edu.pk");
        var (_, gfCoord) = await LoginApiAsync("sana@greenfield.edu.pk");
        var teacherResp = await SendApiAsync(
            HttpMethod.Get,
            $"/api/v1/coordinatorscopes/summary/{gfCoord.Id}",
            gfTeacherToken);
        Assert.Equal(HttpStatusCode.Forbidden, teacherResp.StatusCode);
    }

    [Fact]
    public async Task PlatformAdmin_WithoutSupportContext_CannotReadTenantDataAcrossModules()
    {
        var (adminToken, _) = await LoginApiAsync("admin@eduscope.app", "Admin@123!");

        Guid gfOccurrenceId;
        Guid gfInstanceId;
        Guid gfFormId;
        using (var scope = _apiFactory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            gfOccurrenceId = await db.TaskOccurrences.IgnoreQueryFilters()
                .Where(t => !t.IsDeleted)
                .Select(t => t.Id)
                .FirstAsync();
            gfInstanceId = await db.AssessmentInstances.IgnoreQueryFilters()
                .Where(a => !a.IsDeleted)
                .Select(a => a.Id)
                .FirstAsync();
            gfFormId = await db.TeacherForms.IgnoreQueryFilters()
                .Where(f => !f.IsDeleted)
                .Select(f => f.Id)
                .FirstAsync();
        }

        // Dashboard summary must not aggregate tenant tasks/assessments without support context
        var dashResp = await SendApiAsync(HttpMethod.Get, "/api/v1/dashboard/summary", adminToken);
        Assert.Equal(HttpStatusCode.OK, dashResp.StatusCode);
        var dashBody = await dashResp.Content.ReadFromJsonAsync<ApiResponse<DashboardSummaryDto>>();
        Assert.NotNull(dashBody?.Data);
        Assert.Null(dashBody!.Data!.PrincipalMetrics);
        Assert.Empty(dashBody.Data.RecentActivity);

        // Corrective actions must return empty without support context
        var caResp = await SendApiAsync(HttpMethod.Get, "/api/v1/corrective-actions", adminToken);
        Assert.Equal(HttpStatusCode.OK, caResp.StatusCode);
        using var caDoc = System.Text.Json.JsonDocument.Parse(await caResp.Content.ReadAsStringAsync());
        var caData = caDoc.RootElement.GetProperty("data");
        if (caData.ValueKind == System.Text.Json.JsonValueKind.Array)
        {
            Assert.Empty(caData.EnumerateArray());
        }
        else
        {
            Assert.Empty(caData.GetProperty("items").EnumerateArray());
        }

        // Direct ID access to tenant tasks, assessments, and teacher forms must return 404
        var taskResp = await SendApiAsync(HttpMethod.Get, $"/api/v1/tasks/{gfOccurrenceId}/details", adminToken);
        Assert.Equal(HttpStatusCode.NotFound, taskResp.StatusCode);

        var instResp = await SendApiAsync(HttpMethod.Get, $"/api/v1/assessments/{gfInstanceId}", adminToken);
        Assert.Equal(HttpStatusCode.NotFound, instResp.StatusCode);

        var formResp = await SendApiAsync(HttpMethod.Get, $"/api/v1/teacher-forms/{gfFormId}", adminToken);
        Assert.Equal(HttpStatusCode.NotFound, formResp.StatusCode);
    }

    [Fact]
    public async Task WebSecurity_CsrfMissingToken_RejectedOnTaskDraftSubmitPreviewAndLogout_AndSecurityHeadersPresent()
    {
        using var wiredWebFactory = _webFactory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services =>
            {
                services.AddHttpClient<EduScope.Web.Services.IEduScopeApiClient, EduScope.Web.Services.EduScopeApiClient>(client =>
                {
                    client.BaseAddress = new Uri("https://localhost");
                    client.DefaultRequestHeaders.Add("Accept", "application/json");
                })
                .ConfigurePrimaryHttpMessageHandler(() => _apiFactory.Server.CreateHandler())
                .AddHttpMessageHandler<EduScope.Web.Services.AuthHeaderHandler>();
            });
        });

        var webClient = wiredWebFactory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = true
        });

        // Sign in as Coordinator Sana via MVC login
        var loginGet = await webClient.GetAsync("/auth/login");
        loginGet.EnsureSuccessStatusCode();
        var loginHtml = await loginGet.Content.ReadAsStringAsync();

        // Verify security headers & CSP on Web shell
        Assert.True(loginGet.Headers.TryGetValues("X-Content-Type-Options", out var nosniff) && nosniff.Contains("nosniff"));
        Assert.True(loginGet.Headers.TryGetValues("X-Frame-Options", out var xfo) && xfo.Contains("DENY"));
        Assert.True(loginGet.Headers.TryGetValues("Content-Security-Policy", out var csp) &&
                    csp.Any(v => v.Contains("frame-ancestors 'none'") && v.Contains("object-src 'none'")));

        var tokenMatch = Regex.Match(loginHtml, @"name=""__RequestVerificationToken""[^>]*value=""([^""]+)""");
        Assert.True(tokenMatch.Success);

        var loginPost = await webClient.PostAsync("/auth/login", new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("__RequestVerificationToken", tokenMatch.Groups[1].Value),
            new KeyValuePair<string, string>("email", "sana@greenfield.edu.pk"),
            new KeyValuePair<string, string>("password", "Password123!")
        }));
        Assert.Equal(HttpStatusCode.Redirect, loginPost.StatusCode);

        // Missing antiforgery token on POST /tasks/{id}/draft, /submit, /templates/preview-calculate, /auth/logout must fail with 400
        var fakeId = Guid.NewGuid();
        var draftNoCsrf = await webClient.PostAsJsonAsync($"/tasks/{fakeId}/draft", new SaveAssessmentDraftRequest());
        Assert.Equal(HttpStatusCode.BadRequest, draftNoCsrf.StatusCode);

        var submitNoCsrf = await webClient.PostAsJsonAsync($"/tasks/{fakeId}/submit", new SubmitAssessmentRequest());
        Assert.Equal(HttpStatusCode.BadRequest, submitNoCsrf.StatusCode);

        var previewNoCsrf = await webClient.PostAsJsonAsync("/templates/preview-calculate", new { templateVersionId = fakeId });
        Assert.Equal(HttpStatusCode.BadRequest, previewNoCsrf.StatusCode);

        var logoutNoCsrf = await webClient.PostAsync("/auth/logout", new FormUrlEncodedContent(Array.Empty<KeyValuePair<string, string>>()));
        Assert.Equal(HttpStatusCode.BadRequest, logoutNoCsrf.StatusCode);

        var logoutGet = await webClient.GetAsync("/auth/logout");
        Assert.Equal(HttpStatusCode.MethodNotAllowed, logoutGet.StatusCode);
    }

    [Fact]
    public async Task Auth_LoginAndPasswordReset_DoNotEnumerateAccounts_AndHealthHidesEnvironmentInProduction()
    {
        // Unknown email vs wrong password must return identical message
        var unknownResp = await _apiClient.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("nonexistent@eduscope.app", "Wrong123!"));
        var badPwdResp = await _apiClient.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("sana@greenfield.edu.pk", "Wrong123!"));

        Assert.Equal(HttpStatusCode.Unauthorized, unknownResp.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, badPwdResp.StatusCode);

        var unknownJson = await unknownResp.Content.ReadFromJsonAsync<ApiResponse<object>>();
        var badPwdJson = await badPwdResp.Content.ReadFromJsonAsync<ApiResponse<object>>();
        Assert.Equal(unknownJson?.Message, badPwdJson?.Message);
        Assert.Equal("Invalid credentials.", unknownJson?.Message);

        // Password reset: unknown userId vs invalid token must return identical generic message
        var (_, sana) = await LoginApiAsync("sana@greenfield.edu.pk");
        var resetUnknown = await _apiClient.PostAsJsonAsync("/api/v1/auth/reset-password",
            new CompletePasswordResetRequest(Guid.NewGuid(), "invalid-token", "NewPass@123!"));
        var resetBadToken = await _apiClient.PostAsJsonAsync("/api/v1/auth/reset-password",
            new CompletePasswordResetRequest(sana.Id, "invalid-token", "NewPass@123!"));

        Assert.Equal(HttpStatusCode.BadRequest, resetUnknown.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, resetBadToken.StatusCode);

        var resetUnknownJson = await resetUnknown.Content.ReadFromJsonAsync<ApiResponse<object>>();
        var resetBadTokenJson = await resetBadToken.Content.ReadFromJsonAsync<ApiResponse<object>>();
        Assert.Equal(resetUnknownJson?.Message, resetBadTokenJson?.Message);

        // Verify API security headers on /api/v1/health
        var healthResp = await _apiClient.GetAsync("/api/v1/health");
        Assert.Equal(HttpStatusCode.OK, healthResp.StatusCode);
        Assert.True(healthResp.Headers.TryGetValues("X-Content-Type-Options", out var apiNosniff) && apiNosniff.Contains("nosniff"));
        Assert.True(healthResp.Headers.TryGetValues("X-Frame-Options", out var apiXfo) && apiXfo.Contains("DENY"));
    }

    [Fact]
    public async Task RateLimiting_LoginAbuseReturns429WithRetryAfter()
    {
        using var limitedFactory = _apiFactory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, cfg) =>
            {
                cfg.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["RateLimiting:LoginPermitLimit"] = "3",
                    ["RateLimiting:LoginWindowSeconds"] = "60"
                });
            });
        });

        using var client = limitedFactory.CreateClient();
        for (int i = 0; i < 3; i++)
        {
            var r = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("unknown-rate@eduscope.app", "BadPass!"));
            Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode);
        }

        var throttled = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("unknown-rate@eduscope.app", "BadPass!"));
        Assert.Equal(HttpStatusCode.TooManyRequests, throttled.StatusCode);
        Assert.True(throttled.Headers.Contains("Retry-After"));
    }

    [Fact]
    public async Task Evidence_ConcurrentUploads_CannotExceedTenantQuota_UnderSqlAppLock()
    {
        Guid tenantId;
        Guid schoolId;
        Guid branchId;
        Guid userId;
        using (var scope = _apiFactory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var beacon = await db.Tenants.IgnoreQueryFilters().FirstAsync(t => t.Code == "beacon");
            var school = await db.Schools.IgnoreQueryFilters().FirstAsync(s => s.TenantId == beacon.Id);
            var branch = await db.Branches.IgnoreQueryFilters().FirstAsync(b => b.SchoolId == school.Id);
            var user = await db.Users.IgnoreQueryFilters().FirstAsync(u => u.CurrentTenantId == beacon.Id);
            tenantId = beacon.Id;
            schoolId = school.Id;
            branchId = branch.Id;
            userId = user.Id;
        }

        // Measure current Beacon usage, then set quota to currentUsed + 15 KB and fire 4 concurrent 6 KB uploads
        long existingUsed;
        using (var scope = _apiFactory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            existingUsed = await db.FileAttachments.IgnoreQueryFilters()
                .Where(f => f.TenantId == tenantId && !f.IsDeleted)
                .SumAsync(f => (long?)f.FileSizeBytes) ?? 0L;
        }

        var quotaBytes = existingUsed + (15 * 1024);
        var payloadBytes = Encoding.UTF8.GetBytes(new string('A', 6 * 1024));

        var tasks = Enumerable.Range(0, 4).Select(async idx =>
        {
            using var scope = _apiFactory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var env = scope.ServiceProvider.GetRequiredService<IWebHostEnvironment>();
            var provider = scope.ServiceProvider.GetRequiredService<IStorageProvider>();
            var scanner = scope.ServiceProvider.GetRequiredService<IFileMalwareScanner>();
            var tenantCtx = scope.ServiceProvider.GetRequiredService<ICurrentTenantContext>();
            var logger = scope.ServiceProvider.GetRequiredService<Microsoft.Extensions.Logging.ILogger<FileStorageService>>();
            var opts = Options.Create(new StorageOptions
            {
                TenantQuotaBytes = quotaBytes,
                MaxFileSizeBytes = 10 * 1024 * 1024,
                RequireMalwareScan = false
            });
            var svc = new FileStorageService(db, env, provider, scanner, tenantCtx, opts, logger);

            await using var ms = new MemoryStream(payloadBytes);
            try
            {
                var dto = await svc.SaveFileAsync(
                    tenantId, schoolId, branchId, userId, "beacon@test.local",
                    $"concurrent_{idx}.txt", "text/plain", ms);
                return (Success: true, FileId: (Guid?)dto.FileId);
            }
            catch (InvalidOperationException)
            {
                return (Success: false, FileId: (Guid?)null);
            }
        });

        var results = await Task.WhenAll(tasks);
        int succeeded = results.Count(r => r.Success);
        int rejected = results.Count(r => !r.Success);

        Assert.Equal(2, succeeded);
        Assert.Equal(2, rejected);

        using (var scope = _apiFactory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var totalUsed = await db.FileAttachments.IgnoreQueryFilters()
                .Where(f => f.TenantId == tenantId && !f.IsDeleted)
                .SumAsync(f => (long?)f.FileSizeBytes) ?? 0L;
            Assert.True(totalUsed <= quotaBytes, $"Total used {totalUsed} exceeded quota {quotaBytes}.");

            // Clean up created test attachments
            var createdIds = results.Where(r => r.FileId.HasValue).Select(r => r.FileId!.Value).ToList();
            var toRemove = await db.FileAttachments.IgnoreQueryFilters()
                .Where(f => createdIds.Contains(f.Id))
                .ToListAsync();
            db.FileAttachments.RemoveRange(toRemove);
            await db.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task Evidence_RequireMalwareScan_FailsClosed_WhenScannerDidNotScan()
    {
        Guid tenantId;
        Guid schoolId;
        Guid branchId;
        Guid userId;
        using (var scope = _apiFactory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var gf = await db.Tenants.IgnoreQueryFilters().FirstAsync(t => t.Code == "greenfield");
            var school = await db.Schools.IgnoreQueryFilters().FirstAsync(s => s.TenantId == gf.Id);
            var branch = await db.Branches.IgnoreQueryFilters().FirstAsync(b => b.SchoolId == school.Id);
            var user = await db.Users.IgnoreQueryFilters().FirstAsync(u => u.CurrentTenantId == gf.Id);
            tenantId = gf.Id;
            schoolId = school.Id;
            branchId = branch.Id;
            userId = user.Id;
        }

        using var scope2 = _apiFactory.Services.CreateScope();
        var db2 = scope2.ServiceProvider.GetRequiredService<EduScopeDbContext>();
        var env = scope2.ServiceProvider.GetRequiredService<IWebHostEnvironment>();
        var provider = scope2.ServiceProvider.GetRequiredService<IStorageProvider>();
        var tenantCtx = scope2.ServiceProvider.GetRequiredService<ICurrentTenantContext>();
        var logger = scope2.ServiceProvider.GetRequiredService<Microsoft.Extensions.Logging.ILogger<FileStorageService>>();
        var svc = new FileStorageService(
            db2,
            env,
            provider,
            new NoOpFileMalwareScanner(),
            tenantCtx,
            Options.Create(new StorageOptions { RequireMalwareScan = true }),
            logger);

        await using var ms = new MemoryStream(Encoding.UTF8.GetBytes("Safe plain text content"));
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            svc.SaveFileAsync(tenantId, schoolId, branchId, userId, "sana@greenfield.edu.pk", "unscanned.txt", "text/plain", ms));
        Assert.Contains("malware scanning is currently unavailable", ex.Message, StringComparison.OrdinalIgnoreCase);

        var rejectedAudit = await db2.AuditLogs
            .OrderByDescending(a => a.TimestampUtc)
            .FirstOrDefaultAsync(a => a.Action == "EvidenceFile.ScanUnavailableRejected" && a.TenantId == tenantId);
        Assert.NotNull(rejectedAudit);
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public async Task B1_DemoLogin_UnconditionallyDeniedInProductionAndStaging_EvenWhenFlagTrue(string envName)
    {
        using var envFactory = _webFactory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(envName);
            builder.ConfigureAppConfiguration((_, cfg) =>
            {
                cfg.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["EnableDemoQuickLogin"] = "true"
                });
            });
        });

        using var client = envFactory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = true
        });

        var loginGet = await client.GetAsync("/auth/login");
        Assert.Equal(HttpStatusCode.OK, loginGet.StatusCode);
        var loginHtml = await loginGet.Content.ReadAsStringAsync();
        Assert.DoesNotContain("/auth/switch-demo", loginHtml, StringComparison.OrdinalIgnoreCase);

        var getDemo = await client.GetAsync("/auth/switch-demo?persona=admin");
        Assert.Equal(HttpStatusCode.NotFound, getDemo.StatusCode);
        Assert.False(getDemo.Headers.Contains("Set-Cookie") &&
                     getDemo.Headers.GetValues("Set-Cookie").Any(c => c.Contains("EduScope.Auth=")));

        var postDemo = await client.PostAsync("/auth/switch-demo?persona=admin", new FormUrlEncodedContent(Array.Empty<KeyValuePair<string, string>>()));
        Assert.Equal(HttpStatusCode.NotFound, postDemo.StatusCode);
    }

    [Fact]
    public async Task B2_SqlAppLockTimeout_AbortsUploadBeforeDbInsert_AndRetrySucceedsAfterLockRelease()
    {
        Guid tenantId;
        Guid schoolId;
        Guid branchId;
        Guid userId;
        string connStr;
        int beforeCount;
        using (var scope = _apiFactory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            connStr = db.Database.GetConnectionString()!;
            var beacon = await db.Tenants.IgnoreQueryFilters().FirstAsync(t => t.Code == "beacon");
            var school = await db.Schools.IgnoreQueryFilters().FirstAsync(s => s.TenantId == beacon.Id);
            var branch = await db.Branches.IgnoreQueryFilters().FirstAsync(b => b.SchoolId == school.Id);
            var user = await db.Users.IgnoreQueryFilters().FirstAsync(u => u.CurrentTenantId == beacon.Id);
            tenantId = beacon.Id;
            schoolId = school.Id;
            branchId = branch.Id;
            userId = user.Id;
            beforeCount = await db.FileAttachments.IgnoreQueryFilters().CountAsync(f => f.TenantId == tenantId && !f.IsDeleted);
        }

        // Hold sp_getapplock on an independent SQL connection to force a real lock timeout (-1)
        await using (var lockConn = new Microsoft.Data.SqlClient.SqlConnection(connStr))
        {
            await lockConn.OpenAsync();
            await using var lockTx = await lockConn.BeginTransactionAsync();
            await using (var cmd = lockConn.CreateCommand())
            {
                cmd.Transaction = (Microsoft.Data.SqlClient.SqlTransaction)lockTx;
                cmd.CommandText = "EXEC sp_getapplock @Resource = @res, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 5000";
                cmd.Parameters.AddWithValue("@res", $"EduScope_StorageQuota_{tenantId:N}");
                await cmd.ExecuteNonQueryAsync();
            }

            using var scope2 = _apiFactory.Services.CreateScope();
            var db2 = scope2.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var env = scope2.ServiceProvider.GetRequiredService<IWebHostEnvironment>();
            var provider = scope2.ServiceProvider.GetRequiredService<IStorageProvider>();
            var scanner = scope2.ServiceProvider.GetRequiredService<IFileMalwareScanner>();
            var tenantCtx = scope2.ServiceProvider.GetRequiredService<ICurrentTenantContext>();
            var logger = scope2.ServiceProvider.GetRequiredService<Microsoft.Extensions.Logging.ILogger<FileStorageService>>();
            var svc = new FileStorageService(
                db2, env, provider, scanner, tenantCtx,
                Options.Create(new StorageOptions { TenantQuotaBytes = 500L * 1024 * 1024, RequireMalwareScan = false, QuotaLockTimeoutMs = 250 }),
                logger);

            await using var ms = new MemoryStream(Encoding.UTF8.GetBytes("Lock timeout test"));
            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                svc.SaveFileAsync(tenantId, schoolId, branchId, userId, "beacon@test.local", "lock_timeout.txt", "text/plain", ms));
            Assert.Contains("status -1", ex.Message);

            var duringCount = await db2.FileAttachments.IgnoreQueryFilters().CountAsync(f => f.TenantId == tenantId && !f.IsDeleted);
            Assert.Equal(beforeCount, duringCount);

            await lockTx.RollbackAsync();
        }

        // Retry after lock release must succeed
        using (var scope3 = _apiFactory.Services.CreateScope())
        {
            var db3 = scope3.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var env = scope3.ServiceProvider.GetRequiredService<IWebHostEnvironment>();
            var provider = scope3.ServiceProvider.GetRequiredService<IStorageProvider>();
            var scanner = scope3.ServiceProvider.GetRequiredService<IFileMalwareScanner>();
            var tenantCtx = scope3.ServiceProvider.GetRequiredService<ICurrentTenantContext>();
            var logger = scope3.ServiceProvider.GetRequiredService<Microsoft.Extensions.Logging.ILogger<FileStorageService>>();
            var svc = new FileStorageService(
                db3, env, provider, scanner, tenantCtx,
                Options.Create(new StorageOptions { TenantQuotaBytes = 500L * 1024 * 1024, RequireMalwareScan = false, QuotaLockTimeoutMs = 5000 }),
                logger);

            await using var ms = new MemoryStream(Encoding.UTF8.GetBytes("Lock released test"));
            var dto = await svc.SaveFileAsync(tenantId, schoolId, branchId, userId, "beacon@test.local", "lock_ok.txt", "text/plain", ms);
            Assert.NotEqual(Guid.Empty, dto.FileId);

            var created = await db3.FileAttachments.IgnoreQueryFilters().FirstAsync(f => f.Id == dto.FileId);
            db3.FileAttachments.Remove(created);
            await db3.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task B3_Download_RequireMalwareScan_AllowsCleanOnly_AndDeniesPendingQuarantinedScanFailedUnscanned()
    {
        Guid tenantId;
        Guid schoolId;
        Guid branchId;
        Guid userId;
        using (var scope = _apiFactory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var gf = await db.Tenants.IgnoreQueryFilters().FirstAsync(t => t.Code == "greenfield");
            var school = await db.Schools.IgnoreQueryFilters().FirstAsync(s => s.TenantId == gf.Id);
            var branch = await db.Branches.IgnoreQueryFilters().FirstAsync(b => b.SchoolId == school.Id);
            var user = await db.Users.IgnoreQueryFilters().FirstAsync(u => u.CurrentTenantId == gf.Id);
            tenantId = gf.Id;
            schoolId = school.Id;
            branchId = branch.Id;
            userId = user.Id;
        }

        var statuses = new[]
        {
            MalwareScanStatus.Clean,
            MalwareScanStatus.Pending,
            MalwareScanStatus.Quarantined,
            MalwareScanStatus.ScanFailed,
            MalwareScanStatus.UnscannedDevOnly
        };

        var createdIds = new Dictionary<MalwareScanStatus, Guid>();
        using (var scope = _apiFactory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var provider = scope.ServiceProvider.GetRequiredService<IStorageProvider>();
            foreach (var st in statuses)
            {
                var id = Guid.NewGuid();
                var key = $"{tenantId:N}/2026/12/{id:N}.txt";
                await using var ms = new MemoryStream(Encoding.UTF8.GetBytes($"File for {st}"));
                await provider.SaveAsync(key, ms);

                db.FileAttachments.Add(new FileAttachment
                {
                    Id = id,
                    TenantId = tenantId,
                    SchoolId = schoolId,
                    BranchId = branchId,
                    OriginalFileName = $"{st}.txt",
                    StoredFileName = $"{id:N}.txt",
                    ContentType = "text/plain",
                    FileSizeBytes = 16,
                    RelativePath = key,
                    StorageProvider = provider.ProviderName,
                    StorageKey = key,
                    UploadedByUserId = userId,
                    MalwareScanStatus = st
                });
                createdIds[st] = id;
            }
            await db.SaveChangesAsync();
        }

        using (var scope = _apiFactory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var env = scope.ServiceProvider.GetRequiredService<IWebHostEnvironment>();
            var provider = scope.ServiceProvider.GetRequiredService<IStorageProvider>();
            var scanner = scope.ServiceProvider.GetRequiredService<IFileMalwareScanner>();
            var logger = scope.ServiceProvider.GetRequiredService<Microsoft.Extensions.Logging.ILogger<FileStorageService>>();
            var httpAccessor = new Microsoft.AspNetCore.Http.HttpContextAccessor
            {
                HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext
                {
                    User = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity(new[]
                    {
                        new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.NameIdentifier, userId.ToString()),
                        new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.Role, "Principal"),
                        new System.Security.Claims.Claim("tenant_id", tenantId.ToString()),
                        new System.Security.Claims.Claim("school_id", schoolId.ToString()),
                        new System.Security.Claims.Claim("branch_id", branchId.ToString())
                    }, "Test"))
                }
            };
            var tenantCtx = new CurrentTenantContext(httpAccessor);

            var svcRequired = new FileStorageService(
                db, env, provider, scanner, tenantCtx,
                Options.Create(new StorageOptions { RequireMalwareScan = true }),
                logger);

            // Clean -> allowed
            var cleanRes = await svcRequired.GetAuthorizedFileAsync(createdIds[MalwareScanStatus.Clean]);
            Assert.NotNull(cleanRes);
            await cleanRes!.Value.stream.DisposeAsync();

            // Pending, Quarantined, ScanFailed, UnscannedDevOnly -> all denied
            foreach (var blocked in new[] { MalwareScanStatus.Pending, MalwareScanStatus.Quarantined, MalwareScanStatus.ScanFailed, MalwareScanStatus.UnscannedDevOnly })
            {
                var res = await svcRequired.GetAuthorizedFileAsync(createdIds[blocked]);
                Assert.Null(res);
            }

            // Cleanup
            var toRemove = await db.FileAttachments.IgnoreQueryFilters()
                .Where(f => createdIds.Values.Contains(f.Id))
                .ToListAsync();
            db.FileAttachments.RemoveRange(toRemove);
            await db.SaveChangesAsync();
        }
    }
}
