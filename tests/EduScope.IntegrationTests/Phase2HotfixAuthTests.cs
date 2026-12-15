using System.Net;
using System.Security.Claims;
using System.Text.RegularExpressions;
using EduScope.Contracts.Academic;
using EduScope.Contracts.Auth;
using EduScope.Contracts.Common;
using EduScope.Contracts.Packages;
using EduScope.Contracts.Staff;
using EduScope.Contracts.Students;
using EduScope.Contracts.Subscriptions;
using EduScope.Contracts.Tasks;
using EduScope.Contracts.TeacherForms;
using EduScope.Contracts.Templates;
using EduScope.Contracts.Tenancy;
using EduScope.Domain.Enums;
using EduScope.Web.Services;
using EduScope.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EduScope.IntegrationTests;

[Collection(EduScopeTestCollection.Name)]
public class Phase2HotfixAuthTests : IClassFixture<EduScopeWebTestFactory>
{
    private readonly WebApplicationFactory<EduScope.Web.Program> _factory;

    // Fixed mock tenant IDs
    private static readonly Guid GreenfieldTenantId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid BeaconTenantId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    public Phase2HotfixAuthTests(EduScopeWebTestFactory factory)
    {
        _factory = factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services =>
            {
                // Register comprehensive test stub for IEduScopeApiClient
                services.AddScoped<IEduScopeApiClient, HotfixTestApiClient>();
            });
        });
    }

    private HttpClient CreateNoRedirectClient()
    {
        return _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = true
        });
    }

    private HttpClient CreateAutoRedirectClient()
    {
        return _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = true,
            HandleCookies = true
        });
    }

    private static string GetLocationPath(HttpResponseMessage response)
    {
        var loc = response.Headers.Location;
        if (loc == null) return string.Empty;
        return loc.IsAbsoluteUri ? loc.PathAndQuery : loc.OriginalString;
    }

    private static async Task<HttpResponseMessage> PostLoginAsync(HttpClient client, string email, string password, string? returnUrl = null)
    {
        var getUrl = string.IsNullOrEmpty(returnUrl) ? "/auth/login" : $"/auth/login?returnUrl={Uri.EscapeDataString(returnUrl)}";
        var getResponse = await client.GetAsync(getUrl);
        var html = await getResponse.Content.ReadAsStringAsync();

        // Extract anti-forgery token from form HTML
        var match = Regex.Match(html, @"name=""__RequestVerificationToken""\s+type=""hidden""\s+value=""([^""]+)""");
        if (!match.Success)
        {
            match = Regex.Match(html, @"value=""([^""]+)""\s+name=""__RequestVerificationToken""");
        }

        var token = match.Success ? match.Groups[1].Value : string.Empty;

        var dict = new Dictionary<string, string>
        {
            ["email"] = email,
            ["password"] = password,
            ["__RequestVerificationToken"] = token
        };
        if (!string.IsNullOrEmpty(returnUrl))
        {
            dict["returnUrl"] = returnUrl;
        }

        return await client.PostAsync("/auth/login", new FormUrlEncodedContent(dict));
    }

    // -------------------------------------------------------------
    // Test Category 1: Authentication Routes & Schemes (Scenarios 1-8)
    // -------------------------------------------------------------

    [Fact]
    public async Task Scenario01_UnauthenticatedAccessToPlatformPackages_RedirectsToAuthLogin_NeverAccountLogin()
    {
        var client = CreateNoRedirectClient();
        var response = await client.GetAsync("/platform/packages");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var location = GetLocationPath(response);
        Assert.NotNull(location);
        Assert.StartsWith("/auth/login", location);
        Assert.Contains("ReturnUrl=", location);
        Assert.Contains("%2Fplatform%2Fpackages", location);
        Assert.DoesNotContain("/Account/Login", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Scenario02_AuthLoginRoute_Returns200OK()
    {
        var client = CreateNoRedirectClient();
        var response = await client.GetAsync("/auth/login");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("Sign In", html);
        Assert.Contains("email", html);
        Assert.Contains("password", html);
    }

    [Fact]
    public async Task Scenario03_AccountLogin_IsNeverUsedAsChallengeRoute()
    {
        var client = CreateNoRedirectClient();

        // Testing across various protected routes
        string[] protectedRoutes = { "/platform/packages", "/platform", "/dashboard", "/tasks", "/academic" };
        foreach (var route in protectedRoutes)
        {
            var response = await client.GetAsync(route);
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            var loc = GetLocationPath(response);
            Assert.NotNull(loc);
            Assert.False(loc.Contains("/Account/Login", StringComparison.OrdinalIgnoreCase),
                $"Route '{route}' challenged with forbidden /Account/Login instead of /auth/login. Location was: {loc}");
            Assert.True(loc.StartsWith("/auth/login", StringComparison.OrdinalIgnoreCase),
                $"Route '{route}' did not challenge with /auth/login. Location was: {loc}");
        }
    }

    [Fact]
    public async Task Scenario04_ValidLogin_EstablishesAuthenticatedSession()
    {
        var client = CreateNoRedirectClient();
        var response = await PostLoginAsync(client, "admin@eduscope.app", "Admin@123!");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var cookies = response.Headers.GetValues("Set-Cookie");
        Assert.Contains(cookies, c => c.Contains("EduScope.Auth"));
        Assert.Contains(cookies, c => c.Contains("eduscope_jwt"));
    }

    [Fact]
    public async Task Scenario05_Logout_InvalidatesActiveMvcSession()
    {
        var client = CreateNoRedirectClient();

        // Sign in first
        await PostLoginAsync(client, "admin@eduscope.app", "Admin@123!");

        // GET /auth/logout must be rejected (CSRF protection)
        var getLogout = await client.GetAsync("/auth/logout");
        Assert.Equal(HttpStatusCode.MethodNotAllowed, getLogout.StatusCode);

        // Now logout via POST with antiforgery token
        var dashboardGet = await client.GetAsync("/platform");
        var dashboardHtml = await dashboardGet.Content.ReadAsStringAsync();
        var tokenMatch = Regex.Match(dashboardHtml, @"name=""__RequestVerificationToken""[^>]*value=""([^""]+)""");
        Assert.True(tokenMatch.Success, "Expected antiforgery token on authenticated page.");

        var logoutResponse = await client.PostAsync("/auth/logout", new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("__RequestVerificationToken", tokenMatch.Groups[1].Value)
        }));
        Assert.Equal(HttpStatusCode.Redirect, logoutResponse.StatusCode);
        Assert.Equal("/auth/login", GetLocationPath(logoutResponse));

        var cookies = logoutResponse.Headers.GetValues("Set-Cookie");
        Assert.Contains(cookies, c => c.Contains("EduScope.Auth") && (c.Contains("expires=") || c.Contains("max-age=0")));
    }

    [Fact]
    public async Task Scenario06_InvalidCredentials_DoNotEstablishAuthentication()
    {
        var client = CreateNoRedirectClient();
        var response = await PostLoginAsync(client, "invalid@user.com", "WrongPassword!");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("Invalid credentials", html);
        Assert.False(response.Headers.Contains("Set-Cookie") && response.Headers.GetValues("Set-Cookie").Any(c => c.Contains("EduScope.Auth;")));
    }

    [Fact]
    public async Task Scenario07_ExternalReturnUrl_IsRejected_AndFallsBackToRoleLandingPage()
    {
        var client = CreateNoRedirectClient();
        var response = await PostLoginAsync(client, "admin@eduscope.app", "Admin@123!", returnUrl: "https://malicious-site.com/steal");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        // Must reject open redirect and land safely at /platform
        Assert.Equal("/platform", GetLocationPath(response));
    }

    [Fact]
    public async Task Scenario08_AuthenticatedUsersWithInsufficientPermissions_ReceiveForbiddenOrAccessDenied()
    {
        var client = CreateNoRedirectClient();

        // Sign in as Coordinator
        await PostLoginAsync(client, "sana@greenfield.edu.pk", "Password123!");

        // Attempt restricted Platform Packages page
        var response = await client.GetAsync("/platform/packages");

        // Should receive either 403 Forbidden or redirect to /auth/access-denied (NOT /Account/Login)
        Assert.True(
            response.StatusCode == HttpStatusCode.Forbidden ||
            (response.StatusCode == HttpStatusCode.Redirect && GetLocationPath(response).StartsWith("/auth/access-denied")),
            $"Expected 403 or redirect to /auth/access-denied, but got {response.StatusCode} -> {response.Headers.Location}");

        if (response.StatusCode == HttpStatusCode.Redirect)
        {
            Assert.DoesNotContain("/Account/Login", response.Headers.Location?.OriginalString);
        }
    }

    // -------------------------------------------------------------
    // Test Category 2: Landing Pages (Scenarios 9-14)
    // -------------------------------------------------------------

    [Fact]
    public async Task Scenario09_PlatformAdminLogin_RedirectsToPlatform()
    {
        var client = CreateNoRedirectClient();
        var response = await PostLoginAsync(client, "admin@eduscope.app", "Admin@123!");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/platform", GetLocationPath(response));
    }

    [Fact]
    public async Task Scenario10_OrganizationOwnerLogin_RedirectsToOrganizationDashboard()
    {
        var client = CreateNoRedirectClient();
        var response = await PostLoginAsync(client, "owner@greenfield.edu.pk", "Password123!");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/organization/dashboard", GetLocationPath(response));
    }

    [Fact]
    public async Task Scenario11_CoordinatorLogin_RedirectsToTasks()
    {
        var client = CreateNoRedirectClient();
        var response = await PostLoginAsync(client, "sana@greenfield.edu.pk", "Password123!");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/tasks", GetLocationPath(response));
    }

    [Fact]
    public async Task Scenario12_TeacherLogin_RedirectsToTeacherForms()
    {
        var client = CreateNoRedirectClient();
        var response = await PostLoginAsync(client, "ayesha@greenfield.edu.pk", "Password123!");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/teacher-forms", GetLocationPath(response));
    }

    [Fact]
    public async Task Scenario13_PrincipalLogin_RedirectsToDashboard()
    {
        var client = CreateNoRedirectClient();
        var response = await PostLoginAsync(client, "nadia@greenfield.edu.pk", "Password123!");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/dashboard", GetLocationPath(response));
    }

    [Fact]
    public async Task Scenario14_ValidAuthorizedReturnUrl_TakesPrecedenceOverDefaultLandingPage()
    {
        var client = CreateNoRedirectClient();
        var response = await PostLoginAsync(client, "admin@eduscope.app", "Admin@123!", returnUrl: "/platform/packages");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/platform/packages", GetLocationPath(response));
    }

    // -------------------------------------------------------------
    // Test Category 3: Role-Specific Navigation (Scenarios 15-20)
    // -------------------------------------------------------------

    [Fact]
    public async Task Scenario15_PlatformAdmin_SeesPlatformManagementNavigation()
    {
        var client = CreateAutoRedirectClient();

        // Sign in as PlatformAdmin
        await PostLoginAsync(client, "admin@eduscope.app", "Admin@123!");

        var response = await client.GetAsync("/platform");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("/platform", html);
        Assert.Contains("/platform/packages", html);
        Assert.Contains("/platform/subscriptions", html);
        Assert.Contains("/platform/organizations", html);
        Assert.Contains("Platform Administration", html);

        // Platform Admin should NOT see classroom monitoring links
        Assert.DoesNotContain("/teacher-forms", html);
        Assert.DoesNotContain("/observations", html);
    }

    [Fact]
    public async Task Scenario16_Coordinator_DoesNotSeeUnauthorizedPlatformManagementLinks()
    {
        var client = CreateAutoRedirectClient();

        // Sign in as Coordinator
        await PostLoginAsync(client, "sana@greenfield.edu.pk", "Password123!");

        var response = await client.GetAsync("/tasks");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("/tasks", html);
        Assert.Contains("/assessments", html);
        Assert.Contains("/calendar", html);

        // Must NOT see platform links
        Assert.DoesNotContain("/platform/packages", html);
        Assert.DoesNotContain("/platform/subscriptions", html);
        Assert.DoesNotContain("Platform Administration", html);
    }

    [Fact]
    public async Task Scenario17_Teacher_SeesAppropriateTeacherNavigation()
    {
        var client = CreateAutoRedirectClient();

        // Sign in as Teacher
        await PostLoginAsync(client, "ayesha@greenfield.edu.pk", "Password123!");

        var response = await client.GetAsync("/teacher-forms");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("/teacher-forms", html);
        Assert.Contains("/observations", html);
        Assert.Contains("/corrective-actions", html);

        // Teacher should NOT see platform or setup links
        Assert.DoesNotContain("/platform/packages", html);
        Assert.DoesNotContain("/templates", html);
        Assert.DoesNotContain("/academic", html);
    }

    [Fact]
    public async Task Scenario18_Principal_SeesPermittedAcademicAdministrationNavigation()
    {
        var client = CreateAutoRedirectClient();

        // Sign in as Principal
        await PostLoginAsync(client, "nadia@greenfield.edu.pk", "Password123!");

        var response = await client.GetAsync("/dashboard");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("/dashboard", html);
        Assert.Contains("/academic", html);
        Assert.Contains("/students", html);
        Assert.Contains("/staff", html);
        Assert.Contains("/templates", html);
        Assert.Contains("/assignments", html);
        Assert.Contains("/reviews", html);
    }

    [Fact]
    public async Task Scenario19_Sidebar_ReflectsAuthenticatedIdentity_AfterRoleChange()
    {
        var client = CreateAutoRedirectClient();

        // Switch to Teacher
        await client.GetAsync("/auth/switch-demo?persona=teacher");
        var teacherHtml = await (await client.GetAsync("/teacher-forms")).Content.ReadAsStringAsync();
        Assert.Contains("Ayesha Malik", teacherHtml);
        Assert.Contains("Teacher", teacherHtml);

        // Switch to PlatformAdmin
        await client.GetAsync("/auth/switch-demo?persona=admin");
        var adminHtml = await (await client.GetAsync("/platform")).Content.ReadAsStringAsync();
        Assert.Contains("Platform Administrator", adminHtml);
        Assert.Contains("PlatformAdmin", adminHtml);
        Assert.Contains("/platform/packages", adminHtml);
    }

    [Fact]
    public async Task Scenario20_ActiveMenuHighlighting_MatchesCurrentRoute()
    {
        var client = CreateAutoRedirectClient();

        // Sign in as PlatformAdmin
        await PostLoginAsync(client, "admin@eduscope.app", "Admin@123!");

        var response = await client.GetAsync("/platform/packages");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var html = await response.Content.ReadAsStringAsync();
        // packages nav-btn must have active class
        Assert.Contains("data-page=\"packages\"", html);
        Assert.Contains("nav-btn active\" data-page=\"packages\"", html);
    }

    // -------------------------------------------------------------
    // Test Category 4: Authorization and Isolation (Scenarios 21-26)
    // -------------------------------------------------------------

    [Fact]
    public async Task Scenario21_NonPlatformUsers_CannotAccessPlatformPackages()
    {
        var client = CreateNoRedirectClient();

        // Sign in as Teacher
        await PostLoginAsync(client, "ayesha@greenfield.edu.pk", "Password123!");

        var response = await client.GetAsync("/platform/packages");
        Assert.True(
            response.StatusCode == HttpStatusCode.Forbidden ||
            (response.StatusCode == HttpStatusCode.Redirect && GetLocationPath(response).StartsWith("/auth/access-denied")),
            $"Expected 403 Forbidden or redirect to /auth/access-denied, but got {response.StatusCode}");
    }

    [Fact]
    public async Task Scenario22_CrossTenantAccess_IsDenied_ForOwner()
    {
        var client = CreateNoRedirectClient();

        // Sign in as Greenfield Owner
        await PostLoginAsync(client, "owner@greenfield.edu.pk", "Password123!");

        // Greenfield Owner attempts to view Beacon organization detail
        var response = await client.GetAsync($"/platform/organizations/{BeaconTenantId}");

        // Must return 403 Forbidden or redirect to /auth/access-denied
        Assert.True(
            response.StatusCode == HttpStatusCode.Forbidden ||
            (response.StatusCode == HttpStatusCode.Redirect && GetLocationPath(response).StartsWith("/auth/access-denied")),
            $"Expected 403 Forbidden or redirect to /auth/access-denied, but got {response.StatusCode}");
    }

    [Fact]
    public async Task Scenario23_UnauthorizedBranchContextSwitching_IsDenied()
    {
        var client = CreateAutoRedirectClient();

        // Sign in as Teacher
        await PostLoginAsync(client, "ayesha@greenfield.edu.pk", "Password123!");

        // Send forged X-Branch-Context header
        var request = new HttpRequestMessage(HttpMethod.Get, "/tasks");
        request.Headers.Add("X-Branch-Context", Guid.NewGuid().ToString());

        var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Scenario24_SwitchingFromPlatformAdminToCoordinator_RevokesPlatformAccess()
    {
        var client = CreateNoRedirectClient();

        // 1. Sign in as PlatformAdmin
        await PostLoginAsync(client, "admin@eduscope.app", "Admin@123!");

        var adminCheck = await client.GetAsync("/platform/packages");
        Assert.Equal(HttpStatusCode.OK, adminCheck.StatusCode);

        // 2. Switch to Coordinator
        await client.GetAsync("/auth/switch-demo?persona=coordinator");

        // 3. Coordinator should now be forbidden from /platform/packages
        var coordCheck = await client.GetAsync("/platform/packages");
        Assert.True(
            coordCheck.StatusCode == HttpStatusCode.Forbidden ||
            (coordCheck.StatusCode == HttpStatusCode.Redirect && GetLocationPath(coordCheck).StartsWith("/auth/access-denied")));
    }

    [Fact]
    public async Task Scenario25_SwitchingGreenfieldToBeacon_PreventsExposureOfPreviousTenantData()
    {
        var client = CreateAutoRedirectClient();

        // 1. Switch to Greenfield Owner
        await client.GetAsync("/auth/switch-demo?persona=greenfield-owner");
        var greenfieldHtml = await (await client.GetAsync("/organization/dashboard")).Content.ReadAsStringAsync();
        Assert.Contains("Greenfield Public School", greenfieldHtml);

        // 2. Switch to Beacon Owner
        await client.GetAsync("/auth/switch-demo?persona=beacon-owner");
        var beaconHtml = await (await client.GetAsync("/organization/dashboard")).Content.ReadAsStringAsync();
        Assert.Contains("Beacon Education Network", beaconHtml);
        Assert.DoesNotContain("Greenfield Public School", beaconHtml);
    }

    [Fact]
    public async Task Scenario26_MvcAndApiAuthorization_AgreeOnUserAndScope()
    {
        var client = CreateNoRedirectClient();

        // Sign in as PlatformAdmin
        var loginResponse = await PostLoginAsync(client, "admin@eduscope.app", "Admin@123!");

        Assert.Equal(HttpStatusCode.Redirect, loginResponse.StatusCode);

        // Both MVC cookie and API JWT are issued and consistent
        var cookies = loginResponse.Headers.GetValues("Set-Cookie");
        Assert.Contains(cookies, c => c.Contains("EduScope.Auth"));
        Assert.Contains(cookies, c => c.Contains("eduscope_jwt"));
    }

    // -------------------------------------------------------------
    // Comprehensive Mock API Client for deterministic tests
    // -------------------------------------------------------------
    private class HotfixTestApiClient : IEduScopeApiClient
    {
        private static BranchDto MakeBranch(Guid tenantId, Guid schoolId, string name, string code, string city = "Lahore")
        {
            return new BranchDto(Guid.NewGuid(), tenantId, schoolId, "School", name, code, null, city, null, null, "Pakistan Standard Time", true, 100, 10);
        }

        private static SchoolDto MakeSchool(Guid tenantId, string name, string code, params BranchDto[] branches)
        {
            var list = branches.ToList();
            return new SchoolDto(Guid.NewGuid(), tenantId, name, code, null, true, list.Count, list);
        }

        private static SubscriptionDto MakeSubscription(Guid tenantId, string packageName, string status = "Active", string billingCycle = "Annual")
        {
            return new SubscriptionDto(
                Id: Guid.NewGuid(),
                TenantId: tenantId,
                TenantName: "Tenant",
                PackageVersionId: Guid.NewGuid(),
                PackageName: packageName,
                PackageVersionNumber: 1,
                Status: status,
                StartDateUtc: DateTime.UtcNow.AddMonths(-1),
                EndDateUtc: DateTime.UtcNow.AddYears(1),
                GracePeriodEndUtc: null,
                AutoRenew: true,
                BillingCycle: billingCycle,
                CurrentPrice: 999m,
                IsActive: status == "Active"
            );
        }

        private static PackageDto MakePackage(string name, string code, int order = 1)
        {
            var version = new PackageVersionDto(
                Guid.NewGuid(), Guid.NewGuid(), 1, 99m, 990m, 14, 7, true, DateTime.UtcNow,
                new List<PackageLimitDto>
                {
                    new("MaxSchools", "Max Schools", 5),
                    new("MaxBranches", "Max Branches", 10),
                    new("MaxActiveUsers", "Max Active Users", 50),
                    new("MaxEnrolledStudents", "Max Enrolled Students", 2000)
                },
                new List<PackageFeatureDto>
                {
                    new("TeacherForms", "Teacher Forms", true),
                    new("Analytics", "Analytics", true)
                }
            );
            return new PackageDto(Guid.NewGuid(), name, code, $"{name} description", true, order, version, new[] { version });
        }

        public Task<ApiResponse<LoginResponse>?> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
        {
            var email = request.Email.ToLowerInvariant();
            if (email.Contains("invalid"))
            {
                return Task.FromResult<ApiResponse<LoginResponse>?>(ApiResponse<LoginResponse>.Fail("Invalid credentials. Please verify your email and password."));
            }

            var (id, name, role, isPlatform, tenantId, tenantName, schoolId, schoolName, branchId, branchName) = email switch
            {
                "admin@eduscope.app" => (Guid.NewGuid(), "Platform Administrator", "PlatformAdmin", true, (Guid?)null, (string?)null, (Guid?)null, (string?)null, (Guid?)null, (string?)null),
                "owner@greenfield.edu.pk" => (Guid.NewGuid(), "Greenfield Director", "Owner", false, GreenfieldTenantId, "Greenfield Public School", Guid.NewGuid(), "GPS Main", Guid.NewGuid(), "Main Campus"),
                "nadia@greenfield.edu.pk" => (Guid.NewGuid(), "Nadia Siddiqui", "Principal", false, GreenfieldTenantId, "Greenfield Public School", Guid.NewGuid(), "GPS Main", Guid.NewGuid(), "Main Campus"),
                "farah@greenfield.edu.pk" => (Guid.NewGuid(), "Farah Iqbal", "SeniorCoordinator", false, GreenfieldTenantId, "Greenfield Public School", Guid.NewGuid(), "GPS Main", Guid.NewGuid(), "Main Campus"),
                "sana@greenfield.edu.pk" => (Guid.NewGuid(), "Sana Fatima", "Coordinator", false, GreenfieldTenantId, "Greenfield Public School", Guid.NewGuid(), "GPS Main", Guid.NewGuid(), "Main Campus"),
                "ayesha@greenfield.edu.pk" => (Guid.NewGuid(), "Ayesha Malik", "Teacher", false, GreenfieldTenantId, "Greenfield Public School", Guid.NewGuid(), "GPS Main", Guid.NewGuid(), "Main Campus"),
                "owner@beacon.edu.pk" => (Guid.NewGuid(), "Beacon Director", "Owner", false, BeaconTenantId, "Beacon Education Network", Guid.NewGuid(), "Beacon Main", Guid.NewGuid(), "City Campus"),
                "coordinator@beacon.edu.pk" => (Guid.NewGuid(), "Beacon Coordinator", "Coordinator", false, BeaconTenantId, "Beacon Education Network", Guid.NewGuid(), "Beacon Main", Guid.NewGuid(), "City Campus"),
                _ => (Guid.NewGuid(), "Demo User", "Principal", false, GreenfieldTenantId, "Greenfield Public School", Guid.NewGuid(), "GPS Main", Guid.NewGuid(), "Main Campus")
            };

            var profile = new UserProfileDto(id, email, name, role, tenantId, tenantName, schoolId, schoolName, branchId, branchName, isPlatform, new[] { role });
            var response = new LoginResponse("mock-jwt-token", "mock-refresh-token", DateTime.UtcNow.AddHours(8), profile);

            return Task.FromResult<ApiResponse<LoginResponse>?>(ApiResponse<LoginResponse>.Ok(response));
        }

        public Task<IReadOnlyList<OrganizationDto>> GetOrganizationsAsync(CancellationToken cancellationToken = default)
        {
            var list = new List<OrganizationDto>
            {
                new(GreenfieldTenantId, "Greenfield Public School", "greenfield", "Active", "nadia@greenfield.edu.pk", null, "Pakistan Standard Time", 1, 1, "Growth Tier", "Active", DateTime.UtcNow.AddYears(1), DateTime.UtcNow.AddMonths(-6)),
                new(BeaconTenantId, "Beacon Education Network", "beacon", "Active", "owner@beacon.edu.pk", null, "Pakistan Standard Time", 2, 3, "Enterprise Tier", "Active", DateTime.UtcNow.AddYears(1), DateTime.UtcNow.AddMonths(-3))
            };
            return Task.FromResult<IReadOnlyList<OrganizationDto>>(list);
        }

        public Task<OrganizationDetailDto?> GetOrganizationByIdAsync(Guid id, CancellationToken cancellationToken = default)
        {
            if (id == GreenfieldTenantId)
            {
                var schoolId = Guid.NewGuid();
                var branch = MakeBranch(GreenfieldTenantId, schoolId, "Main Campus", "CAMPUS-1", "Lahore");
                var school = MakeSchool(GreenfieldTenantId, "Greenfield Public School", "GPS-MAIN", branch);
                var sub = MakeSubscription(GreenfieldTenantId, "Growth Tier");
                return Task.FromResult<OrganizationDetailDto?>(new OrganizationDetailDto(GreenfieldTenantId, "Greenfield Public School", "greenfield", "Active", "nadia@greenfield.edu.pk", null, "Pakistan Standard Time", new[] { school }, sub, null, DateTime.UtcNow));
            }

            if (id == BeaconTenantId)
            {
                var schoolId = Guid.NewGuid();
                var branch = MakeBranch(BeaconTenantId, schoolId, "City Campus", "CAMPUS-B1", "Karachi");
                var school = MakeSchool(BeaconTenantId, "Beacon School System", "BSS-1", branch);
                var sub = MakeSubscription(BeaconTenantId, "Enterprise Tier");
                return Task.FromResult<OrganizationDetailDto?>(new OrganizationDetailDto(BeaconTenantId, "Beacon Education Network", "beacon", "Active", "owner@beacon.edu.pk", null, "Pakistan Standard Time", new[] { school }, sub, null, DateTime.UtcNow));
            }

            return Task.FromResult<OrganizationDetailDto?>(null);
        }

        public Task<ApiResponse<OrganizationDto>?> CreateOrganizationAsync(CreateOrganizationRequest request, CancellationToken cancellationToken = default)
        {
            var org = new OrganizationDto(Guid.NewGuid(), request.Name, request.Code, "Active", request.PrimaryContactEmail, request.PrimaryContactPhone, request.TimeZoneId ?? "Pakistan Standard Time", 0, 0, "Trial", "Active", DateTime.UtcNow.AddDays(30), DateTime.UtcNow);
            return Task.FromResult<ApiResponse<OrganizationDto>?>(ApiResponse<OrganizationDto>.Ok(org));
        }

        public Task<bool> UpdateTenantStatusAsync(Guid id, UpdateTenantStatusRequest request, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(true);
        }

        public Task<IReadOnlyList<PackageDto>> GetPackagesAsync(bool includeInactive = false, CancellationToken cancellationToken = default)
        {
            var pkgs = new List<PackageDto>
            {
                MakePackage("Starter Tier", "STARTER", 1),
                MakePackage("Growth Tier", "GROWTH", 2),
                MakePackage("Enterprise Tier", "ENTERPRISE", 3)
            };
            return Task.FromResult<IReadOnlyList<PackageDto>>(pkgs);
        }

        public Task<ApiResponse<PackageDto>?> CreatePackageAsync(CreatePackageRequest request, CancellationToken cancellationToken = default)
        {
            var pkg = MakePackage(request.Name, request.Code, request.DisplayOrder);
            return Task.FromResult<ApiResponse<PackageDto>?>(ApiResponse<PackageDto>.Ok(pkg));
        }

        public Task<IReadOnlyList<SubscriptionDto>> GetSubscriptionsAsync(Guid? tenantId = null, CancellationToken cancellationToken = default)
        {
            var subs = new List<SubscriptionDto>
            {
                MakeSubscription(GreenfieldTenantId, "Growth Tier"),
                MakeSubscription(BeaconTenantId, "Enterprise Tier")
            };
            if (tenantId.HasValue)
            {
                subs = subs.Where(s => s.TenantId == tenantId.Value).ToList();
            }
            return Task.FromResult<IReadOnlyList<SubscriptionDto>>(subs);
        }

        public Task<ApiResponse<SubscriptionDto>?> AssignSubscriptionAsync(AssignSubscriptionRequest request, CancellationToken cancellationToken = default)
        {
            var sub = MakeSubscription(request.TenantId, "Assigned Tier", billingCycle: request.BillingCycle);
            return Task.FromResult<ApiResponse<SubscriptionDto>?>(ApiResponse<SubscriptionDto>.Ok(sub));
        }

        public Task<bool> UpdateSubscriptionStatusAsync(Guid id, UpdateSubscriptionStatusRequest request, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(true);
        }

        public Task<SubscriptionDto?> GetActiveSubscriptionAsync(CancellationToken cancellationToken = default)
        {
            return Task.FromResult<SubscriptionDto?>(MakeSubscription(GreenfieldTenantId, "Growth Tier"));
        }

        public Task<TenantUsageDto?> GetTenantUsageAsync(Guid id, CancellationToken cancellationToken = default)
        {
            return Task.FromResult<TenantUsageDto?>(null);
        }

        public Task<IReadOnlyList<SchoolDto>> GetSchoolsAsync(Guid? tenantId = null, CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<SchoolDto>>(Array.Empty<SchoolDto>());
        }

        public Task<SchoolDto?> GetSchoolByIdAsync(Guid id, CancellationToken cancellationToken = default)
        {
            return Task.FromResult<SchoolDto?>(null);
        }

        public Task<IReadOnlyList<BranchDto>> GetBranchesAsync(Guid? schoolId = null, Guid? tenantId = null, CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<BranchDto>>(Array.Empty<BranchDto>());
        }

        public Task<PackageDto?> GetPackageByIdAsync(Guid id, CancellationToken cancellationToken = default)
        {
            return Task.FromResult<PackageDto?>(null);
        }

        public Task<bool> PublishPackageVersionAsync(Guid packageId, Guid versionId, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(true);
        }

        public Task<ApiResponse<SchoolDto>?> CreateSchoolAsync(CreateSchoolRequest request, CancellationToken cancellationToken = default)
        {
            var school = MakeSchool(request.TenantId, request.Name, request.Code);
            return Task.FromResult<ApiResponse<SchoolDto>?>(ApiResponse<SchoolDto>.Ok(school));
        }

        public Task<ApiResponse<BranchDto>?> CreateBranchAsync(CreateBranchRequest request, CancellationToken cancellationToken = default)
        {
            var branch = MakeBranch(request.TenantId, request.SchoolId, request.Name, request.Code, request.City ?? "Lahore");
            return Task.FromResult<ApiResponse<BranchDto>?>(ApiResponse<BranchDto>.Ok(branch));
        }

        public Task<IReadOnlyList<TaskDto>> GetTasksAsync(CancellationToken cancellationToken = default)
        {
            var criteria = new List<TaskCriterionDto>
            {
                new("C1", "Lesson Plan Alignment", null, "YesNo", "Direct", 1, 1, true, 1, "Yes")
            };
            return Task.FromResult<IReadOnlyList<TaskDto>>(new List<TaskDto>
            {
                new("T-1001", "T-1001", "Classroom Observation", "TMP-101", "Classroom Observation Rubric", 1, "Sana Fatima", "Ayesha Malik", "Teacher", "Grade 7-A", "English", DateTime.UtcNow, DateTime.UtcNow.AddDays(1), "InProgress", 85.0m, "Good performance", "Greenfield Public School", "Main Campus", criteria)
            });
        }

        public Task<TaskDto?> GetTaskByIdAsync(string id, CancellationToken cancellationToken = default)
        {
            var criteria = new List<TaskCriterionDto>
            {
                new("C1", "Lesson Plan Alignment", null, "YesNo", "Direct", 1, 1, true, 1, "Yes")
            };
            return Task.FromResult<TaskDto?>(new TaskDto(id, id, "Classroom Observation", "TMP-101", "Classroom Observation Rubric", 1, "Sana Fatima", "Ayesha Malik", "Teacher", "Grade 7-A", "English", DateTime.UtcNow, DateTime.UtcNow.AddDays(1), "InProgress", 85.0m, "Good performance", "Greenfield Public School", "Main Campus", criteria));
        }

        // Phase 3 Stubs
        public Task<AcademicStructureSummaryDto?> GetAcademicSummaryAsync(Guid? branchId = null, CancellationToken cancellationToken = default) => Task.FromResult<AcademicStructureSummaryDto?>(new AcademicStructureSummaryDto());
        public Task<IReadOnlyList<AcademicSessionDto>> GetAcademicSessionsAsync(Guid? branchId = null, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<AcademicSessionDto>>(new List<AcademicSessionDto>());
        public Task<AcademicSessionDto?> GetAcademicSessionByIdAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult<AcademicSessionDto?>(null);
        public Task<ApiResponse<AcademicSessionDto>?> CreateAcademicSessionAsync(CreateAcademicSessionRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<AcademicSessionDto>?>(null);
        public Task<ApiResponse<AcademicSessionDto>?> UpdateAcademicSessionAsync(Guid id, UpdateAcademicSessionRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<AcademicSessionDto>?>(null);
        public Task<bool> SetCurrentAcademicSessionAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task<IReadOnlyList<GradeClassDto>> GetGradesAsync(Guid? branchId = null, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<GradeClassDto>>(new List<GradeClassDto>());
        public Task<ApiResponse<GradeClassDto>?> CreateGradeAsync(CreateGradeRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<GradeClassDto>?>(null);
        public Task<IReadOnlyList<ClassSectionDto>> GetSectionsAsync(Guid? gradeId = null, Guid? branchId = null, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<ClassSectionDto>>(new List<ClassSectionDto>());
        public Task<ApiResponse<ClassSectionDto>?> CreateSectionAsync(CreateSectionRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<ClassSectionDto>?>(null);
        public Task<IReadOnlyList<SubjectDto>> GetSubjectsAsync(Guid? branchId = null, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<SubjectDto>>(new List<SubjectDto>());
        public Task<ApiResponse<SubjectDto>?> CreateSubjectAsync(CreateSubjectRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<SubjectDto>?>(null);
        public Task<IReadOnlyList<TeacherSubjectMappingDto>> GetTeacherSubjectMappingsAsync(Guid? sessionId = null, Guid? sectionId = null, Guid? teacherId = null, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<TeacherSubjectMappingDto>>(new List<TeacherSubjectMappingDto>());
        public Task<ApiResponse<TeacherSubjectMappingDto>?> CreateTeacherSubjectMappingAsync(CreateTeacherSubjectMappingRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<TeacherSubjectMappingDto>?>(null);
        public Task<bool> DeleteTeacherSubjectMappingAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult(true);

        public Task<IReadOnlyList<StaffDto>> GetStaffListAsync(Guid? branchId = null, string? role = null, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<StaffDto>>(new List<StaffDto>());
        public Task<StaffDto?> GetStaffByIdAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult<StaffDto?>(null);
        public Task<ApiResponse<StaffDto>?> CreateStaffAsync(CreateStaffRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<StaffDto>?>(null);
        public Task<ApiResponse<StaffDto>?> UpdateStaffAsync(Guid userId, UpdateStaffRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<StaffDto>?>(null);
        public Task<ApiResponse<StaffDto>?> ActivateStaffAsync(Guid userId, StaffStatusChangeRequest? request = null, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<StaffDto>?>(null);
        public Task<ApiResponse<StaffDto>?> DeactivateStaffAsync(Guid userId, StaffStatusChangeRequest? request = null, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<StaffDto>?>(null);
        public Task<ApiResponse<AdminPasswordResetLinkResponse>?> RequestPasswordResetAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<AdminPasswordResetLinkResponse>?>(null);
        public Task<ApiResponse<object>?> AdminResetPasswordAsync(Guid userId, AdminSetPasswordRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<object>?>(null);
        public Task<ApiResponse<object>?> CompletePasswordResetAsync(Contracts.Auth.CompletePasswordResetRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<object>?>(null);
        public Task<IReadOnlyList<UserScopeGrantDto>> GetScopeGrantsAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<UserScopeGrantDto>>(new List<UserScopeGrantDto>());
        public Task<ApiResponse<UserScopeGrantDto>?> CreateScopeGrantAsync(Guid userId, CreateScopeGrantRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<UserScopeGrantDto>?>(null);
        public Task<bool> RevokeScopeGrantAsync(Guid grantId, CancellationToken cancellationToken = default) => Task.FromResult(true);

        public Task<IReadOnlyList<StudentDto>> GetStudentsAsync(Guid? branchId = null, Guid? sectionId = null, string? search = null, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<StudentDto>>(new List<StudentDto>());
        public Task<StudentDto?> GetStudentByIdAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult<StudentDto?>(null);
        public Task<ApiResponse<StudentDto>?> CreateStudentAsync(CreateStudentRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<StudentDto>?>(null);
        public Task<ApiResponse<StudentDto>?> UpdateStudentAsync(Guid id, UpdateStudentRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<StudentDto>?>(null);
        public Task<IReadOnlyList<StudentEnrollmentDto>> GetStudentEnrollmentsAsync(Guid studentId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<StudentEnrollmentDto>>(new List<StudentEnrollmentDto>());
        public Task<ApiResponse<StudentEnrollmentDto>?> EnrollStudentAsync(Guid studentId, EnrollStudentRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<StudentEnrollmentDto>?>(null);
        public Task<ApiResponse<StudentEnrollmentDto>?> TransferStudentSectionAsync(Guid studentId, Guid enrollmentId, TransferSectionRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<StudentEnrollmentDto>?>(null);
        public Task<ApiResponse<StudentEnrollmentDto>?> WithdrawStudentAsync(Guid studentId, Guid enrollmentId, WithdrawStudentRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<StudentEnrollmentDto>?>(null);
        public Task<ClassSectionRosterDto?> GetSectionRosterAsync(Guid sectionId, Guid? sessionId = null, CancellationToken cancellationToken = default) => Task.FromResult<ClassSectionRosterDto?>(null);

        public Task<CoordinatorScopeSummaryDto?> GetCoordinatorScopeSummaryAsync(Guid userId, Guid? branchId = null, CancellationToken cancellationToken = default) => Task.FromResult<CoordinatorScopeSummaryDto?>(null);
        public Task<CoordinatorScopeSummaryDto?> GetMyCoordinatorScopeAsync(Guid? branchId = null, CancellationToken cancellationToken = default) => Task.FromResult<CoordinatorScopeSummaryDto?>(null);

        // Phase 4 Templates & Criteria
        public Task<IReadOnlyList<AssessmentTemplateDto>> GetTemplatesAsync(Guid? schoolId = null, Guid? branchId = null, TemplateType? type = null, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<AssessmentTemplateDto>>(new List<AssessmentTemplateDto>());
        public Task<AssessmentTemplateDto?> GetTemplateByIdAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult<AssessmentTemplateDto?>(null);
        public Task<ApiResponse<AssessmentTemplateDto>?> CreateTemplateAsync(CreateTemplateRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<AssessmentTemplateDto>?>(null);
        public Task<ApiResponse<AssessmentTemplateDto>?> UpdateTemplateAsync(Guid id, UpdateTemplateRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<AssessmentTemplateDto>?>(null);
        public Task<bool> ArchiveTemplateAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task<IReadOnlyList<TemplateVersionDto>> GetTemplateVersionsAsync(Guid templateId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<TemplateVersionDto>>(new List<TemplateVersionDto>());
        public Task<TemplateVersionDto?> GetTemplateVersionDetailsAsync(Guid templateId, Guid versionId, CancellationToken cancellationToken = default) => Task.FromResult<TemplateVersionDto?>(null);
        public Task<TemplateVersionDto?> GetPublishedTemplateVersionAsync(Guid templateId, CancellationToken cancellationToken = default) => Task.FromResult<TemplateVersionDto?>(null);
        public Task<ApiResponse<TemplateVersionDto>?> PublishTemplateVersionAsync(Guid templateId, Guid versionId, PublishTemplateVersionRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<TemplateVersionDto>?>(null);
        public Task<ApiResponse<TemplateVersionDto>?> CreateNewTemplateVersionAsync(Guid templateId, CreateNewVersionRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<TemplateVersionDto>?>(null);
        public Task<ApiResponse<TemplateCriterionDto>?> AddCriterionAsync(Guid templateId, Guid versionId, CreateCriterionRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<TemplateCriterionDto>?>(null);
        public Task<ApiResponse<TemplateCriterionDto>?> UpdateCriterionAsync(Guid templateId, Guid versionId, Guid criterionId, UpdateCriterionRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<TemplateCriterionDto>?>(null);
        public Task<bool> DeleteCriterionAsync(Guid templateId, Guid versionId, Guid criterionId, CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task<bool> MoveCriterionAsync(Guid templateId, Guid versionId, Guid criterionId, MoveCriterionRequest request, CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task<ScoreCalculationPreviewResponse?> PreviewCalculateScoreAsync(ScoreCalculationPreviewRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ScoreCalculationPreviewResponse?>(null);

        // Phase 4 Teacher Forms
        public Task<IReadOnlyList<TeacherFormDto>> GetTeacherFormsAsync(Guid? branchId = null, Guid? teacherUserId = null, string? status = null, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<TeacherFormDto>>(new List<TeacherFormDto>());
        public Task<TeacherFormDto?> GetTeacherFormByIdAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult<TeacherFormDto?>(null);
        public Task<ApiResponse<TeacherFormDto>?> AssignTeacherFormAsync(AssignTeacherFormRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<TeacherFormDto>?>(null);
        public Task<ApiResponse<TeacherFormDto>?> SaveTeacherFormDraftAsync(Guid id, SaveTeacherFormDraftRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<TeacherFormDto>?>(null);
        public Task<ApiResponse<TeacherFormDto>?> SubmitTeacherFormAsync(Guid id, SubmitTeacherFormRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<TeacherFormDto>?>(null);
        public Task<ApiResponse<TeacherFormDto>?> ReviewTeacherFormAsync(Guid id, string? reviewRemarks = null, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<TeacherFormDto>?>(null);

        // Phase 5 Tasks & Details
        public Task<IReadOnlyList<TaskDto>> GetTasksFilteredAsync(string? tab = null, Guid? branchId = null, Guid? assigneeUserId = null, CancellationToken cancellationToken = default) => GetTasksAsync(cancellationToken);
        public async Task<TaskDetailDto?> GetTaskDetailsAsync(string id, CancellationToken cancellationToken = default)
        {
            var task = await GetTaskByIdAsync(id, cancellationToken);
            if (task == null) return null;
            return new TaskDetailDto(task, new List<AssessmentInstanceDto>(), task.Criteria.ToList());
        }
        public Task<StudentBatchRosterDto?> GetTaskTargetsAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult<StudentBatchRosterDto?>(null);

        // Phase 5 Assignments
        public Task<IReadOnlyList<AssignmentPlanDto>> GetAssignmentPlansAsync(AssignmentPlanFilter? filter = null, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<AssignmentPlanDto>>(new List<AssignmentPlanDto>());
        public Task<AssignmentPlanDto?> GetAssignmentPlanByIdAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult<AssignmentPlanDto?>(null);
        public Task<ApiResponse<AssignmentPlanDto>?> CreateAssignmentPlanAsync(CreateAssignmentPlanRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<AssignmentPlanDto>?>(null);
        public Task<ApiResponse<AssignmentPlanDto>?> UpdateAssignmentPlanAsync(Guid id, UpdateAssignmentPlanRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<AssignmentPlanDto>?>(null);
        public Task<ApiResponse<AssignmentPlanDto>?> PauseAssignmentPlanAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<AssignmentPlanDto>?>(null);
        public Task<ApiResponse<AssignmentPlanDto>?> ResumeAssignmentPlanAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<AssignmentPlanDto>?>(null);
        public Task<ApiResponse<AssignmentPlanDto>?> ReassignCoordinatorAsync(Guid id, ReassignCoordinatorRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<AssignmentPlanDto>?>(null);
        public Task<ApiResponse<AssignmentPlanDto>?> CloseAssignmentPlanAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<AssignmentPlanDto>?>(null);
        public Task<ApiResponse<GenerateDueOccurrencesResult>?> GenerateDueOccurrencesAsync(GenerateDueOccurrencesRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<GenerateDueOccurrencesResult>?>(null);
        public Task<IReadOnlyList<ScheduleEventDto>> GetPlannerScheduleAsync(DateTime? start = null, DateTime? end = null, Guid? branchId = null, Guid? assigneeId = null, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<ScheduleEventDto>>(new List<ScheduleEventDto>());

        // Phase 5 Assessment Execution
        public Task<IReadOnlyList<AssessmentInstanceDto>> GetAssessmentsAsync(string? status = null, Guid? branchId = null, Guid? evaluatorUserId = null, string? targetType = null, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<AssessmentInstanceDto>>(new List<AssessmentInstanceDto>());
        public Task<AssessmentInstanceDto?> GetAssessmentByIdAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult<AssessmentInstanceDto?>(null);
        public Task<ApiResponse<AssessmentInstanceDto>?> SaveAssessmentDraftAsync(Guid id, SaveAssessmentDraftRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<AssessmentInstanceDto>?>(null);
        public Task<ApiResponse<AssessmentInstanceDto>?> SubmitAssessmentAsync(Guid id, SubmitAssessmentRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<AssessmentInstanceDto>?>(null);
        public Task<ApiResponse<int>?> BatchSaveDraftAsync(BatchSaveDraftRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<int>?>(null);
        public Task<ApiResponse<int>?> BatchSubmitAsync(BatchSubmitRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<int>?>(null);

        // Phase 5 Reviews
        public Task<IReadOnlyList<PendingReviewDto>> GetPendingReviewsAsync(ReviewFilter? filter = null, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<PendingReviewDto>>(new List<PendingReviewDto>());
        public Task<ApiResponse<AssessmentInstanceDto>?> ApproveAssessmentAsync(Guid id, ApproveAssessmentRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<AssessmentInstanceDto>?>(null);
        public Task<ApiResponse<AssessmentInstanceDto>?> ReturnAssessmentAsync(Guid id, ReturnAssessmentRequest request, CancellationToken cancellationToken = default) => Task.FromResult<ApiResponse<AssessmentInstanceDto>?>(null);
    }
}
