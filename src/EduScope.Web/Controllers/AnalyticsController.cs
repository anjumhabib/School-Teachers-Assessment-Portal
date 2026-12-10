using EduScope.Contracts.Dashboard;
using EduScope.Web.Models;
using EduScope.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduScope.Web.Controllers;

[Authorize]
public class AnalyticsController : Controller
{
    private readonly IEduScopeApiClient _apiClient;

    public AnalyticsController(IEduScopeApiClient apiClient)
    {
        _apiClient = apiClient;
    }

    [HttpGet("analytics")]
    [HttpGet("insights")]
    public async Task<IActionResult> Index([FromQuery] DashboardAnalyticsFilterRequest filter, CancellationToken ct)
    {
        ViewBag.ActiveModule = "insights";
        ViewBag.Title = "Analytics & Performance Insights — EduScope";

        var vm = await BuildAnalyticsViewModelAsync(filter, "/analytics/data", showHeader: true, ct);
        if (vm.IsUnauthorized)
        {
            Response.StatusCode = StatusCodes.Status403Forbidden;
        }

        return View(vm);
    }

    [HttpGet("analytics/data")]
    public async Task<IActionResult> GetData([FromQuery] DashboardAnalyticsFilterRequest filter, CancellationToken ct)
    {
        Response.Headers.CacheControl = "private, no-store, no-cache, must-revalidate";
        Response.Headers.Pragma = "no-cache";

        if (filter.DateFrom.HasValue && filter.DateTo.HasValue && filter.DateFrom.Value.Date > filter.DateTo.Value.Date)
        {
            return BadRequest(new { success = false, message = "From Date cannot be later than To Date." });
        }

        var result = await _apiClient.GetDashboardAnalyticsAsync(filter, ct);
        if (!result.Success || result.Data == null)
        {
            return StatusCode(result.StatusCode >= 400 ? result.StatusCode : 400,
                new { success = false, message = result.ErrorMessage ?? "Unable to load analytics." });
        }

        return Ok(new { success = true, data = result.Data });
    }

    private async Task<AnalyticsDashboardViewModel> BuildAnalyticsViewModelAsync(
        DashboardAnalyticsFilterRequest filter,
        string dataEndpoint,
        bool showHeader,
        CancellationToken ct)
    {
        var vm = new AnalyticsDashboardViewModel
        {
            Filter = filter ?? new DashboardAnalyticsFilterRequest(),
            DataEndpoint = dataEndpoint,
            ShowHeader = showHeader,
            ShowFilters = true,
            ShowDetailedSections = true
        };

        if (vm.Filter.DateFrom.HasValue && vm.Filter.DateTo.HasValue && vm.Filter.DateFrom.Value.Date > vm.Filter.DateTo.Value.Date)
        {
            vm.ErrorMessage = "From Date cannot be later than To Date.";
            return vm;
        }

        var result = await _apiClient.GetDashboardAnalyticsAsync(vm.Filter, ct);
        if (result.Success && result.Data != null)
        {
            vm.Analytics = result.Data;
            return vm;
        }

        if (result.StatusCode == StatusCodes.Status403Forbidden)
        {
            bool isPlatformAdmin = User.IsInRole("PlatformAdmin") || User.FindFirst("is_platform_admin")?.Value == "True";
            bool hasSupportCtx = (Guid.TryParse(User.FindFirst("school_id")?.Value, out var sid) && sid != Guid.Empty) ||
                                 (Guid.TryParse(User.FindFirst("tenant_id")?.Value, out var tid) && tid != Guid.Empty);
            if (isPlatformAdmin && !hasSupportCtx)
            {
                vm.RequiresSupportContext = true;
                vm.ErrorMessage = result.ErrorMessage ?? "Select an authorized tenant or school support context before viewing school analytics.";
                return vm;
            }

            vm.IsUnauthorized = true;
            vm.ErrorMessage = result.ErrorMessage ?? "You do not have permission to view analytics in this scope.";
            return vm;
        }

        vm.ErrorMessage = result.ErrorMessage ?? "Unable to load analytics data right now.";
        return vm;
    }
}
