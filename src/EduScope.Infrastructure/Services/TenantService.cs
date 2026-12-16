using EduScope.Application.Common.Interfaces;
using EduScope.Application.Interfaces;
using EduScope.Contracts.Subscriptions;
using EduScope.Contracts.Tenancy;
using EduScope.Domain.Entities.Packages;
using EduScope.Domain.Entities.Subscriptions;
using EduScope.Domain.Entities.Tenancy;
using EduScope.Domain.Enums;
using EduScope.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EduScope.Infrastructure.Services;

public class TenantService : ITenantService
{
    private readonly EduScopeDbContext _context;
    private readonly ICurrentTenantContext _tenantContext;
    private readonly IFeatureEntitlementService _entitlementService;

    public TenantService(
        EduScopeDbContext context,
        ICurrentTenantContext tenantContext,
        IFeatureEntitlementService entitlementService)
    {
        _context = context;
        _tenantContext = tenantContext;
        _entitlementService = entitlementService;
    }

    public async Task<IReadOnlyList<OrganizationDto>> GetOrganizationsAsync(CancellationToken cancellationToken = default)
    {
        var query = _context.Tenants.IgnoreQueryFilters().AsQueryable();

        if (!_tenantContext.IsPlatformAdmin)
        {
            var userTenantId = _tenantContext.TenantId;
            query = query.Where(t => t.Id == userTenantId);
        }

        var tenants = await query
            .Include(t => t.Schools.Where(s => !s.IsDeleted))
                .ThenInclude(s => s.Branches.Where(b => !b.IsDeleted))
            .OrderBy(t => t.Name)
            .ToListAsync(cancellationToken);

        var tenantIds = tenants.Select(t => t.Id).ToList();

        var subscriptions = await _context.Subscriptions.IgnoreQueryFilters()
            .Include(s => s.PackageVersion)
                .ThenInclude(v => v!.Package)
            .Where(s => tenantIds.Contains(s.TenantId))
            .OrderByDescending(s => s.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        var subLookup = subscriptions
            .GroupBy(s => s.TenantId)
            .ToDictionary(g => g.Key, g => g.First());

        var result = new List<OrganizationDto>();
        foreach (var t in tenants)
        {
            subLookup.TryGetValue(t.Id, out var sub);
            int branchCount = t.Schools.Sum(s => s.Branches.Count);

            result.Add(new OrganizationDto(
                Id: t.Id,
                Name: t.Name,
                Code: t.Code,
                Status: t.Status.ToString(),
                PrimaryContactEmail: t.PrimaryContactEmail ?? string.Empty,
                PrimaryContactPhone: t.PrimaryContactPhone,
                TimeZoneId: t.TimeZoneId ?? "Pakistan Standard Time",
                SchoolCount: t.Schools.Count,
                BranchCount: branchCount,
                CurrentPackageName: sub?.PackageVersion?.Package?.Name,
                SubscriptionStatus: sub?.Status.ToString(),
                SubscriptionExpiresAtUtc: sub?.EndDateUtc,
                CreatedAtUtc: t.CreatedAtUtc
            ));
        }

        return result;
    }

    public async Task<OrganizationDetailDto?> GetOrganizationByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        if (!_tenantContext.IsPlatformAdmin && _tenantContext.TenantId != id)
        {
            return null; // Tenant isolation: forbidden / non-disclosing
        }

        var tenant = await _context.Tenants.IgnoreQueryFilters()
            .Include(t => t.Schools.Where(s => !s.IsDeleted))
                .ThenInclude(s => s.Branches.Where(b => !b.IsDeleted))
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

        if (tenant == null)
        {
            return null;
        }

        var sub = await _context.Subscriptions.IgnoreQueryFilters()
            .Include(s => s.PackageVersion)
                .ThenInclude(v => v!.Package)
            .Where(s => s.TenantId == id)
            .OrderByDescending(s => s.CreatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

        SubscriptionDto? subDto = null;
        if (sub != null)
        {
            subDto = new SubscriptionDto(
                Id: sub.Id,
                TenantId: sub.TenantId,
                TenantName: tenant.Name,
                PackageVersionId: sub.PackageVersionId,
                PackageName: sub.PackageVersion?.Package?.Name ?? "Package",
                PackageVersionNumber: sub.PackageVersion?.VersionNumber ?? 1,
                Status: sub.Status.ToString(),
                StartDateUtc: sub.StartDateUtc,
                EndDateUtc: sub.EndDateUtc,
                GracePeriodEndUtc: sub.GraceEndsAtUtc,
                AutoRenew: sub.AutoRenew,
                BillingCycle: sub.BillingCycle.ToString(),
                CurrentPrice: sub.PackageVersion?.MonthlyPrice ?? 0,
                IsActive: sub.Status == SubscriptionStatus.Active || sub.Status == SubscriptionStatus.Trial
            );
        }

        var usage = await _entitlementService.GetCurrentUsageAsync(id, cancellationToken);

        var schoolDtos = tenant.Schools.Select(s => new SchoolDto(
            Id: s.Id,
            TenantId: s.TenantId,
            Name: s.Name,
            Code: s.Code,
            LogoUrl: s.LogoUrl,
            IsActive: s.IsActive,
            BranchCount: s.Branches.Count,
            Branches: s.Branches.Select(b => new BranchDto(
                Id: b.Id,
                TenantId: b.TenantId,
                SchoolId: b.SchoolId,
                SchoolName: s.Name,
                Name: b.Name,
                Code: b.Code,
                Address: b.Address,
                City: b.City,
                Phone: b.Phone,
                Email: b.Email,
                TimeZoneId: b.TimeZoneId,
                IsActive: b.IsActive,
                StudentCount: 0,
                StaffCount: 0
            )).ToList()
        )).ToList();

        return new OrganizationDetailDto(
            Id: tenant.Id,
            Name: tenant.Name,
            Code: tenant.Code,
            Status: tenant.Status.ToString(),
            PrimaryContactEmail: tenant.PrimaryContactEmail ?? string.Empty,
            PrimaryContactPhone: tenant.PrimaryContactPhone,
            TimeZoneId: tenant.TimeZoneId ?? "Pakistan Standard Time",
            Schools: schoolDtos,
            ActiveSubscription: subDto,
            Usage: usage,
            CreatedAtUtc: tenant.CreatedAtUtc
        );
    }

    public async Task<OrganizationDto> CreateOrganizationAsync(CreateOrganizationRequest request, CancellationToken cancellationToken = default)
    {
        var existing = await _context.Tenants.IgnoreQueryFilters()
            .FirstOrDefaultAsync(t => t.Code == request.Code, cancellationToken);

        if (existing != null)
        {
            throw new InvalidOperationException($"An organization with code '{request.Code}' already exists.");
        }

        var tenant = new Tenant
        {
            Name = request.Name,
            Code = request.Code.ToLowerInvariant().Trim(),
            PrimaryContactEmail = request.PrimaryContactEmail,
            PrimaryContactPhone = request.PrimaryContactPhone,
            TimeZoneId = string.IsNullOrWhiteSpace(request.TimeZoneId) ? "Pakistan Standard Time" : request.TimeZoneId,
            Status = TenantStatus.Active
        };

        _context.Tenants.Add(tenant);
        await _context.SaveChangesAsync(cancellationToken);

        // Assign initial subscription
        PackageVersion? packageVersion = null;
        if (request.InitialPackageVersionId.HasValue)
        {
            packageVersion = await _context.PackageVersions.IgnoreQueryFilters()
                .Include(v => v.Package)
                .FirstOrDefaultAsync(v => v.Id == request.InitialPackageVersionId.Value, cancellationToken);
        }

        if (packageVersion == null)
        {
            // Default to latest published trial or pro package
            packageVersion = await _context.PackageVersions.IgnoreQueryFilters()
                .Include(v => v.Package)
                .Where(v => v.IsPublished)
                .OrderBy(v => v.Package!.DisplayOrder)
                .FirstOrDefaultAsync(cancellationToken);
        }

        if (packageVersion != null)
        {
            var isTrial = packageVersion.TrialDays > 0;
            var sub = new OrganizationSubscription
            {
                TenantId = tenant.Id,
                PackageVersionId = packageVersion.Id,
                Status = isTrial ? SubscriptionStatus.Trial : SubscriptionStatus.Active,
                BillingCycle = BillingCycle.Monthly,
                StartDateUtc = DateTime.UtcNow,
                EndDateUtc = isTrial ? DateTime.UtcNow.AddDays(packageVersion.TrialDays) : DateTime.UtcNow.AddYears(1),
                GraceEndsAtUtc = packageVersion.GraceDays > 0 ? DateTime.UtcNow.AddDays((isTrial ? packageVersion.TrialDays : 365) + packageVersion.GraceDays) : null,
                AutoRenew = true
            };
            _context.Subscriptions.Add(sub);
            await _context.SaveChangesAsync(cancellationToken);
        }

        return new OrganizationDto(
            Id: tenant.Id,
            Name: tenant.Name,
            Code: tenant.Code,
            Status: tenant.Status.ToString(),
            PrimaryContactEmail: tenant.PrimaryContactEmail,
            PrimaryContactPhone: tenant.PrimaryContactPhone,
            TimeZoneId: tenant.TimeZoneId,
            SchoolCount: 0,
            BranchCount: 0,
            CurrentPackageName: packageVersion?.Package?.Name,
            SubscriptionStatus: packageVersion != null ? (packageVersion.TrialDays > 0 ? "Trial" : "Active") : null,
            SubscriptionExpiresAtUtc: packageVersion?.TrialDays > 0 ? DateTime.UtcNow.AddDays(packageVersion.TrialDays) : DateTime.UtcNow.AddYears(1),
            CreatedAtUtc: tenant.CreatedAtUtc
        );
    }

    public async Task<OrganizationDto?> UpdateOrganizationAsync(Guid id, UpdateOrganizationRequest request, CancellationToken cancellationToken = default)
    {
        if (!_tenantContext.IsPlatformAdmin && _tenantContext.TenantId != id)
        {
            return null;
        }

        if (!_tenantContext.IsPlatformAdmin && !_tenantContext.HasRole(SystemRole.Owner))
        {
            throw new UnauthorizedAccessException("Only Organization Owners or Platform Administrators can update organization details.");
        }

        var tenant = await _context.Tenants.IgnoreQueryFilters()
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

        if (tenant == null) return null;

        tenant.Name = request.Name;
        tenant.PrimaryContactEmail = request.PrimaryContactEmail;
        tenant.PrimaryContactPhone = request.PrimaryContactPhone;
        tenant.TimeZoneId = request.TimeZoneId;

        await _context.SaveChangesAsync(cancellationToken);

        return (await GetOrganizationsAsync(cancellationToken)).FirstOrDefault(o => o.Id == id);
    }

    public async Task<bool> UpdateTenantStatusAsync(Guid id, UpdateTenantStatusRequest request, CancellationToken cancellationToken = default)
    {
        if (!_tenantContext.IsPlatformAdmin)
        {
            throw new UnauthorizedAccessException("Only Platform Administrators can alter tenant activation status.");
        }

        var tenant = await _context.Tenants.IgnoreQueryFilters()
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

        if (tenant == null) return false;

        if (Enum.TryParse<TenantStatus>(request.Status, true, out var newStatus))
        {
            tenant.Status = newStatus;

            // If suspended, also suspend subscription
            if (newStatus == TenantStatus.Suspended)
            {
                var activeSubs = await _context.Subscriptions.IgnoreQueryFilters()
                    .Where(s => s.TenantId == id && (s.Status == SubscriptionStatus.Active || s.Status == SubscriptionStatus.Trial))
                    .ToListAsync(cancellationToken);

                foreach (var s in activeSubs)
                {
                    s.Status = SubscriptionStatus.Suspended;
                }
            }
            else if (newStatus == TenantStatus.Active)
            {
                var suspendedSubs = await _context.Subscriptions.IgnoreQueryFilters()
                    .Where(s => s.TenantId == id && s.Status == SubscriptionStatus.Suspended)
                    .ToListAsync(cancellationToken);

                foreach (var s in suspendedSubs)
                {
                    s.Status = SubscriptionStatus.Active;
                }
            }

            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }

        return false;
    }
}
