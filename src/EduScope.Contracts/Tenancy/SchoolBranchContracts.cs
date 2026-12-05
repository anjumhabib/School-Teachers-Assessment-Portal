namespace EduScope.Contracts.Tenancy;

public record SchoolDto(
    Guid Id,
    Guid TenantId,
    string Name,
    string Code,
    string? LogoUrl,
    bool IsActive,
    int BranchCount,
    IReadOnlyList<BranchDto> Branches,
    string ApprovalMode = "SingleTier",
    string ObservationReleaseMode = "AutoOnApproval"
);

public record UpdateSchoolApprovalPolicyRequest(
    string ApprovalMode
);

public record UpdateSchoolReleasePolicyRequest(
    string ObservationReleaseMode
);

public record CreateSchoolRequest(
    Guid TenantId,
    string Name,
    string Code,
    string? LogoUrl
);

public record UpdateSchoolRequest(
    string Name,
    string? LogoUrl,
    bool IsActive
);

public record BranchDto(
    Guid Id,
    Guid TenantId,
    Guid SchoolId,
    string SchoolName,
    string Name,
    string Code,
    string? Address,
    string? City,
    string? Phone,
    string? Email,
    string TimeZoneId,
    bool IsActive,
    int StudentCount,
    int StaffCount
);

public record CreateBranchRequest(
    Guid TenantId,
    Guid SchoolId,
    string Name,
    string Code,
    string? Address,
    string? City,
    string? Phone,
    string? Email,
    string? TimeZoneId
);

public record UpdateBranchRequest(
    string Name,
    string? Address,
    string? City,
    string? Phone,
    string? Email,
    string TimeZoneId,
    bool IsActive
);
