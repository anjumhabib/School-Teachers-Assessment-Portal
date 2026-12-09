using EduScope.Contracts.Dashboard;
using EduScope.Web.Models;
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
    public async Task<IActionResult> Index([FromQuery] DashboardAnalyticsFilterRequest? filter, CancellationToken ct = default)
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

        var summaryTask = _apiClient.GetDashboardSummaryAsync(ct);
        var effectiveFilter = filter ?? new DashboardAnalyticsFilterRequest();
        bool invalidDates = effectiveFilter.DateFrom.HasValue && effectiveFilter.DateTo.HasValue &&
                            effectiveFilter.DateFrom.Value.Date > effectiveFilter.DateTo.Value.Date;

        var analyticsTask = invalidDates
            ? Task.FromResult(new DashboardAnalyticsApiResult { Success = false, StatusCode = 400, ErrorMessage = "From Date cannot be later than To Date." })
            : _apiClient.GetDashboardAnalyticsAsync(effectiveFilter, ct);

        await Task.WhenAll(summaryTask, analyticsTask);

        var summary = summaryTask.Result;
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

        var analyticsRes = analyticsTask.Result;
        if (analyticsRes.StatusCode == StatusCodes.Status403Forbidden &&
            User.IsInRole("ManagementViewer") &&
            !User.IsInRole("Principal") &&
            !User.IsInRole("Owner"))
        {
            Response.StatusCode = StatusCodes.Status403Forbidden;
            ViewBag.AnalyticsViewModel = new AnalyticsDashboardViewModel
            {
                Filter = effectiveFilter,
                IsUnauthorized = true,
                ErrorMessage = analyticsRes.ErrorMessage ?? "Management Viewer access requires an explicit school scope or consolidated reporting permission."
            };
            return View(summary);
        }

        if (analyticsRes.Success && analyticsRes.Data != null)
        {
            ViewBag.AnalyticsViewModel = new AnalyticsDashboardViewModel
            {
                Analytics = analyticsRes.Data,
                Filter = effectiveFilter,
                DataEndpoint = "/analytics/data",
                ShowHeader = false,
                ShowFilters = true,
                ShowDetailedSections = false
            };
        }
        else if (invalidDates)
        {
            ViewBag.AnalyticsErrorMessage = analyticsRes.ErrorMessage;
        }

        return View(summary);
    }
}
