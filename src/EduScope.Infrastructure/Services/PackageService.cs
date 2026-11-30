using EduScope.Application.Interfaces;
using EduScope.Contracts.Packages;
using EduScope.Domain.Entities.Packages;
using EduScope.Domain.Enums;
using EduScope.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EduScope.Infrastructure.Services;

public class PackageService : IPackageService
{
    private readonly EduScopeDbContext _context;

    public PackageService(EduScopeDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<PackageDto>> GetPackagesAsync(bool includeInactive = false, CancellationToken cancellationToken = default)
    {
        var query = _context.Packages.AsQueryable();
        if (!includeInactive)
        {
            query = query.Where(p => p.IsActive);
        }

        var packages = await query
            .Include(p => p.Versions)
                .ThenInclude(v => v.Limits)
            .Include(p => p.Versions)
                .ThenInclude(v => v.Features)
            .OrderBy(p => p.DisplayOrder)
            .ToListAsync(cancellationToken);

        return packages.Select(MapPackageToDto).ToList();
    }

    public async Task<PackageDto?> GetPackageByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var package = await _context.Packages
            .Include(p => p.Versions)
                .ThenInclude(v => v.Limits)
            .Include(p => p.Versions)
                .ThenInclude(v => v.Features)
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

        return package != null ? MapPackageToDto(package) : null;
    }

    public async Task<PackageDto> CreatePackageAsync(CreatePackageRequest request, CancellationToken cancellationToken = default)
    {
        var existing = await _context.Packages.FirstOrDefaultAsync(p => p.Code == request.Code, cancellationToken);
        if (existing != null)
        {
            throw new InvalidOperationException($"Package with code '{request.Code}' already exists.");
        }

        var package = new Package
        {
            Name = request.Name,
            Code = request.Code.ToUpperInvariant().Trim(),
            Description = request.Description,
            DisplayOrder = request.DisplayOrder,
            IsActive = true
        };

        var initialVersion = new PackageVersion
        {
            Package = package,
            VersionNumber = 1,
            MonthlyPrice = request.MonthlyPrice,
            AnnualPrice = request.AnnualPrice,
            TrialDays = request.TrialDays,
            GraceDays = request.GraceDays,
            IsPublished = true,
            PublishedAtUtc = DateTime.UtcNow
        };

        foreach (var (keyStr, maxVal) in request.Limits)
        {
            if (Enum.TryParse<LimitKey>(keyStr, true, out var key))
            {
                initialVersion.Limits.Add(new PackageLimit { Key = key, MaxValue = maxVal });
            }
        }

        foreach (var (keyStr, enabled) in request.Features)
        {
            if (Enum.TryParse<FeatureKey>(keyStr, true, out var key))
            {
                initialVersion.Features.Add(new PackageFeature { Key = key, IsEnabled = enabled });
            }
        }

        package.Versions.Add(initialVersion);
        _context.Packages.Add(package);
        await _context.SaveChangesAsync(cancellationToken);

        return MapPackageToDto(package);
    }

    public async Task<PackageVersionDto> CreatePackageVersionAsync(Guid packageId, CreatePackageVersionRequest request, CancellationToken cancellationToken = default)
    {
        var package = await _context.Packages
            .Include(p => p.Versions)
            .FirstOrDefaultAsync(p => p.Id == packageId, cancellationToken);

        if (package == null)
        {
            throw new InvalidOperationException($"Package '{packageId}' was not found.");
        }

        int nextVersionNumber = package.Versions.Count > 0
            ? package.Versions.Max(v => v.VersionNumber) + 1
            : 1;

        var newVersion = new PackageVersion
        {
            PackageId = packageId,
            VersionNumber = nextVersionNumber,
            MonthlyPrice = request.MonthlyPrice,
            AnnualPrice = request.AnnualPrice,
            TrialDays = request.TrialDays,
            GraceDays = request.GraceDays,
            IsPublished = request.PublishImmediately,
            PublishedAtUtc = request.PublishImmediately ? DateTime.UtcNow : null
        };

        foreach (var (keyStr, maxVal) in request.Limits)
        {
            if (Enum.TryParse<LimitKey>(keyStr, true, out var key))
            {
                newVersion.Limits.Add(new PackageLimit { Key = key, MaxValue = maxVal });
            }
        }

        foreach (var (keyStr, enabled) in request.Features)
        {
            if (Enum.TryParse<FeatureKey>(keyStr, true, out var key))
            {
                newVersion.Features.Add(new PackageFeature { Key = key, IsEnabled = enabled });
            }
        }

        _context.PackageVersions.Add(newVersion);
        await _context.SaveChangesAsync(cancellationToken);

        return MapVersionToDto(newVersion);
    }

    public async Task<bool> PublishPackageVersionAsync(Guid packageId, Guid versionId, CancellationToken cancellationToken = default)
    {
        var version = await _context.PackageVersions
            .FirstOrDefaultAsync(v => v.Id == versionId && v.PackageId == packageId, cancellationToken);

        if (version == null) return false;

        version.IsPublished = true;
        version.PublishedAtUtc = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static PackageDto MapPackageToDto(Package p)
    {
        var publishedVersions = p.Versions
            .Where(v => v.IsPublished)
            .OrderByDescending(v => v.VersionNumber)
            .ToList();

        var currentPublished = publishedVersions.FirstOrDefault();

        return new PackageDto(
            Id: p.Id,
            Name: p.Name,
            Code: p.Code,
            Description: p.Description,
            IsActive: p.IsActive,
            DisplayOrder: p.DisplayOrder,
            CurrentPublishedVersion: currentPublished != null ? MapVersionToDto(currentPublished) : null,
            Versions: p.Versions.OrderByDescending(v => v.VersionNumber).Select(MapVersionToDto).ToList()
        );
    }

    private static PackageVersionDto MapVersionToDto(PackageVersion v) => new(
        Id: v.Id,
        PackageId: v.PackageId,
        VersionNumber: v.VersionNumber,
        MonthlyPrice: v.MonthlyPrice,
        AnnualPrice: v.AnnualPrice,
        TrialDays: v.TrialDays,
        GraceDays: v.GraceDays,
        IsPublished: v.IsPublished,
        PublishedAtUtc: v.PublishedAtUtc,
        Limits: v.Limits.Select(l => new PackageLimitDto(l.Key.ToString(), l.Key.ToString(), (int)l.MaxValue)).ToList(),
        Features: v.Features.Select(f => new PackageFeatureDto(f.Key.ToString(), f.Key.ToString(), f.IsEnabled)).ToList()
    );
}
