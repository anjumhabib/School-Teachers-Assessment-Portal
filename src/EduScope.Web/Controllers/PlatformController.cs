using EduScope.Contracts.Audit;
using EduScope.Contracts.Dashboard;
using EduScope.Contracts.Packages;
using EduScope.Contracts.Subscriptions;
using EduScope.Contracts.Tenancy;
using EduScope.Web.Models;
using EduScope.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduScope.Web.Controllers;

[Authorize]
public class PlatformController : Controller
{
    private readonly IEduScopeApiClient _apiClient;
    private readonly ILogger<PlatformController> _logger;

    public PlatformController(IEduScopeApiClient apiClient, ILogger<PlatformController> logger)
    {
        _apiClient = apiClient;
        _logger = logger;
    }

    [HttpGet("platform")]
    [Authorize(Roles = "PlatformAdmin")]
    public async Task<IActionResult> Index()
    {
        ViewBag.ActiveModule = "platform";
        ViewBag.Title = "Platform Overview — EduScope SaaS Management";

        var orgs = await _apiClient.GetOrganizationsAsync();
        var packages = await _apiClient.GetPackagesAsync();
        var subs = await _apiClient.GetSubscriptionsAsync();

        ViewBag.TotalOrganizations = orgs.Count;
        ViewBag.ActiveOrganizations = orgs.Count(o => o.Status == "Active");
        ViewBag.TotalSchools = orgs.Sum(o => o.SchoolCount);
        ViewBag.TotalBranches = orgs.Sum(o => o.BranchCount);
        ViewBag.TotalPackages = packages.Count;
        ViewBag.ActiveSubscriptions = subs.Count(s => s.Status == "Active");

        ViewBag.RecentOrganizations = orgs.Take(5).ToList();
        ViewBag.RecentSubscriptions = subs.Take(5).ToList();
        ViewBag.Packages = packages;

        Guid? cookieSessionId = Guid.TryParse(Request.Cookies["eduscope_support_session"], out var parsedSid) ? parsedSid : null;
        var activeSupport = await _apiClient.GetActiveSupportSessionAsync(cookieSessionId);
        if (cookieSessionId.HasValue && (activeSupport == null || !activeSupport.Success || activeSupport.Data == null || !activeSupport.Data.IsActiveNow))
        {
            Response.Cookies.Delete("eduscope_support_session");
        }
        ViewBag.ActiveSupportSession = activeSupport?.Data;

        return View("Index", orgs);
    }

