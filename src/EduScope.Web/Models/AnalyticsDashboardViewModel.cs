using EduScope.Contracts.Dashboard;

namespace EduScope.Web.Models;

public class AnalyticsDashboardViewModel
{
    public DashboardAnalyticsDto? Analytics { get; set; }
    public DashboardAnalyticsFilterRequest Filter { get; set; } = new();
    public string DataEndpoint { get; set; } = "/analytics/data";
    public bool ShowHeader { get; set; } = true;
    public bool ShowFilters { get; set; } = true;
    public bool ShowDetailedSections { get; set; } = true;
    public bool IsUnauthorized { get; set; }
    public bool RequiresSupportContext { get; set; }
    public string? ErrorMessage { get; set; }
}
