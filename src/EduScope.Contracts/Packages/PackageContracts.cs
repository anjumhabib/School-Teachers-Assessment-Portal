namespace EduScope.Contracts.Packages;

public record PackageLimitDto(
    string Key,
    string LimitName,
    int MaxValue
);

public record PackageFeatureDto(
    string Key,
    string FeatureName,
    bool IsEnabled
);

public record PackageVersionDto(
    Guid Id,
    Guid PackageId,
    int VersionNumber,
    decimal MonthlyPrice,
    decimal AnnualPrice,
    int TrialDays,
    int GraceDays,
    bool IsPublished,
    DateTime? PublishedAtUtc,
    IReadOnlyList<PackageLimitDto> Limits,
    IReadOnlyList<PackageFeatureDto> Features
);

public record PackageDto(
    Guid Id,
    string Name,
    string Code,
    string Description,
    bool IsActive,
    int DisplayOrder,
    PackageVersionDto? CurrentPublishedVersion,
    IReadOnlyList<PackageVersionDto> Versions
);

public record CreatePackageRequest(
    string Name,
    string Code,
    string Description,
    int DisplayOrder,
    decimal MonthlyPrice,
    decimal AnnualPrice,
    int TrialDays,
    int GraceDays,
    Dictionary<string, int> Limits,
    Dictionary<string, bool> Features
);

public record CreatePackageVersionRequest(
    decimal MonthlyPrice,
    decimal AnnualPrice,
    int TrialDays,
    int GraceDays,
    Dictionary<string, int> Limits,
    Dictionary<string, bool> Features,
    bool PublishImmediately
);
