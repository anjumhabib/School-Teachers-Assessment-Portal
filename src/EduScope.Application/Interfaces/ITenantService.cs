using EduScope.Contracts.Tenancy;

namespace EduScope.Application.Interfaces;

public interface ITenantService
{
    Task<IReadOnlyList<OrganizationDto>> GetOrganizationsAsync(CancellationToken cancellationToken = default);
    Task<OrganizationDetailDto?> GetOrganizationByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<OrganizationDto> CreateOrganizationAsync(CreateOrganizationRequest request, CancellationToken cancellationToken = default);
    Task<OrganizationDto?> UpdateOrganizationAsync(Guid id, UpdateOrganizationRequest request, CancellationToken cancellationToken = default);
    Task<bool> UpdateTenantStatusAsync(Guid id, UpdateTenantStatusRequest request, CancellationToken cancellationToken = default);
}
