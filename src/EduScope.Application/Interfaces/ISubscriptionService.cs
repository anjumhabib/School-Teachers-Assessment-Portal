using EduScope.Contracts.Subscriptions;

namespace EduScope.Application.Interfaces;

public interface ISubscriptionService
{
    Task<IReadOnlyList<SubscriptionDto>> GetSubscriptionsAsync(Guid? tenantId = null, CancellationToken cancellationToken = default);
    Task<SubscriptionDto?> GetSubscriptionByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<SubscriptionDto?> GetActiveSubscriptionForTenantAsync(Guid tenantId, CancellationToken cancellationToken = default);
    Task<SubscriptionDto> AssignSubscriptionAsync(AssignSubscriptionRequest request, CancellationToken cancellationToken = default);
    Task<bool> UpdateSubscriptionStatusAsync(Guid id, UpdateSubscriptionStatusRequest request, CancellationToken cancellationToken = default);
    Task<TenantUsageDto> GetTenantUsageAsync(Guid tenantId, CancellationToken cancellationToken = default);
}
