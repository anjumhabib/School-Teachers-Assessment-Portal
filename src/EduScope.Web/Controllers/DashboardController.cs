using EduScope.Contracts.Dashboard;
using EduScope.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduScope.Web.Controllers;

[Authorize]
[Route("dashboard")]
public class DashboardController : Controller
{
    private readonly IEduScopeApiClient _apiClient;
    private readonly ILogger<DashboardController> _logger;

    public DashboardController(IEduScopeApiClient apiClient, ILogger<DashboardController> logger)
    {
        _apiClient = apiClient;
        _logger = logger;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        // Platform Admin redirected to Platform Overview
        if (User.IsInRole("PlatformAdmin") || User.FindFirst("is_platform_admin")?.Value == "True")
        {
            return Redirect("/platform");
        }

        // Organization Owner redirected to Consolidated Organization Dashboard
        if (User.IsInRole("Owner") &&
            !User.IsInRole("Principal") &&
            !User.IsInRole("VicePrincipal") &&
            !User.IsInRole("AcademicHead") &&
            !User.IsInRole("SeniorCoordinator") &&
            !User.IsInRole("Coordinator"))
        {
            return Redirect("/organization/dashboard");
        }

        // Pure Teacher redirected to Teacher Forms workspace
        if (User.IsInRole("Teacher") &&
            !User.IsInRole("Principal") &&
            !User.IsInRole("VicePrincipal") &&
            !User.IsInRole("AcademicHead") &&
            !User.IsInRole("SeniorCoordinator") &&
            !User.IsInRole("Coordinator") &&
            !User.IsInRole("HOD") &&
            !User.IsInRole("SchoolAdmin"))
        {
            return Redirect("/teacher-forms");
        }

        ViewBag.ActiveModule = "overview";
        ViewBag.Title = "Overview — Academic Quality Hub";

        var summary = await _apiClient.GetDashboardSummaryAsync(ct);
        if (summary == null)
        {
            var userRole = User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value ?? "Principal";
            var userName = User.Identity?.Name ?? "User";
            summary = new DashboardSummaryDto(
                userRole,
                userName,
                "EduScope School",
                "Main Campus",
                null,
                null,
                Array.Empty<DashboardTaskItemDto>(),
                Array.Empty<DashboardActivityItemDto>()
            );
        }

        return View(summary);
    }
}
