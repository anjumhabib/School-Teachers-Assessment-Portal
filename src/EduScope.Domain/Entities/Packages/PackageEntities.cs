using EduScope.Domain.Common;
using EduScope.Domain.Enums;

namespace EduScope.Domain.Entities.Packages;

public class Package : AuditableEntity
{
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public bool IsPublic { get; set; } = true;
    public int DisplayOrder { get; set; }

    public ICollection<PackageVersion> Versions { get; set; } = new List<PackageVersion>();
}

public class PackageVersion : AuditableEntity
{
    public Guid PackageId { get; set; }
    public Package? Package { get; set; }

    public int VersionNumber { get; set; }
    public decimal MonthlyPrice { get; set; }
    public decimal AnnualPrice { get; set; }
    public string Currency { get; set; } = "USD";
    public int TrialDays { get; set; } = 14;
    public int GraceDays { get; set; } = 7;
    public bool IsPublished { get; set; }
    public DateTime? PublishedAtUtc { get; set; }

    public ICollection<PackageLimit> Limits { get; set; } = new List<PackageLimit>();
    public ICollection<PackageFeature> Features { get; set; } = new List<PackageFeature>();
}

public class PackageLimit : BaseEntity
{
    public Guid PackageVersionId { get; set; }
    public PackageVersion? PackageVersion { get; set; }

    public LimitKey Key { get; set; }
    public long MaxValue { get; set; }
    public bool IsHardLimit { get; set; } = true;
}

public class PackageFeature : BaseEntity
{
    public Guid PackageVersionId { get; set; }
    public PackageVersion? PackageVersion { get; set; }

    public FeatureKey Key { get; set; }
    public bool IsEnabled { get; set; } = true;
}
