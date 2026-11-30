using EduScope.Contracts.Subscriptions;
using EduScope.Domain.Enums;

namespace EduScope.Application.Interfaces;

public interface IFeatureEntitlementService
{
    Task<bool> IsFeatureEnabledAsync(Guid tenantId, FeatureKey key, CancellationToken cancellationToken = default);
    Task EnsureWithinQuotaAsync(Guid tenantId, LimitKey key, int requestedAdditionalCount = 1, CancellationToken cancellationToken = default);
    Task<TenantUsageDto> GetCurrentUsageAsync(Guid tenantId, CancellationToken cancellationToken = default);
    Task<QuotaCheckResultDto> CheckQuotaAsync(Guid tenantId, LimitKey key, CancellationToken cancellationToken = default);
}
