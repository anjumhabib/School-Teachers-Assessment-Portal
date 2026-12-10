using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using EduScope.Contracts.Auth;
using EduScope.Contracts.Common;
using EduScope.Contracts.Staff;
using EduScope.Domain.Entities.Tenancy;
using EduScope.Domain.Enums;
using EduScope.Infrastructure.Identity;
using EduScope.Infrastructure.Persistence;
using EduScope.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EduScope.IntegrationTests;

[Collection(EduScopeTestCollection.Name)]
public class StaffDebt01ManagementIntegrationTests : IClassFixture<EduScopeApiTestFactory>
{
    private readonly EduScopeApiTestFactory _factory;
    private readonly HttpClient _client;

    public StaffDebt01ManagementIntegrationTests(EduScopeApiTestFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    private async Task<LoginResponse> LoginAsync(string email, string password = "Password123!")
    {
        var resp = await _client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, password));
        resp.EnsureSuccessStatusCode();
        var body = await resp.Content.ReadFromJsonAsync<ApiResponse<LoginResponse>>();
        return body!.Data!;
    }

    private async Task<HttpResponseMessage> SendJsonAsync(HttpMethod method, string url, string token, object? payload = null)
    {
        using var req = new HttpRequestMessage(method, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (payload != null)
        {
            req.Content = JsonContent.Create(payload);
        }
        return await _client.SendAsync(req);
    }

    private async Task<(Guid BranchId, Guid SchoolId, Guid TenantId)> GetGreenfieldBranchAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
        var branch = await db.Branches.IgnoreQueryFilters()
            .Where(b => !b.IsDeleted)
            .OrderBy(b => b.CreatedAtUtc)
            .FirstAsync();
        return (branch.Id, branch.SchoolId, branch.TenantId);
    }

    [Fact]
    public async Task StaffLifecycle_EditProfile_ChangeRole_RevokeSession_Deactivate_Reactivate_And_PasswordReset()
    {
        var principalLogin = await LoginAsync("nadia@greenfield.edu.pk");
        var (branchId, _, tenantId) = await GetGreenfieldBranchAsync();

        var uniqueEmail = $"staff.debt01.{Guid.NewGuid():N}@greenfield.edu.pk";
        var updatedEmail = $"staff.debt01.edited.{Guid.NewGuid():N}@greenfield.edu.pk";

        // 1. Create Staff
        var createResp = await SendJsonAsync(HttpMethod.Post, "/api/v1/staff", principalLogin.Token, new CreateStaffRequest
        {
            FullName = "Tariq Test Staff",
            Email = uniqueEmail,
            PhoneNumber = "0300-1112233",
            Role = "Teacher",
            BranchId = branchId,
            Password = "Password123!"
        });
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var created = (await createResp.Content.ReadFromJsonAsync<ApiResponse<StaffDto>>())!.Data!;
        var targetUserId = created.UserId;

        // 2. Grant a scope rule to verify scope history is preserved across role changes
        var grantResp = await SendJsonAsync(HttpMethod.Post, $"/api/v1/staff/{targetUserId}/scopes", principalLogin.Token, new CreateScopeGrantRequest
        {
            UserId = targetUserId,
            BranchId = branchId,
            Role = "Teacher",
            ScopedGrade = "Grade 7"
        });
        grantResp.EnsureSuccessStatusCode();

        // 3. Log in as target user to obtain an active session JWT
        var targetSession1 = await LoginAsync(uniqueEmail, "Password123!");
        var meCheck1 = await SendJsonAsync(HttpMethod.Get, "/api/v1/auth/me", targetSession1.Token);
        Assert.Equal(HttpStatusCode.OK, meCheck1.StatusCode);

        // 4. Edit profile + Change Account Role (Teacher -> Coordinator)
        var editResp = await SendJsonAsync(HttpMethod.Put, $"/api/v1/staff/{targetUserId}", principalLogin.Token, new UpdateStaffRequest
        {
            FullName = "Tariq Updated Name",
            Email = updatedEmail,
            PhoneNumber = "0301-9998877",
            Role = "Coordinator",
            IsActive = true
        });
        editResp.EnsureSuccessStatusCode();
        var edited = (await editResp.Content.ReadFromJsonAsync<ApiResponse<StaffDto>>())!.Data!;
        Assert.Equal("Tariq Updated Name", edited.FullName);
        Assert.Equal(updatedEmail, edited.Email);
        Assert.Equal("0301-9998877", edited.PhoneNumber);
        Assert.Equal("Coordinator", edited.Role);
        Assert.Equal(2, edited.ActiveScopesCount);

        // Reload via GET to confirm persistence
        var reloadResp = await SendJsonAsync(HttpMethod.Get, $"/api/v1/staff/{targetUserId}", principalLogin.Token);
        reloadResp.EnsureSuccessStatusCode();
        var reloaded = (await reloadResp.Content.ReadFromJsonAsync<ApiResponse<StaffDto>>())!.Data!;
        Assert.Equal("Tariq Updated Name", reloaded.FullName);
        Assert.Equal("Coordinator", reloaded.Role);

        // Verify all authoritative stores agree & UserScopeGrant preserved
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var identityUser = await userManager.FindByIdAsync(targetUserId.ToString());
            Assert.NotNull(identityUser);
            var identityRoles = await userManager.GetRolesAsync(identityUser!);
            Assert.Single(identityRoles);
            Assert.Equal("Coordinator", identityRoles[0]);

            var membership = await db.UserTenantMemberships.IgnoreQueryFilters()
                .FirstAsync(m => m.UserId == targetUserId && m.TenantId == tenantId && !m.IsDeleted);
            Assert.Equal(SystemRole.Coordinator, membership.PrimaryRole);

            var grants = await db.UserScopeGrants.IgnoreQueryFilters()
                .Where(g => g.UserId == targetUserId && g.TenantId == tenantId && g.IsActive && !g.IsDeleted)
                .ToListAsync();
            Assert.Equal(2, grants.Count);
            Assert.All(grants, g => Assert.Equal(SystemRole.Teacher, g.Role));
        }

        // 5. Confirm old JWT session is immediately revoked after role/email change
        var revokedCheck = await SendJsonAsync(HttpMethod.Get, "/api/v1/auth/me", targetSession1.Token);
        Assert.Equal(HttpStatusCode.Unauthorized, revokedCheck.StatusCode);

        // 6. Fresh login with updated email & new role
        var targetSession2 = await LoginAsync(updatedEmail, "Password123!");
        Assert.Equal("Coordinator", targetSession2.User.Role);

        // 7. Deactivate user -> old session fails, new login fails, records preserved
        var deactResp = await SendJsonAsync(HttpMethod.Post, $"/api/v1/staff/{targetUserId}/deactivate", principalLogin.Token,
            new StaffStatusChangeRequest { Reason = "End of contract" });
        deactResp.EnsureSuccessStatusCode();

        var afterDeactMe = await SendJsonAsync(HttpMethod.Get, "/api/v1/auth/me", targetSession2.Token);
        Assert.Equal(HttpStatusCode.Unauthorized, afterDeactMe.StatusCode);

        var deactLoginAttempt = await _client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(updatedEmail, "Password123!"));
        Assert.Equal(HttpStatusCode.Unauthorized, deactLoginAttempt.StatusCode);

        // Password reset must be blocked while inactive
        var resetWhileInactive = await SendJsonAsync(HttpMethod.Post, $"/api/v1/staff/{targetUserId}/password-reset/request", principalLogin.Token);
        Assert.Equal(HttpStatusCode.BadRequest, resetWhileInactive.StatusCode);

        // 8. Reactivate user -> fresh login succeeds
        var reactResp = await SendJsonAsync(HttpMethod.Post, $"/api/v1/staff/{targetUserId}/activate", principalLogin.Token,
            new StaffStatusChangeRequest { Reason = "Rehired" });
        reactResp.EnsureSuccessStatusCode();

        var targetSession3 = await LoginAsync(updatedEmail, "Password123!");
        Assert.Equal("Coordinator", targetSession3.User.Role);

        // 9. Identity-backed single-use password reset link flow
        var resetReqResp = await SendJsonAsync(HttpMethod.Post, $"/api/v1/staff/{targetUserId}/password-reset/request", principalLogin.Token);
        resetReqResp.EnsureSuccessStatusCode();
        var resetLinkData = (await resetReqResp.Content.ReadFromJsonAsync<ApiResponse<AdminPasswordResetLinkResponse>>())!.Data!;
        Assert.False(string.IsNullOrWhiteSpace(resetLinkData.ResetToken));
        Assert.Contains("/auth/reset-password", resetLinkData.ResetUrlPath);

        // Complete reset with new password
        var completeResp = await _client.PostAsJsonAsync("/api/v1/auth/reset-password",
            new CompletePasswordResetRequest(targetUserId, resetLinkData.ResetToken, "NewSecure@2026"));
        completeResp.EnsureSuccessStatusCode();

        // Reusing the same token must fail (single-use)
        var reuseResp = await _client.PostAsJsonAsync("/api/v1/auth/reset-password",
            new CompletePasswordResetRequest(targetUserId, resetLinkData.ResetToken, "Another@2026"));
        Assert.Equal(HttpStatusCode.BadRequest, reuseResp.StatusCode);

        // Old session3 must be revoked after password reset
        var afterResetMe = await SendJsonAsync(HttpMethod.Get, "/api/v1/auth/me", targetSession3.Token);
        Assert.Equal(HttpStatusCode.Unauthorized, afterResetMe.StatusCode);

        // Old password fails, new password succeeds
        var oldPwdLogin = await _client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(updatedEmail, "Password123!"));
        Assert.Equal(HttpStatusCode.Unauthorized, oldPwdLogin.StatusCode);
        var newPwdLogin = await LoginAsync(updatedEmail, "NewSecure@2026");
        Assert.Equal(targetUserId, newPwdLogin.User.Id);

        // 10. AuditLog verification: expected actions recorded, zero secrets stored
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var logs = await db.AuditLogs.IgnoreQueryFilters()
                .Where(a => a.EntityId == targetUserId.ToString())
                .ToListAsync();

            Assert.Contains(logs, l => l.Action == "Staff.Created");
            Assert.Contains(logs, l => l.Action == "Staff.ProfileUpdated");
            Assert.Contains(logs, l => l.Action == "Staff.RoleChanged");
            Assert.Contains(logs, l => l.Action == "Staff.Deactivated");
            Assert.Contains(logs, l => l.Action == "Staff.Reactivated");
            Assert.Contains(logs, l => l.Action == "Staff.PasswordResetRequested");
            Assert.Contains(logs, l => l.Action == "Staff.PasswordResetCompleted");

            foreach (var l in logs)
            {
                var combined = (l.OldValuesJson ?? "") + (l.NewValuesJson ?? "");
                Assert.DoesNotContain("NewSecure@2026", combined);
                Assert.DoesNotContain("Password123!", combined);
                Assert.DoesNotContain(resetLinkData.ResetToken, combined);
            }
        }
    }

    [Fact]
    public async Task Authorization_And_SafetyGuards_BlockUnauthorizedRoles_Escalation_SelfDeactivation_And_CrossTenant()
    {
        var principalLogin = await LoginAsync("nadia@greenfield.edu.pk");
        var coordinatorLogin = await LoginAsync("sana@greenfield.edu.pk");
        var teacherLogin = await LoginAsync("ayesha@greenfield.edu.pk");
        var beaconOwnerLogin = await LoginAsync("owner@beacon.edu.pk");

        // 1. Coordinator & Teacher cannot edit, deactivate, or reset passwords (403 Forbidden)
        var coordEdit = await SendJsonAsync(HttpMethod.Put, $"/api/v1/staff/{teacherLogin.User.Id}", coordinatorLogin.Token, new UpdateStaffRequest
        {
            FullName = "Tampered",
            Email = teacherLogin.User.Email,
            Role = "Teacher",
            IsActive = true
        });
        Assert.Equal(HttpStatusCode.Forbidden, coordEdit.StatusCode);

        var teacherDeact = await SendJsonAsync(HttpMethod.Post, $"/api/v1/staff/{coordinatorLogin.User.Id}/deactivate", teacherLogin.Token, new StaffStatusChangeRequest());
        Assert.Equal(HttpStatusCode.Forbidden, teacherDeact.StatusCode);

        var coordReset = await SendJsonAsync(HttpMethod.Post, $"/api/v1/staff/{teacherLogin.User.Id}/password-reset/request", coordinatorLogin.Token);
        Assert.Equal(HttpStatusCode.Forbidden, coordReset.StatusCode);

        // 2. Principal cannot escalate a user to PlatformAdmin or Owner, or change own role
        var escalateAdmin = await SendJsonAsync(HttpMethod.Put, $"/api/v1/staff/{teacherLogin.User.Id}", principalLogin.Token, new UpdateStaffRequest
        {
            FullName = teacherLogin.User.FullName,
            Email = teacherLogin.User.Email,
            Role = "PlatformAdmin",
            IsActive = true
        });
        Assert.Equal(HttpStatusCode.Forbidden, escalateAdmin.StatusCode);

        var selfRoleChange = await SendJsonAsync(HttpMethod.Put, $"/api/v1/staff/{principalLogin.User.Id}", principalLogin.Token, new UpdateStaffRequest
        {
            FullName = principalLogin.User.FullName,
            Email = principalLogin.User.Email,
            Role = "Owner",
            IsActive = true
        });
        Assert.Equal(HttpStatusCode.Forbidden, selfRoleChange.StatusCode);

        // 3. Self-deactivation blocked
        var selfDeact = await SendJsonAsync(HttpMethod.Post, $"/api/v1/staff/{principalLogin.User.Id}/deactivate", principalLogin.Token, new StaffStatusChangeRequest());
        Assert.Equal(HttpStatusCode.BadRequest, selfDeact.StatusCode);

        // 4. Cross-tenant modification blocked (Beacon Owner cannot edit Greenfield Teacher)
        var crossTenantEdit = await SendJsonAsync(HttpMethod.Put, $"/api/v1/staff/{teacherLogin.User.Id}", beaconOwnerLogin.Token, new UpdateStaffRequest
        {
            FullName = "Cross Tenant Tamper",
            Email = teacherLogin.User.Email,
            Role = "Teacher",
            IsActive = true
        });
        Assert.Equal(HttpStatusCode.NotFound, crossTenantEdit.StatusCode);

        // 5. Duplicate email rejected
        var dupEmail = await SendJsonAsync(HttpMethod.Put, $"/api/v1/staff/{teacherLogin.User.Id}", principalLogin.Token, new UpdateStaffRequest
        {
            FullName = teacherLogin.User.FullName,
            Email = coordinatorLogin.User.Email,
            Role = "Teacher",
            IsActive = true
        });
        Assert.Equal(HttpStatusCode.BadRequest, dupEmail.StatusCode);

        // 6. Last-administrator guard: Beacon has only 1 Owner (owner@beacon.edu.pk); create a disposable tenant with 1 Principal and verify deactivation is blocked
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        var isoTenant = new Tenant { Name = "Solo Admin Academy", Code = $"SOLO_{Guid.NewGuid():N}"[..12], Status = TenantStatus.Active };
        db.Tenants.Add(isoTenant);
        await db.SaveChangesAsync();

        var soloPrincipalEmail = $"solo.principal.{Guid.NewGuid():N}@solo.edu.pk";
        var soloPrincipal = new ApplicationUser
        {
            UserName = soloPrincipalEmail,
            Email = soloPrincipalEmail,
            FullName = "Solo Principal",
            CurrentTenantId = isoTenant.Id,
            EmailConfirmed = true,
            IsActive = true
        };
        await userManager.CreateAsync(soloPrincipal, "Password123!");
        await userManager.AddToRoleAsync(soloPrincipal, "Principal");

        var soloAdminEmail = $"solo.admin.{Guid.NewGuid():N}@solo.edu.pk";
        var soloAdmin = new ApplicationUser
        {
            UserName = soloAdminEmail,
            Email = soloAdminEmail,
            FullName = "Solo Admin",
            CurrentTenantId = isoTenant.Id,
            EmailConfirmed = true,
            IsActive = true
        };
        await userManager.CreateAsync(soloAdmin, "Password123!");
        await userManager.AddToRoleAsync(soloAdmin, "SchoolAdmin");

        db.DomainUsers.Add(new EduScope.Domain.Entities.Identity.User { Id = soloPrincipal.Id, Email = soloPrincipalEmail, FullName = "Solo Principal", IsActive = true });
        db.DomainUsers.Add(new EduScope.Domain.Entities.Identity.User { Id = soloAdmin.Id, Email = soloAdminEmail, FullName = "Solo Admin", IsActive = true });
        db.UserTenantMemberships.Add(new EduScope.Domain.Entities.Identity.UserTenantMembership { UserId = soloPrincipal.Id, TenantId = isoTenant.Id, PrimaryRole = SystemRole.Principal, IsActive = true });
        db.UserTenantMemberships.Add(new EduScope.Domain.Entities.Identity.UserTenantMembership { UserId = soloAdmin.Id, TenantId = isoTenant.Id, PrimaryRole = SystemRole.SchoolAdmin, IsActive = true });
        await db.SaveChangesAsync();

        var soloAdminLogin = await LoginAsync(soloAdminEmail);
        var lastPrincipalDeact = await SendJsonAsync(HttpMethod.Post, $"/api/v1/staff/{soloPrincipal.Id}/deactivate", soloAdminLogin.Token, new StaffStatusChangeRequest());
        Assert.Equal(HttpStatusCode.BadRequest, lastPrincipalDeact.StatusCode);
    }

    [Fact]
    public async Task Blocker01_CrossTenantAccountAttachment_CaseInsensitive_ForgedMembership_And_ConcurrentCreation_AreBlocked()
    {
        var gfPrincipal = await LoginAsync("nadia@greenfield.edu.pk");
        var beaconOwner = await LoginAsync("owner@beacon.edu.pk");
        var (gfBranchId, _, gfTenantId) = await GetGreenfieldBranchAsync();

        Guid beaconBranchId;
        Guid beaconTenantId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var beaconBranch = await db.Branches.IgnoreQueryFilters()
                .Where(b => !b.IsDeleted && b.TenantId != gfTenantId)
                .FirstAsync();
            beaconBranchId = beaconBranch.Id;
            beaconTenantId = beaconBranch.TenantId;
        }

        // Create a fresh Greenfield Teacher and sign them in
        var targetEmail = $"gf.protected.{Guid.NewGuid():N}@greenfield.edu.pk";
        var createRes = await SendJsonAsync(HttpMethod.Post, "/api/v1/staff", gfPrincipal.Token, new CreateStaffRequest
        {
            FullName = "Greenfield Protected Teacher",
            Email = targetEmail,
            PhoneNumber = "0300-1110000",
            Role = "Teacher",
            BranchId = gfBranchId,
            Password = "Password123!"
        });
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);
        var targetUserId = (await createRes.Content.ReadFromJsonAsync<ApiResponse<StaffDto>>())!.Data!.UserId;

        var gfSession = await LoginAsync(targetEmail, "Password123!");
        string origStamp;
        string origHash;
        using (var scope = _factory.Services.CreateScope())
        {
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var u = await userManager.FindByIdAsync(targetUserId.ToString());
            origStamp = u!.SecurityStamp!;
            origHash = u.PasswordHash!;
        }

        // Test A: Beacon Owner attempts to attach Greenfield Teacher's email -> MUST FAIL
        var attachAttempt = await SendJsonAsync(HttpMethod.Post, "/api/v1/staff", beaconOwner.Token, new CreateStaffRequest
        {
            FullName = "Hijacked Staff",
            Email = targetEmail,
            Role = "Teacher",
            BranchId = beaconBranchId,
            Password = "Password123!"
        });
        Assert.Equal(HttpStatusCode.BadRequest, attachAttempt.StatusCode);

        // Test B: Case-insensitive collision attempt -> MUST FAIL
        var caseAttempt = await SendJsonAsync(HttpMethod.Post, "/api/v1/staff", beaconOwner.Token, new CreateStaffRequest
        {
            FullName = "Hijacked Case",
            Email = targetEmail.ToUpperInvariant(),
            Role = "Teacher",
            BranchId = beaconBranchId,
            Password = "Password123!"
        });
        Assert.Equal(HttpStatusCode.BadRequest, caseAttempt.StatusCode);

        // Assert no Beacon membership created & Greenfield account/session untouched
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var hasBeaconMembership = await db.UserTenantMemberships.IgnoreQueryFilters()
                .AnyAsync(m => m.UserId == targetUserId && m.TenantId == beaconTenantId);
            Assert.False(hasBeaconMembership);

            var u = await userManager.FindByIdAsync(targetUserId.ToString());
            Assert.True(u!.IsActive);
            Assert.Equal(origStamp, u.SecurityStamp);
            Assert.Equal(origHash, u.PasswordHash);
        }

        var gfMeCheck = await SendJsonAsync(HttpMethod.Get, "/api/v1/auth/me", gfSession.Token);
        Assert.Equal(HttpStatusCode.OK, gfMeCheck.StatusCode);

        // Test C: Simulate inconsistent/forged cross-tenant UserTenantMembership -> global mutations MUST FAIL
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            db.UserTenantMemberships.Add(new EduScope.Domain.Entities.Identity.UserTenantMembership
            {
                UserId = targetUserId,
                TenantId = beaconTenantId,
                PrimaryRole = SystemRole.Teacher,
                IsActive = true
            });
            await db.SaveChangesAsync();
        }

        Assert.Equal(HttpStatusCode.NotFound, (await SendJsonAsync(HttpMethod.Put, $"/api/v1/staff/{targetUserId}", beaconOwner.Token,
            new UpdateStaffRequest { FullName = "Tampered", Email = targetEmail, Role = "Coordinator", IsActive = true })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SendJsonAsync(HttpMethod.Post, $"/api/v1/staff/{targetUserId}/deactivate", beaconOwner.Token,
            new StaffStatusChangeRequest { Reason = "Forged" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SendJsonAsync(HttpMethod.Post, $"/api/v1/staff/{targetUserId}/activate", beaconOwner.Token,
            new StaffStatusChangeRequest { Reason = "Forged" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SendJsonAsync(HttpMethod.Post, $"/api/v1/staff/{targetUserId}/password-reset/request", beaconOwner.Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SendJsonAsync(HttpMethod.Post, $"/api/v1/staff/{targetUserId}/password-reset", beaconOwner.Token,
            new AdminSetPasswordRequest { NewPassword = "Tampered@2026" })).StatusCode);

        // Greenfield session still valid after all forged-membership attacks
        Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(HttpMethod.Get, "/api/v1/auth/me", gfSession.Token)).StatusCode);

        // Test D: Concurrent creation with same normalized email -> only 1 succeeds
        var concurrentEmail = $"concurrent.{Guid.NewGuid():N}@greenfield.edu.pk";
        var tasks = Enumerable.Range(0, 4).Select(i => SendJsonAsync(HttpMethod.Post, "/api/v1/staff", gfPrincipal.Token, new CreateStaffRequest
        {
            FullName = $"Concurrent {i}",
            Email = i % 2 == 0 ? concurrentEmail : concurrentEmail.ToUpperInvariant(),
            Role = "Teacher",
            BranchId = gfBranchId,
            Password = "Password123!"
        })).ToArray();
        var responses = await Task.WhenAll(tasks);
        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(3, responses.Count(r => r.StatusCode == HttpStatusCode.BadRequest));
    }

    [Fact]
    public async Task Gap02_PasswordResetEndpoints_EmitNoStoreAndNoReferrerHeaders_OnSuccessAndError()
    {
        var principal = await LoginAsync("nadia@greenfield.edu.pk");
        var teacher = await LoginAsync("ayesha@greenfield.edu.pk");

        var reqResp = await SendJsonAsync(HttpMethod.Post, $"/api/v1/staff/{teacher.User.Id}/password-reset/request", principal.Token);
        reqResp.EnsureSuccessStatusCode();
        AssertSensitiveHeaders(reqResp);

        var badAdminReset = await SendJsonAsync(HttpMethod.Post, $"/api/v1/staff/{teacher.User.Id}/password-reset", principal.Token,
            new AdminSetPasswordRequest { NewPassword = "12" });
        Assert.Equal(HttpStatusCode.BadRequest, badAdminReset.StatusCode);
        AssertSensitiveHeaders(badAdminReset);

        var badAnonReset = await _client.PostAsJsonAsync("/api/v1/auth/reset-password",
            new CompletePasswordResetRequest(teacher.User.Id, "invalid-token", "Password123!"));
        Assert.Equal(HttpStatusCode.BadRequest, badAnonReset.StatusCode);
        AssertSensitiveHeaders(badAnonReset);
    }

    private static void AssertSensitiveHeaders(HttpResponseMessage resp)
    {
        Assert.True(resp.Headers.CacheControl != null && resp.Headers.CacheControl.NoStore && resp.Headers.CacheControl.Private,
            "Cache-Control must include private, no-store");
        Assert.Contains("no-cache", resp.Headers.Pragma.ToString(), StringComparison.OrdinalIgnoreCase);
        Assert.True(resp.Headers.TryGetValues("Referrer-Policy", out var refVals) && refVals.Contains("no-referrer"),
            "Referrer-Policy must be no-referrer");
    }

    [Fact]
    public async Task PlatformAdmin_SupportContext_RequiresSupportScope_AllowsInScope_BlocksOutOfScopeAndForgedHeaders()
    {
        var platformAdmin = await LoginAsync("admin@eduscope.app", "Admin@123!");
        var gfPrincipal = await LoginAsync("nadia@greenfield.edu.pk");
        var beaconOwner = await LoginAsync("owner@beacon.edu.pk");
        var (gfBranchId, _, gfTenantId) = await GetGreenfieldBranchAsync();

        Guid beaconBranchId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            beaconBranchId = await db.Branches.IgnoreQueryFilters()
                .Where(b => !b.IsDeleted && b.TenantId != gfTenantId)
                .Select(b => b.Id)
                .FirstAsync();
        }

        // Create disposable Greenfield and Beacon staff targets
        var gfEmail = $"pa.gf.{Guid.NewGuid():N}@greenfield.edu.pk";
        var gfCreate = await SendJsonAsync(HttpMethod.Post, "/api/v1/staff", gfPrincipal.Token, new CreateStaffRequest
        {
            FullName = "PA Support Greenfield Staff",
            Email = gfEmail,
            Role = "Teacher",
            BranchId = gfBranchId,
            Password = "Password123!"
        });
        Assert.Equal(HttpStatusCode.Created, gfCreate.StatusCode);
        var gfStaffId = (await gfCreate.Content.ReadFromJsonAsync<ApiResponse<StaffDto>>())!.Data!.UserId;

        var beaconEmail = $"pa.bc.{Guid.NewGuid():N}@beacon.edu.pk";
        var bcCreate = await SendJsonAsync(HttpMethod.Post, "/api/v1/staff", beaconOwner.Token, new CreateStaffRequest
        {
            FullName = "PA Support Beacon Staff",
            Email = beaconEmail,
            Role = "Teacher",
            BranchId = beaconBranchId,
            Password = "Password123!"
        });
        Assert.Equal(HttpStatusCode.Created, bcCreate.StatusCode);
        var bcStaffId = (await bcCreate.Content.ReadFromJsonAsync<ApiResponse<StaffDto>>())!.Data!.UserId;

        // 1. PlatformAdmin WITHOUT support context -> 403 Forbidden
        var noSupportResp = await SendJsonAsync(HttpMethod.Put, $"/api/v1/staff/{gfStaffId}", platformAdmin.Token, new UpdateStaffRequest
        {
            FullName = "No Support Context",
            Email = gfEmail,
            Role = "Teacher",
            IsActive = true
        });
        Assert.Equal(HttpStatusCode.Forbidden, noSupportResp.StatusCode);

        // 2. PlatformAdmin WITH valid Greenfield X-Branch-Context -> 200 OK for Greenfield target
        using (var inScopeReq = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/staff/{gfStaffId}"))
        {
            inScopeReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", platformAdmin.Token);
            inScopeReq.Headers.Add("X-Branch-Context", gfBranchId.ToString());
            inScopeReq.Content = JsonContent.Create(new UpdateStaffRequest
            {
                FullName = "PA In-Scope Updated",
                Email = gfEmail,
                Role = "Teacher",
                IsActive = true
            });
            var inScopeResp = await _client.SendAsync(inScopeReq);
            Assert.Equal(HttpStatusCode.OK, inScopeResp.StatusCode);
        }

        // 3. PlatformAdmin in Greenfield support context CANNOT modify Beacon account (even if corrupted Greenfield membership exists!)
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            db.UserTenantMemberships.Add(new EduScope.Domain.Entities.Identity.UserTenantMembership
            {
                UserId = bcStaffId,
                TenantId = gfTenantId,
                PrimaryRole = SystemRole.Teacher,
                IsActive = true
            });
            await db.SaveChangesAsync();
        }

        using (var outOfScopeReq = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/staff/{bcStaffId}"))
        {
            outOfScopeReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", platformAdmin.Token);
            outOfScopeReq.Headers.Add("X-Branch-Context", gfBranchId.ToString());
            outOfScopeReq.Content = JsonContent.Create(new UpdateStaffRequest
            {
                FullName = "Out Of Support Scope",
                Email = beaconEmail,
                Role = "Coordinator",
                IsActive = true
            });
            var outOfScopeResp = await _client.SendAsync(outOfScopeReq);
            Assert.Equal(HttpStatusCode.NotFound, outOfScopeResp.StatusCode);
        }

        // 4. Ordinary Principal sending forged Beacon X-Branch-Context header -> denied (404 NotFound)
        using (var forgedHeaderReq = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/staff/{bcStaffId}"))
        {
            forgedHeaderReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", gfPrincipal.Token);
            forgedHeaderReq.Headers.Add("X-Branch-Context", beaconBranchId.ToString());
            forgedHeaderReq.Content = JsonContent.Create(new UpdateStaffRequest
            {
                FullName = "Forged Branch Header",
                Email = beaconEmail,
                Role = "Coordinator",
                IsActive = true
            });
            var forgedResp = await _client.SendAsync(forgedHeaderReq);
            Assert.Equal(HttpStatusCode.NotFound, forgedResp.StatusCode);
        }
    }
}
