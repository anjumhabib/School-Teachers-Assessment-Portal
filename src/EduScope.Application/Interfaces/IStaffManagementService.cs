using EduScope.Contracts.Staff;

namespace EduScope.Application.Interfaces;

public interface IStaffManagementService
{
    Task<IReadOnlyList<StaffDto>> GetStaffListAsync(Guid? branchId = null, string? role = null, CancellationToken cancellationToken = default);
    Task<StaffDto?> GetStaffByIdAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<StaffDto> CreateStaffAsync(CreateStaffRequest request, CancellationToken cancellationToken = default);
    Task<StaffDto> UpdateStaffAsync(Guid userId, UpdateStaffRequest request, CancellationToken cancellationToken = default);
    Task<StaffDto> ActivateStaffAsync(Guid userId, StaffStatusChangeRequest? request = null, CancellationToken cancellationToken = default);
    Task<StaffDto> DeactivateStaffAsync(Guid userId, StaffStatusChangeRequest? request = null, CancellationToken cancellationToken = default);
    Task<AdminPasswordResetLinkResponse> RequestPasswordResetAsync(Guid userId, CancellationToken cancellationToken = default);
    Task AdminResetPasswordAsync(Guid userId, AdminSetPasswordRequest request, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<UserScopeGrantDto>> GetScopeGrantsAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<UserScopeGrantDto> CreateScopeGrantAsync(CreateScopeGrantRequest request, CancellationToken cancellationToken = default);
    Task<bool> RevokeScopeGrantAsync(Guid grantId, CancellationToken cancellationToken = default);
}
