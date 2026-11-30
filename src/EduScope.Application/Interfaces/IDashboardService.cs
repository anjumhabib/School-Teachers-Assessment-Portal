using EduScope.Contracts.Dashboard;

namespace EduScope.Application.Interfaces;

public interface IDashboardService
{
    Task<DashboardSummaryDto> GetDashboardSummaryAsync(CancellationToken ct = default);
}