    [HttpPost("platform/support-sessions/start")]
    [Authorize(Roles = "PlatformAdmin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> StartSupportSession(
        [FromForm] Guid targetTenantId,
        [FromForm] Guid? targetSchoolId,
        [FromForm] string reason,
        [FromForm] int durationMinutes = 60)
    {
        var resp = await _apiClient.StartSupportSessionAsync(new StartSupportSessionRequest(
            targetTenantId,
            targetSchoolId,
            null,
            reason,
            durationMinutes));

        if (resp == null || !resp.Success || resp.Data == null)
        {
            TempData["ErrorMessage"] = resp?.Message ?? "Failed to start support session.";
            return RedirectToAction(nameof(Index));
        }

        Response.Cookies.Append("eduscope_support_session", resp.Data.Id.ToString(), new CookieOptions
        {
            HttpOnly = true,
            SameSite = SameSiteMode.Lax,
            Secure = Request.IsHttps,
            Expires = resp.Data.ExpiresAtUtc
        });

        TempData["SuccessMessage"] = $"Read-only support session activated for '{resp.Data.TargetTenantName}' until {resp.Data.ExpiresAtUtc:HH:mm} UTC.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("platform/support-sessions/end")]
    [Authorize(Roles = "PlatformAdmin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EndSupportSession([FromForm] Guid? sessionId, [FromForm] string? returnUrl)
    {
        var effectiveId = sessionId;
        if (!effectiveId.HasValue && Guid.TryParse(Request.Cookies["eduscope_support_session"], out var cookieId))
        {
            effectiveId = cookieId;
        }

        if (effectiveId.HasValue)
        {
            await _apiClient.EndSupportSessionAsync(effectiveId.Value);
        }

        Response.Cookies.Delete("eduscope_support_session");
        TempData["SuccessMessage"] = "Support session ended.";

        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
            return Redirect(returnUrl);

        return RedirectToAction(nameof(Index));
    }

    [HttpGet("organization/dashboard")]
    [Authorize(Roles = "Owner,PlatformAdmin")]
    public async Task<IActionResult> OrganizationDashboard([FromQuery] DashboardAnalyticsFilterRequest? filter, CancellationToken ct = default)
    {
        ViewBag.ActiveModule = "org-dashboard";
        ViewBag.Title = "Organization Dashboard — EduScope";

        var tenantIdStr = User.FindFirst("tenant_id")?.Value;
        if (!Guid.TryParse(tenantIdStr, out var tenantId))
        {
            // If PlatformAdmin accesses without tenant claim, fetch first available
            var orgs = await _apiClient.GetOrganizationsAsync(ct);
            var first = orgs.FirstOrDefault();
            if (first != null) tenantId = first.Id;
            else return RedirectToAction(nameof(Index));
        }

        var org = await _apiClient.GetOrganizationByIdAsync(tenantId, ct);
        if (org == null) return NotFound();

        var subs = await _apiClient.GetSubscriptionsAsync(tenantId, ct);
        ViewBag.ActiveSubscription = subs.FirstOrDefault(s => s.Status == "Active") ?? subs.FirstOrDefault();

        var effectiveFilter = filter ?? new DashboardAnalyticsFilterRequest();
        var analyticsRes = await _apiClient.GetDashboardAnalyticsAsync(effectiveFilter, ct);
        if (analyticsRes.Success && analyticsRes.Data != null)
        {
            ViewBag.AnalyticsViewModel = new AnalyticsDashboardViewModel
            {
                Analytics = analyticsRes.Data,
                Filter = effectiveFilter,
                DataEndpoint = "/analytics/data",
                ShowHeader = false,
                ShowFilters = true,
                ShowDetailedSections = true
            };
        }

        return View("OrganizationDashboard", org);
    }

    [HttpGet("tenants")]
    [HttpGet("platform/tenants")]
    [HttpGet("platform/organizations")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal")]
    public async Task<IActionResult> Organizations()
    {
        ViewBag.ActiveModule = "tenants";
        ViewBag.Title = "Organizations & Tenants — EduScope";

        var orgs = await _apiClient.GetOrganizationsAsync();

        // If Owner, filter to own organization only
        if (!User.IsInRole("PlatformAdmin") && User.FindFirst("tenant_id")?.Value is { } userTenantIdStr && Guid.TryParse(userTenantIdStr, out var userTenantId))
        {
            orgs = orgs.Where(o => o.Id == userTenantId).ToList();
        }

        var packages = await _apiClient.GetPackagesAsync();
        ViewBag.Packages = packages;

        return View("Organizations", orgs);
    }

    [HttpGet("platform/organizations/{id}")]
    [Authorize(Roles = "PlatformAdmin,Owner")]
    public async Task<IActionResult> OrganizationDetail(Guid id)
    {
        ViewBag.ActiveModule = "tenants";

        // Enforce tenant boundary for Owner
        if (!User.IsInRole("PlatformAdmin") && User.FindFirst("tenant_id")?.Value != id.ToString())
        {
            return Forbid();
        }

        var org = await _apiClient.GetOrganizationByIdAsync(id);
        if (org == null)
        {
            return NotFound();
        }

        ViewBag.Title = $"{org.Name} — Organization Details";
        return View("OrganizationDetail", org);
    }

    [HttpPost("platform/organizations")]
    [Authorize(Roles = "PlatformAdmin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateOrganization([FromForm] CreateOrganizationRequest request)
    {
        var result = await _apiClient.CreateOrganizationAsync(request);
        if (result == null || !result.Success)
        {
            TempData["ErrorMessage"] = result?.Message ?? "Failed to create organization.";
        }
        else
        {
            TempData["SuccessMessage"] = $"Organization '{request.Name}' created successfully.";
        }

        return RedirectToAction(nameof(Organizations));
    }

    [HttpPost("platform/organizations/{id}/status")]
    [Authorize(Roles = "PlatformAdmin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateOrganizationStatus(Guid id, [FromForm] string status, [FromForm] string? reason)
    {
        var ok = await _apiClient.UpdateTenantStatusAsync(id, new UpdateTenantStatusRequest(status, reason));
        if (ok)
        {
            TempData["SuccessMessage"] = $"Organization status updated to '{status}'.";
        }
        else
        {
            TempData["ErrorMessage"] = "Failed to update organization status.";
        }

        return RedirectToAction(nameof(Organizations));
    }

    [HttpGet("platform/packages")]
    [Authorize(Roles = "PlatformAdmin")]
    public async Task<IActionResult> Packages()
    {
        ViewBag.ActiveModule = "packages";
        ViewBag.Title = "SaaS Packages & Feature Tiers — EduScope";

        var packages = await _apiClient.GetPackagesAsync(includeInactive: true);
        return View("Packages", packages);
    }

    [HttpPost("platform/packages")]
    [Authorize(Roles = "PlatformAdmin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreatePackage(
        [FromForm] string name,
        [FromForm] string code,
        [FromForm] string description,
        [FromForm] int displayOrder,
        [FromForm] decimal monthlyPrice,
        [FromForm] decimal annualPrice,
        [FromForm] int trialDays,
        [FromForm] int graceDays,
        [FromForm] int maxSchools,
        [FromForm] int maxBranches,
        [FromForm] int maxUsers,
        [FromForm] int maxStudents)
    {
        var limits = new Dictionary<string, int>
        {
            ["MaxSchools"] = maxSchools,
            ["MaxBranches"] = maxBranches,
            ["MaxActiveUsers"] = maxUsers,
            ["MaxEnrolledStudents"] = maxStudents
        };

        var features = new Dictionary<string, bool>
        {
            ["TeacherForms"] = true,
            ["AdvancedRubrics"] = true,
            ["MultiTierApprovals"] = true,
            ["Analytics"] = true,
            ["PdfExport"] = true
        };

        var req = new CreatePackageRequest(name, code, description, displayOrder, monthlyPrice, annualPrice, trialDays, graceDays, limits, features);
        var result = await _apiClient.CreatePackageAsync(req);

        if (result == null || !result.Success)
        {
            TempData["ErrorMessage"] = result?.Message ?? "Failed to create package.";
        }
        else
        {
            TempData["SuccessMessage"] = $"Package '{name}' created successfully.";
        }

        return RedirectToAction(nameof(Packages));
    }

    [HttpGet("platform/subscriptions")]
    [Authorize(Roles = "PlatformAdmin,Owner")]
    public async Task<IActionResult> Subscriptions([FromQuery] Guid? tenantId)
    {
        ViewBag.ActiveModule = "subscriptions";
        ViewBag.Title = "Organization Subscriptions — EduScope";

        // If Owner, force tenantId to be their own tenant
        if (!User.IsInRole("PlatformAdmin"))
        {
            var userTenantIdStr = User.FindFirst("tenant_id")?.Value;
            if (Guid.TryParse(userTenantIdStr, out var userTenantId))
            {
                tenantId = userTenantId;
            }
        }

        var subs = await _apiClient.GetSubscriptionsAsync(tenantId);
        var orgs = await _apiClient.GetOrganizationsAsync();
        if (!User.IsInRole("PlatformAdmin") && tenantId.HasValue)
        {
            orgs = orgs.Where(o => o.Id == tenantId.Value).ToList();
        }

        var packages = await _apiClient.GetPackagesAsync();

        ViewBag.Organizations = orgs;
        ViewBag.Packages = packages;

        return View("Subscriptions", subs);
    }

    [HttpPost("platform/subscriptions")]
    [Authorize(Roles = "PlatformAdmin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AssignSubscription([FromForm] Guid tenantId, [FromForm] Guid packageVersionId, [FromForm] string billingCycle, [FromForm] int? durationDays)
    {
        var req = new AssignSubscriptionRequest(tenantId, packageVersionId, billingCycle, durationDays, AutoRenew: true);
        var result = await _apiClient.AssignSubscriptionAsync(req);

        if (result == null || !result.Success)
        {
            TempData["ErrorMessage"] = result?.Message ?? "Failed to assign subscription.";
        }
        else
        {
            TempData["SuccessMessage"] = "Subscription assigned successfully.";
        }

        return RedirectToAction(nameof(Subscriptions));
    }

    [HttpPost("platform/subscriptions/{id}/status")]
    [Authorize(Roles = "PlatformAdmin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateSubscriptionStatus(Guid id, [FromForm] string status, [FromForm] string? reason)
    {
        var ok = await _apiClient.UpdateSubscriptionStatusAsync(id, new UpdateSubscriptionStatusRequest(status, reason, null));
        if (ok)
        {
            TempData["SuccessMessage"] = $"Subscription status changed to '{status}'.";
        }
        else
        {
            TempData["ErrorMessage"] = "Failed to update subscription status.";
        }

        return RedirectToAction(nameof(Subscriptions));
    }

    [HttpPost("platform/schools")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateSchool([FromForm] Guid tenantId, [FromForm] string name, [FromForm] string code)
    {
        // Enforce tenant boundary
        if (!User.IsInRole("PlatformAdmin") && User.FindFirst("tenant_id")?.Value != tenantId.ToString())
        {
            return Forbid();
        }

        var req = new CreateSchoolRequest(tenantId, name, code, null);
        var result = await _apiClient.CreateSchoolAsync(req);

        if (result == null || !result.Success)
        {
            TempData["ErrorMessage"] = result?.Message ?? "Failed to create school. Check quota limits.";
        }
        else
        {
            TempData["SuccessMessage"] = $"School '{name}' created successfully.";
        }

        return Redirect($"/platform/organizations/{tenantId}");
    }

    [HttpPost("platform/branches")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateBranch([FromForm] Guid tenantId, [FromForm] Guid schoolId, [FromForm] string name, [FromForm] string code, [FromForm] string? city)
    {
        // Enforce tenant boundary
        if (!User.IsInRole("PlatformAdmin") && User.FindFirst("tenant_id")?.Value != tenantId.ToString())
        {
            return Forbid();
        }

        var req = new CreateBranchRequest(tenantId, schoolId, name, code, null, city, null, null, "Pakistan Standard Time");
        var result = await _apiClient.CreateBranchAsync(req);

        if (result == null || !result.Success)
        {
            TempData["ErrorMessage"] = result?.Message ?? "Failed to create branch. Check quota limits.";
        }
        else
        {
            TempData["SuccessMessage"] = $"Branch '{name}' created successfully.";
        }

        return Redirect($"/platform/organizations/{tenantId}");
    }
}
