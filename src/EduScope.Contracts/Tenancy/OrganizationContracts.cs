using EduScope.Contracts.Subscriptions;

namespace EduScope.Contracts.Tenancy;

public record OrganizationDto(
    Guid Id,
    string Name,
    string Code,
    string Status,
    string PrimaryContactEmail,
    string? PrimaryContactPhone,
    string TimeZoneId,
    int SchoolCount,
    int BranchCount,
    string? CurrentPackageName,
    string? SubscriptionStatus,
    DateTime? SubscriptionExpiresAtUtc,
    DateTime CreatedAtUtc
);

public record OrganizationDetailDto(
    Guid Id,
    string Name,
    string Code,
    string Status,
    string PrimaryContactEmail,
    string? PrimaryContactPhone,
    string TimeZoneId,
    IReadOnlyList<SchoolDto> Schools,
    SubscriptionDto? ActiveSubscription,
    TenantUsageDto? Usage,
    DateTime CreatedAtUtc
);

public record CreateOrganizationRequest(
    string Name,
    string Code,
    string PrimaryContactEmail,
    string? PrimaryContactPhone,
    string? TimeZoneId,
    Guid? InitialPackageVersionId
);

public record UpdateOrganizationRequest(
    string Name,
    string PrimaryContactEmail,
    string? PrimaryContactPhone,
    string TimeZoneId
);

public record UpdateTenantStatusRequest(
    string Status,
    string? Reason
);
