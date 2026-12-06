namespace EduScope.Contracts.Staff;

public class StaffDto
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public bool IsActive { get; set; }
    public string Role { get; set; } = string.Empty;
    public List<string> ActiveScopeRoles { get; set; } = new();
    public List<string> AssignedBranches { get; set; } = new();
    public int ActiveScopesCount { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

public class CreateStaffRequest
{
    public string Email { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public string Role { get; set; } = "Teacher";
    public Guid? SchoolId { get; set; }
    public Guid? BranchId { get; set; }
    public string Password { get; set; } = "Password123!";
}

public class UpdateStaffRequest
{
    public string FullName { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public string Role { get; set; } = string.Empty;
    public bool IsActive { get; set; }
}

public class UserScopeGrantDto
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid TenantId { get; set; }
    public Guid SchoolId { get; set; }
    public string SchoolName { get; set; } = string.Empty;
    public Guid BranchId { get; set; }
    public string BranchName { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public string? ScopedGrade { get; set; }
    public string? ScopedSection { get; set; }
    public string? ScopedSubject { get; set; }
    public DateTime? EffectiveFromUtc { get; set; }
    public DateTime? EffectiveToUtc { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

public class CreateScopeGrantRequest
{
    public Guid UserId { get; set; }
    public Guid SchoolId { get; set; }
    public Guid BranchId { get; set; }
    public string Role { get; set; } = "Coordinator";
    public string? ScopedGrade { get; set; }
    public string? ScopedSection { get; set; }
    public string? ScopedSubject { get; set; }
    public DateTime? EffectiveFromUtc { get; set; }
    public DateTime? EffectiveToUtc { get; set; }
}

public class CoordinatorScopeSummaryDto
{
    public Guid UserId { get; set; }
    public string CoordinatorName { get; set; } = string.Empty;
    public bool IsSuperCoordinator { get; set; } // If has branch-wide access
    public List<Guid> AuthorizedBranchIds { get; set; } = new();
    public List<string> AuthorizedGrades { get; set; } = new();
    public List<string> AuthorizedSections { get; set; } = new();
    public List<string> AuthorizedSubjects { get; set; } = new();
    public List<UserScopeGrantDto> ActiveGrants { get; set; } = new();
}
