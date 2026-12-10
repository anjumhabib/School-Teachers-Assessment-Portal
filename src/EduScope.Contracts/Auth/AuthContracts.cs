namespace EduScope.Contracts.Auth;

public record LoginRequest(string Email, string Password);

public record LoginResponse(
    string Token,
    string RefreshToken,
    DateTime ExpiresAtUtc,
    UserProfileDto User
);

public record UserProfileDto(
    Guid Id,
    string Email,
    string FullName,
    string Role,
    Guid? TenantId,
    string? TenantName,
    Guid? SchoolId,
    string? SchoolName,
    Guid? BranchId,
    string? BranchName,
    bool IsPlatformAdmin,
    IReadOnlyList<string> Permissions
);

public record CompletePasswordResetRequest(Guid UserId, string Token, string NewPassword);
