using EduScope.Application.Common.Exceptions;
using EduScope.Application.Interfaces;
using EduScope.Contracts.Subscriptions;
using EduScope.Domain.Entities.Packages;
using EduScope.Domain.Entities.Subscriptions;
using EduScope.Domain.Enums;
using EduScope.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EduScope.Infrastructure.Services;

public class FeatureEntitlementService : IFeatureEntitlementService
{
    private readonly EduScopeDbContext _context;

    public FeatureEntitlementService(EduScopeDbContext context)
    {
        _context = context;
    }

    public async Task<bool> IsFeatureEnabledAsync(Guid tenantId, FeatureKey key, CancellationToken cancellationToken = default)
    {
        var tenant = await _context.Tenants.IgnoreQueryFilters()
            .FirstOrDefaultAsync(t => t.Id == tenantId, cancellationToken);

        if (tenant == null || tenant.Status == TenantStatus.Suspended || tenant.Status == TenantStatus.Archived)
        {
            return false;
        }

        var subscription = await _context.Subscriptions.IgnoreQueryFilters()
            .Include(s => s.PackageVersion)
                .ThenInclude(v => v!.Features)
            .Where(s => s.TenantId == tenantId)
            .OrderByDescending(s => s.CreatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

        if (subscription == null ||
            subscription.Status == SubscriptionStatus.Suspended ||
            subscription.Status == SubscriptionStatus.Expired ||
            subscription.Status == SubscriptionStatus.Cancelled)
        {
            return false;
        }

        // Check explicit override first
        var now = DateTime.UtcNow;
        var overrideRecord = await _context.EntitlementOverrides.IgnoreQueryFilters()
            .Where(o => o.TenantId == tenantId && o.FeatureKey == key && !o.IsDeleted && (o.ExpiresAtUtc == null || o.ExpiresAtUtc > now))
            .OrderByDescending(o => o.CreatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

        if (overrideRecord != null && overrideRecord.OverriddenFeatureEnabled.HasValue)
        {
            return overrideRecord.OverriddenFeatureEnabled.Value;
        }

        // Check package version features
        var feature = subscription.PackageVersion?.Features.FirstOrDefault(f => f.Key == key);
        return feature?.IsEnabled ?? false;
    }

    public async Task EnsureWithinQuotaAsync(Guid tenantId, LimitKey key, int requestedAdditionalCount = 1, CancellationToken cancellationToken = default)
    {
        var tenant = await _context.Tenants.IgnoreQueryFilters()
            .FirstOrDefaultAsync(t => t.Id == tenantId, cancellationToken);

        if (tenant == null)
        {
            throw new InvalidOperationException($"Tenant with ID '{tenantId}' does not exist.");
        }

        if (tenant.Status == TenantStatus.Suspended || tenant.Status == TenantStatus.Archived)
        {
            throw new SubscriptionSuspendedException(tenantId, SubscriptionStatus.Suspended);
        }

        var subscription = await _context.Subscriptions.IgnoreQueryFilters()
            .Include(s => s.PackageVersion)
                .ThenInclude(v => v!.Limits)
            .Where(s => s.TenantId == tenantId)
            .OrderByDescending(s => s.CreatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

        if (subscription == null)
        {
            throw new SubscriptionSuspendedException(tenantId, SubscriptionStatus.Expired);
        }

        if (subscription.Status == SubscriptionStatus.Suspended ||
            subscription.Status == SubscriptionStatus.Expired ||
            subscription.Status == SubscriptionStatus.Cancelled)
        {
            throw new SubscriptionSuspendedException(tenantId, subscription.Status);
        }

        // Check if grace period has expired
        var now = DateTime.UtcNow;
        if (subscription.Status == SubscriptionStatus.Grace &&
            subscription.GraceEndsAtUtc.HasValue &&
            subscription.GraceEndsAtUtc.Value < now)
        {
            throw new SubscriptionSuspendedException(tenantId, SubscriptionStatus.Expired);
        }

        int maxAllowed = int.MaxValue;

        // Check package limits
        var limitEntry = subscription.PackageVersion?.Limits.FirstOrDefault(l => l.Key == key);
        if (limitEntry != null)
        {
            maxAllowed = (int)limitEntry.MaxValue;
        }

        // Check entitlement override
        var overrideRecord = await _context.EntitlementOverrides.IgnoreQueryFilters()
            .Where(o => o.TenantId == tenantId && o.LimitKey == key && !o.IsDeleted && (o.ExpiresAtUtc == null || o.ExpiresAtUtc > now))
            .OrderByDescending(o => o.CreatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

        if (overrideRecord != null && overrideRecord.OverriddenLimitValue.HasValue)
        {
            maxAllowed = (int)overrideRecord.OverriddenLimitValue.Value;
        }

        int currentUsage = await GetCurrentLimitUsageAsync(tenantId, key, cancellationToken);

        if (currentUsage + requestedAdditionalCount > maxAllowed)
        {
            throw new QuotaExceededException(key, currentUsage, maxAllowed);
        }
    }

    public async Task<QuotaCheckResultDto> CheckQuotaAsync(Guid tenantId, LimitKey key, CancellationToken cancellationToken = default)
    {
        try
        {
            await EnsureWithinQuotaAsync(tenantId, key, 1, cancellationToken);
            int current = await GetCurrentLimitUsageAsync(tenantId, key, cancellationToken);
            int max = await GetMaxAllowedLimitAsync(tenantId, key, cancellationToken);
            return new QuotaCheckResultDto(true, key.ToString(), current, max, "Quota available.");
        }
        catch (QuotaExceededException ex)
        {
            return new QuotaCheckResultDto(false, key.ToString(), ex.CurrentCount, ex.MaxAllowed, ex.Message);
        }
        catch (SubscriptionSuspendedException ex)
        {
            return new QuotaCheckResultDto(false, key.ToString(), 0, 0, ex.Message);
        }
    }

    public async Task<TenantUsageDto> GetCurrentUsageAsync(Guid tenantId, CancellationToken cancellationToken = default)
    {
        int schoolCount = await _context.Schools.IgnoreQueryFilters().CountAsync(s => s.TenantId == tenantId && !s.IsDeleted, cancellationToken);
        int branchCount = await _context.Branches.IgnoreQueryFilters().CountAsync(b => b.TenantId == tenantId && !b.IsDeleted, cancellationToken);
        int userCount = await _context.UserTenantMemberships.IgnoreQueryFilters().CountAsync(m => m.TenantId == tenantId && m.IsActive, cancellationToken);
        int studentCount = await _context.Students.IgnoreQueryFilters().CountAsync(s => s.TenantId == tenantId && !s.IsDeleted, cancellationToken);

        int maxSchools = await GetMaxAllowedLimitAsync(tenantId, LimitKey.MaxSchools, cancellationToken);
        int maxBranches = await GetMaxAllowedLimitAsync(tenantId, LimitKey.MaxBranches, cancellationToken);
        int maxUsers = await GetMaxAllowedLimitAsync(tenantId, LimitKey.MaxActiveUsers, cancellationToken);
        int maxStudents = await GetMaxAllowedLimitAsync(tenantId, LimitKey.MaxEnrolledStudents, cancellationToken);

        bool withinLimits = schoolCount <= maxSchools &&
                            branchCount <= maxBranches &&
                            userCount <= maxUsers &&
                            studentCount <= maxStudents;

        // Features map
        var featuresMap = new Dictionary<string, bool>();
        foreach (var fKey in Enum.GetValues<FeatureKey>())
        {
            featuresMap[fKey.ToString()] = await IsFeatureEnabledAsync(tenantId, fKey, cancellationToken);
        }

        return new TenantUsageDto(
            TenantId: tenantId,
            SchoolCount: schoolCount,
            MaxSchools: maxSchools,
            BranchCount: branchCount,
            MaxBranches: maxBranches,
            ActiveUserCount: userCount,
            MaxActiveUsers: maxUsers,
            StudentCount: studentCount,
            MaxEnrolledStudents: maxStudents,
            IsWithinLimits: withinLimits,
            EnabledFeatures: featuresMap
        );
    }

    private async Task<int> GetCurrentLimitUsageAsync(Guid tenantId, LimitKey key, CancellationToken cancellationToken)
    {
        return key switch
        {
            LimitKey.MaxSchools => await _context.Schools.IgnoreQueryFilters()
                .CountAsync(s => s.TenantId == tenantId && !s.IsDeleted, cancellationToken),

            LimitKey.MaxBranches => await _context.Branches.IgnoreQueryFilters()
                .CountAsync(b => b.TenantId == tenantId && !b.IsDeleted, cancellationToken),

            LimitKey.MaxActiveUsers => await _context.UserTenantMemberships.IgnoreQueryFilters()
                .CountAsync(m => m.TenantId == tenantId && m.IsActive, cancellationToken),

            LimitKey.MaxEnrolledStudents => await _context.Students.IgnoreQueryFilters()
                .CountAsync(s => s.TenantId == tenantId && !s.IsDeleted, cancellationToken),

            _ => 0
        };
    }

    private async Task<int> GetMaxAllowedLimitAsync(Guid tenantId, LimitKey key, CancellationToken cancellationToken)
    {
        var subscription = await _context.Subscriptions.IgnoreQueryFilters()
            .Include(s => s.PackageVersion)
                .ThenInclude(v => v!.Limits)
            .Where(s => s.TenantId == tenantId)
            .OrderByDescending(s => s.CreatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

        if (subscription?.PackageVersion == null)
        {
            return 1;
        }

        var limitEntry = subscription.PackageVersion.Limits.FirstOrDefault(l => l.Key == key);
        int max = limitEntry != null ? (int)limitEntry.MaxValue : 9999;

        // Check override
        var now = DateTime.UtcNow;
        var overrideRecord = await _context.EntitlementOverrides.IgnoreQueryFilters()
            .Where(o => o.TenantId == tenantId && o.LimitKey == key && !o.IsDeleted && (o.ExpiresAtUtc == null || o.ExpiresAtUtc > now))
            .OrderByDescending(o => o.CreatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

        if (overrideRecord != null && overrideRecord.OverriddenLimitValue.HasValue)
        {
            max = (int)overrideRecord.OverriddenLimitValue.Value;
        }

        return max;
    }
}
