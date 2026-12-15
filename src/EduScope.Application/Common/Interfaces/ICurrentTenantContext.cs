using EduScope.Domain.Enums;

namespace EduScope.Application.Common.Interfaces;

public interface ICurrentTenantContext
{
    Guid TenantId { get; }
    Guid? SchoolId { get; }
    Guid? ActiveBranchId { get; }
    Guid? UserId { get; }
    string? UserEmail { get; }
    Guid? SupportSessionId { get; }
    bool IsPlatformAdmin { get; }
    bool IsAuthenticated { get; }

    bool HasRole(SystemRole role);
    void SetExplicitContext(Guid tenantId, Guid? schoolId, Guid? branchId);
}
