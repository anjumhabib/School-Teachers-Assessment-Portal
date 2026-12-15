using EduScope.Contracts.Tenancy;

namespace EduScope.Application.Interfaces;

public interface ISchoolBranchService
{
    Task<IReadOnlyList<SchoolDto>> GetSchoolsAsync(Guid? tenantId = null, CancellationToken cancellationToken = default);
    Task<SchoolDto?> GetSchoolByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<SchoolDto> CreateSchoolAsync(CreateSchoolRequest request, CancellationToken cancellationToken = default);
    Task<SchoolDto?> UpdateSchoolAsync(Guid id, UpdateSchoolRequest request, CancellationToken cancellationToken = default);
    Task<SchoolDto?> UpdateSchoolApprovalPolicyAsync(Guid id, UpdateSchoolApprovalPolicyRequest request, CancellationToken cancellationToken = default);
    Task<SchoolDto?> UpdateSchoolReleasePolicyAsync(Guid id, UpdateSchoolReleasePolicyRequest request, CancellationToken cancellationToken = default);
    Task<SchoolSettingsDto?> GetSchoolSettingsAsync(Guid id, CancellationToken cancellationToken = default);
    Task<SchoolSettingsDto?> UpdateSchoolProfileAsync(Guid id, UpdateSchoolProfileRequest request, CancellationToken cancellationToken = default);
    Task<SchoolSettingsDto?> UpdateSchoolLogoAsync(Guid id, Guid fileId, CancellationToken cancellationToken = default);
    Task<SchoolSettingsDto?> RemoveSchoolLogoAsync(Guid id, CancellationToken cancellationToken = default);
    Task<SchoolSettingsDto?> UpdateSchoolDeadlinesPolicyAsync(Guid id, UpdateSchoolDeadlinesPolicyRequest request, CancellationToken cancellationToken = default);
    Task<SchoolSettingsDto?> UpdateSchoolNotificationPolicyAsync(Guid id, UpdateSchoolNotificationPolicyRequest request, CancellationToken cancellationToken = default);
    Task<bool> DeleteSchoolAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<BranchDto>> GetBranchesAsync(Guid? schoolId = null, Guid? tenantId = null, CancellationToken cancellationToken = default);
    Task<BranchDto?> GetBranchByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<BranchDto> CreateBranchAsync(CreateBranchRequest request, CancellationToken cancellationToken = default);
    Task<BranchDto?> UpdateBranchAsync(Guid id, UpdateBranchRequest request, CancellationToken cancellationToken = default);
    Task<bool> DeleteBranchAsync(Guid id, CancellationToken cancellationToken = default);
}
