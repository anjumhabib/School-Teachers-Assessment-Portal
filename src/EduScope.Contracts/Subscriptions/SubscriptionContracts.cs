namespace EduScope.Contracts.Subscriptions;

public record SubscriptionDto(
    Guid Id,
    Guid TenantId,
    string TenantName,
    Guid PackageVersionId,
    string PackageName,
    int PackageVersionNumber,
    string Status,
    DateTime StartDateUtc,
    DateTime? EndDateUtc,
    DateTime? GracePeriodEndUtc,
    bool AutoRenew,
    string BillingCycle,
    decimal CurrentPrice,
    bool IsActive
);

public record TenantUsageDto(
    Guid TenantId,
    int SchoolCount,
    int MaxSchools,
    int BranchCount,
    int MaxBranches,
    int ActiveUserCount,
    int MaxActiveUsers,
    int StudentCount,
    int MaxEnrolledStudents,
    bool IsWithinLimits,
    IReadOnlyDictionary<string, bool> EnabledFeatures
);

public record AssignSubscriptionRequest(
    Guid TenantId,
    Guid PackageVersionId,
    string BillingCycle,
    int? DurationDays,
    bool AutoRenew
);

public record UpdateSubscriptionStatusRequest(
    string Status,
    string? Reason,
    DateTime? GracePeriodEndUtc
);

public record QuotaCheckResultDto(
    bool IsAllowed,
    string LimitKey,
    int CurrentCount,
    int MaxAllowed,
    string? Message
);
