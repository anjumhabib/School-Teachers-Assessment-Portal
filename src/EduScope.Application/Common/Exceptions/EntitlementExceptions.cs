using EduScope.Domain.Enums;

namespace EduScope.Application.Common.Exceptions;

public class QuotaExceededException : Exception
{
    public LimitKey LimitKey { get; }
    public int CurrentCount { get; }
    public int MaxAllowed { get; }

    public QuotaExceededException(LimitKey limitKey, int currentCount, int maxAllowed)
        : base($"Quota exceeded for '{limitKey}'. Current usage is {currentCount}, package maximum limit is {maxAllowed}.")
    {
        LimitKey = limitKey;
        CurrentCount = currentCount;
        MaxAllowed = maxAllowed;
    }
}

public class SubscriptionSuspendedException : Exception
{
    public Guid TenantId { get; }
    public SubscriptionStatus Status { get; }

    public SubscriptionSuspendedException(Guid tenantId, SubscriptionStatus status)
        : base($"Subscription for tenant '{tenantId}' is in '{status}' status. Active operations are suspended.")
    {
        TenantId = tenantId;
        Status = status;
    }
}

public class CrossTenantViolationException : Exception
{
    public CrossTenantViolationException(string message) : base(message) { }
}
