using EduScope.Application.Common.Interfaces;
using EduScope.Application.Interfaces;
using EduScope.Contracts.Subscriptions;
using EduScope.Domain.Entities.Subscriptions;
using EduScope.Domain.Enums;
using EduScope.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EduScope.Infrastructure.Services;

public class SubscriptionService : ISubscriptionService
{
    private readonly EduScopeDbContext _context;
    private readonly ICurrentTenantContext _tenantContext;
    private readonly IFeatureEntitlementService _entitlementService;

    public SubscriptionService(
        EduScopeDbContext context,
        ICurrentTenantContext tenantContext,
        IFeatureEntitlementService entitlementService)
    {
        _context = context;
        _tenantContext = tenantContext;
        _entitlementService = entitlementService;
    }

    public async Task<IReadOnlyList<SubscriptionDto>> GetSubscriptionsAsync(Guid? tenantId = null, CancellationToken cancellationToken = default)
    {
        var targetTenantId = _tenantContext.IsPlatformAdmin ? tenantId : _tenantContext.TenantId;
        var query = _context.Subscriptions.IgnoreQueryFilters()
            .Include(s => s.Tenant)
            .Include(s => s.PackageVersion)
                .ThenInclude(v => v!.Package)
            .AsQueryable();

        if (targetTenantId.HasValue)
        {
            query = query.Where(s => s.TenantId == targetTenantId.Value);
        }

        var subs = await query.OrderByDescending(s => s.CreatedAtUtc).ToListAsync(cancellationToken);
        return subs.Select(MapToDto).ToList();
    }

    public async Task<SubscriptionDto?> GetSubscriptionByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var sub = await _context.Subscriptions.IgnoreQueryFilters()
            .Include(s => s.Tenant)
            .Include(s => s.PackageVersion)
                .ThenInclude(v => v!.Package)
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

        if (sub == null) return null;

        if (!_tenantContext.IsPlatformAdmin && _tenantContext.TenantId != sub.TenantId)
        {
            return null; // Cross-tenant isolation
        }

        return MapToDto(sub);
    }

    public async Task<SubscriptionDto?> GetActiveSubscriptionForTenantAsync(Guid tenantId, CancellationToken cancellationToken = default)
    {
        if (!_tenantContext.IsPlatformAdmin && _tenantContext.TenantId != tenantId)
        {
            return null;
        }

        var sub = await _context.Subscriptions.IgnoreQueryFilters()
            .Include(s => s.Tenant)
            .Include(s => s.PackageVersion)
                .ThenInclude(v => v!.Package)
            .Where(s => s.TenantId == tenantId)
            .OrderByDescending(s => s.CreatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

        return sub != null ? MapToDto(sub) : null;
    }

    public async Task<SubscriptionDto> AssignSubscriptionAsync(AssignSubscriptionRequest request, CancellationToken cancellationToken = default)
    {
        if (!_tenantContext.IsPlatformAdmin)
        {
            throw new UnauthorizedAccessException("Only Platform Administrators can assign subscriptions.");
        }

        var tenant = await _context.Tenants.IgnoreQueryFilters()
            .FirstOrDefaultAsync(t => t.Id == request.TenantId, cancellationToken);

        if (tenant == null)
        {
            throw new InvalidOperationException($"Tenant '{request.TenantId}' was not found.");
        }

        var packageVersion = await _context.PackageVersions.IgnoreQueryFilters()
            .Include(v => v.Package)
            .FirstOrDefaultAsync(v => v.Id == request.PackageVersionId, cancellationToken);

        if (packageVersion == null)
        {
            throw new InvalidOperationException($"Package version '{request.PackageVersionId}' was not found.");
        }

        if (!Enum.TryParse<BillingCycle>(request.BillingCycle, true, out var cycle))
        {
            cycle = BillingCycle.Monthly;
        }

        var now = DateTime.UtcNow;
        var isTrial = packageVersion.TrialDays > 0;
        var durationDays = request.DurationDays ?? (isTrial ? packageVersion.TrialDays : (cycle == BillingCycle.Annual ? 365 : 30));

        var sub = new OrganizationSubscription
        {
            TenantId = request.TenantId,
            PackageVersionId = request.PackageVersionId,
            Status = isTrial ? SubscriptionStatus.Trial : SubscriptionStatus.Active,
            BillingCycle = cycle,
            StartDateUtc = now,
            EndDateUtc = now.AddDays(durationDays),
            GraceEndsAtUtc = packageVersion.GraceDays > 0 ? now.AddDays(durationDays + packageVersion.GraceDays) : null,
            AutoRenew = request.AutoRenew
        };

        _context.Subscriptions.Add(sub);
        await _context.SaveChangesAsync(cancellationToken);

        sub.Tenant = tenant;
        sub.PackageVersion = packageVersion;

        return MapToDto(sub);
    }

    public async Task<bool> UpdateSubscriptionStatusAsync(Guid id, UpdateSubscriptionStatusRequest request, CancellationToken cancellationToken = default)
    {
        if (!_tenantContext.IsPlatformAdmin)
        {
            throw new UnauthorizedAccessException("Only Platform Administrators can modify subscription lifecycle status.");
        }

        var sub = await _context.Subscriptions.IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

        if (sub == null) return false;

        if (Enum.TryParse<SubscriptionStatus>(request.Status, true, out var newStatus))
        {
            sub.Status = newStatus;
            if (request.GracePeriodEndUtc.HasValue)
            {
                sub.GraceEndsAtUtc = request.GracePeriodEndUtc.Value;
            }

            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }

        return false;
    }

    public async Task<TenantUsageDto> GetTenantUsageAsync(Guid tenantId, CancellationToken cancellationToken = default)
    {
        if (!_tenantContext.IsPlatformAdmin && _tenantContext.TenantId != tenantId)
        {
            throw new UnauthorizedAccessException("Access to other tenant usage metrics is restricted.");
        }

        return await _entitlementService.GetCurrentUsageAsync(tenantId, cancellationToken);
    }

    private static SubscriptionDto MapToDto(OrganizationSubscription s) => new(
        Id: s.Id,
        TenantId: s.TenantId,
        TenantName: s.Tenant?.Name ?? "Organization",
        PackageVersionId: s.PackageVersionId,
        PackageName: s.PackageVersion?.Package?.Name ?? "Package",
        PackageVersionNumber: s.PackageVersion?.VersionNumber ?? 1,
        Status: s.Status.ToString(),
        StartDateUtc: s.StartDateUtc,
        EndDateUtc: s.EndDateUtc,
        GracePeriodEndUtc: s.GraceEndsAtUtc,
        AutoRenew: s.AutoRenew,
        BillingCycle: s.BillingCycle.ToString(),
        CurrentPrice: s.BillingCycle == BillingCycle.Annual ? (s.PackageVersion?.AnnualPrice ?? 0) : (s.PackageVersion?.MonthlyPrice ?? 0),
        IsActive: s.Status == SubscriptionStatus.Active || s.Status == SubscriptionStatus.Trial
    );
}
