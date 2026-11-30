using EduScope.Domain.Common;
using EduScope.Domain.Entities.Packages;
using EduScope.Domain.Entities.Tenancy;
using EduScope.Domain.Enums;

namespace EduScope.Domain.Entities.Subscriptions;

public class OrganizationSubscription : AuditableEntity, ITenantScopedEntity
{
    public Guid TenantId { get; set; }
    public Tenant? Tenant { get; set; }

    public Guid PackageVersionId { get; set; }
    public PackageVersion? PackageVersion { get; set; }

    public SubscriptionStatus Status { get; set; } = SubscriptionStatus.Trial;
    public BillingCycle BillingCycle { get; set; } = BillingCycle.Monthly;
    public DateTime StartDateUtc { get; set; } = DateTime.UtcNow;
    public DateTime? EndDateUtc { get; set; }
    public DateTime? TrialEndsAtUtc { get; set; }
    public DateTime? GraceEndsAtUtc { get; set; }
    public bool AutoRenew { get; set; } = true;

    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public ICollection<SubscriptionPeriod> Periods { get; set; } = new List<SubscriptionPeriod>();
    public ICollection<EntitlementOverride> Overrides { get; set; } = new List<EntitlementOverride>();
}

public class SubscriptionPeriod : AuditableEntity, ITenantScopedEntity
{
    public Guid TenantId { get; set; }
    public Guid SubscriptionId { get; set; }
    public OrganizationSubscription? Subscription { get; set; }

    public DateTime PeriodStartUtc { get; set; }
    public DateTime PeriodEndUtc { get; set; }
    public decimal AmountDue { get; set; }
    public decimal AmountPaid { get; set; }
    public string Currency { get; set; } = "USD";
    public bool IsPaid { get; set; }
    public DateTime? PaidAtUtc { get; set; }
    public string? PaymentReference { get; set; }
}

public class EntitlementOverride : AuditableEntity, ITenantScopedEntity
{
    public Guid TenantId { get; set; }
    public Guid SubscriptionId { get; set; }
    public OrganizationSubscription? Subscription { get; set; }

    public LimitKey? LimitKey { get; set; }
    public long? OverriddenLimitValue { get; set; }

    public FeatureKey? FeatureKey { get; set; }
    public bool? OverriddenFeatureEnabled { get; set; }

    public string Reason { get; set; } = string.Empty;
    public DateTime? ExpiresAtUtc { get; set; }
}

public class UsageCounter : BaseEntity, ITenantScopedEntity
{
    public Guid TenantId { get; set; }
    public LimitKey Key { get; set; }
    public string MetricPeriod { get; set; } = string.Empty; // e.g. "2026-11" or "TOTAL"
    public long CurrentValue { get; set; }
    public DateTime LastUpdatedUtc { get; set; } = DateTime.UtcNow;
}
