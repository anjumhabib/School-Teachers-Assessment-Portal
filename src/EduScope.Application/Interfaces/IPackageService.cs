using EduScope.Contracts.Packages;

namespace EduScope.Application.Interfaces;

public interface IPackageService
{
    Task<IReadOnlyList<PackageDto>> GetPackagesAsync(bool includeInactive = false, CancellationToken cancellationToken = default);
    Task<PackageDto?> GetPackageByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<PackageDto> CreatePackageAsync(CreatePackageRequest request, CancellationToken cancellationToken = default);
    Task<PackageVersionDto> CreatePackageVersionAsync(Guid packageId, CreatePackageVersionRequest request, CancellationToken cancellationToken = default);
    Task<bool> PublishPackageVersionAsync(Guid packageId, Guid versionId, CancellationToken cancellationToken = default);
}
