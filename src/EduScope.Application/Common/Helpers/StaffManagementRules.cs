using System.Net.Mail;
using System.Text.Json;
using System.Text.RegularExpressions;
using EduScope.Domain.Enums;

namespace EduScope.Application.Common.Helpers;

public static partial class StaffManagementRules
{
    public static readonly IReadOnlySet<string> StaffManagerRoles = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        nameof(SystemRole.PlatformAdmin),
        nameof(SystemRole.Owner),
        nameof(SystemRole.Principal),
        nameof(SystemRole.AcademicHead),
        nameof(SystemRole.BranchManager),
        nameof(SystemRole.SchoolAdmin)
    };

    public static readonly IReadOnlySet<SystemRole> TenantAdminRoles = new HashSet<SystemRole>
    {
        SystemRole.Owner,
        SystemRole.Principal,
        SystemRole.SchoolAdmin
    };

    public static readonly IReadOnlySet<SystemRole> PrincipalOrOwnerRoles = new HashSet<SystemRole>
    {
        SystemRole.Owner,
        SystemRole.Principal
    };

    private static readonly IReadOnlySet<string> SensitiveAuditKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "password",
        "newPassword",
        "currentPassword",
        "passwordHash",
        "token",
        "resetToken",
        "securityStamp",
        "secret"
    };

    [GeneratedRegex(@"^[0-9+\-\s().]{6,25}$", RegexOptions.Compiled)]
    private static partial Regex PhoneRegex();

    public static bool IsAuthorizedStaffManager(IEnumerable<string>? actorRoles)
    {
        if (actorRoles == null) return false;
        return actorRoles.Any(r => StaffManagerRoles.Contains(r));
    }

    public static IReadOnlyList<SystemRole> GetAssignableRoles(IEnumerable<string>? actorRoles)
    {
        if (actorRoles == null) return Array.Empty<SystemRole>();
        var roleSet = new HashSet<string>(actorRoles, StringComparer.OrdinalIgnoreCase);

        if (roleSet.Contains(nameof(SystemRole.PlatformAdmin)))
        {
            return Enum.GetValues<SystemRole>();
        }

        if (roleSet.Contains(nameof(SystemRole.Owner)))
        {
            return Enum.GetValues<SystemRole>()
                .Where(r => r != SystemRole.PlatformAdmin)
                .ToArray();
        }

        if (roleSet.Contains(nameof(SystemRole.Principal)) ||
            roleSet.Contains(nameof(SystemRole.AcademicHead)) ||
            roleSet.Contains(nameof(SystemRole.SchoolAdmin)))
        {
            return new[]
            {
                SystemRole.Principal,
                SystemRole.AcademicHead,
                SystemRole.BranchManager,
                SystemRole.SeniorCoordinator,
                SystemRole.Coordinator,
                SystemRole.HOD,
                SystemRole.Teacher,
                SystemRole.SchoolAdmin,
                SystemRole.ManagementViewer
            };
        }

        if (roleSet.Contains(nameof(SystemRole.BranchManager)))
        {
            return new[]
            {
                SystemRole.BranchManager,
                SystemRole.SeniorCoordinator,
                SystemRole.Coordinator,
                SystemRole.HOD,
                SystemRole.Teacher,
                SystemRole.ManagementViewer
            };
        }

        return Array.Empty<SystemRole>();
    }

    public static IReadOnlyList<string> ValidateProfileFields(string? fullName, string? email, string? phoneNumber, bool requireEmail)
    {
        var errors = new List<string>();

        var trimmedName = fullName?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(trimmedName))
        {
            errors.Add("Full name is required.");
        }
        else if (trimmedName.Length < 2 || trimmedName.Length > 150)
        {
            errors.Add("Full name must be between 2 and 150 characters.");
        }

        var trimmedEmail = email?.Trim();
        if (requireEmail && string.IsNullOrWhiteSpace(trimmedEmail))
        {
            errors.Add("Email address is required.");
        }
        else if (!string.IsNullOrWhiteSpace(trimmedEmail))
        {
            if (trimmedEmail.Length > 256 || !IsValidEmail(trimmedEmail))
            {
                errors.Add("Please enter a valid email address.");
            }
        }

        var trimmedPhone = phoneNumber?.Trim();
        if (!string.IsNullOrWhiteSpace(trimmedPhone) && !PhoneRegex().IsMatch(trimmedPhone))
        {
            errors.Add("Phone number must be 6 to 25 characters and contain only digits, spaces, +, -, or parentheses.");
        }

        return errors;
    }

    public static bool IsValidEmail(string email)
    {
        if (string.IsNullOrWhiteSpace(email) || email.Contains(' '))
            return false;

        try
        {
            var addr = new MailAddress(email);
            return string.Equals(addr.Address, email, StringComparison.OrdinalIgnoreCase) && email.Contains('.');
        }
        catch
        {
            return false;
        }
    }

    public static SystemRole ParseValidRole(string? roleStr)
    {
        if (string.IsNullOrWhiteSpace(roleStr) || !Enum.TryParse<SystemRole>(roleStr.Trim(), true, out var parsed) || !Enum.IsDefined(parsed))
        {
            throw new InvalidOperationException($"Invalid account role '{roleStr}'.");
        }

        return parsed;
    }

    public static void ValidateRoleAssignment(
        Guid actorUserId,
        IReadOnlyCollection<string> actorRoles,
        Guid targetUserId,
        SystemRole currentTargetRole,
        SystemRole requestedRole,
        bool targetIsPlatformAdmin)
    {
        if (!IsAuthorizedStaffManager(actorRoles))
        {
            throw new UnauthorizedAccessException("You are not authorized to manage staff roles.");
        }

        var actorIsPlatformAdmin = actorRoles.Contains(nameof(SystemRole.PlatformAdmin), StringComparer.OrdinalIgnoreCase);
        var actorIsOwner = actorRoles.Contains(nameof(SystemRole.Owner), StringComparer.OrdinalIgnoreCase);

        if ((targetIsPlatformAdmin || currentTargetRole == SystemRole.PlatformAdmin || requestedRole == SystemRole.PlatformAdmin) && !actorIsPlatformAdmin)
        {
            throw new UnauthorizedAccessException("Only a Platform Administrator can assign or modify PlatformAdmin accounts.");
        }

        if ((currentTargetRole == SystemRole.Owner || requestedRole == SystemRole.Owner) && !actorIsPlatformAdmin && !actorIsOwner)
        {
            throw new UnauthorizedAccessException("Only an Organization Owner or Platform Administrator can assign or modify Owner accounts.");
        }

        if (actorUserId == targetUserId && currentTargetRole != requestedRole)
        {
            throw new UnauthorizedAccessException("You cannot change your own account role.");
        }

        var assignable = GetAssignableRoles(actorRoles);
        if (!assignable.Contains(requestedRole))
        {
            throw new UnauthorizedAccessException($"Your role is not permitted to assign the '{requestedRole}' account role.");
        }
    }

    public static void ValidateAccountStatusChange(
        Guid actorUserId,
        IReadOnlyCollection<string> actorRoles,
        Guid targetUserId,
        SystemRole targetRole,
        bool targetIsPlatformAdmin,
        bool targetIsCurrentlyActive,
        bool newIsActive,
        int otherActiveTenantAdminsCount,
        int otherActivePrincipalsOrOwnersCount)
    {
        if (!IsAuthorizedStaffManager(actorRoles))
        {
            throw new UnauthorizedAccessException("You are not authorized to change staff account status.");
        }

        var actorIsPlatformAdmin = actorRoles.Contains(nameof(SystemRole.PlatformAdmin), StringComparer.OrdinalIgnoreCase);
        var actorIsOwner = actorRoles.Contains(nameof(SystemRole.Owner), StringComparer.OrdinalIgnoreCase);

        if ((targetIsPlatformAdmin || targetRole == SystemRole.PlatformAdmin) && !actorIsPlatformAdmin)
        {
            throw new UnauthorizedAccessException("Only a Platform Administrator can change the status of a PlatformAdmin account.");
        }

        if (targetRole == SystemRole.Owner && !actorIsPlatformAdmin && !actorIsOwner)
        {
            throw new UnauthorizedAccessException("Only an Organization Owner or Platform Administrator can change the status of an Owner account.");
        }

        if (actorUserId == targetUserId && !newIsActive)
        {
            throw new InvalidOperationException("You cannot deactivate your own account while signed in.");
        }

        if (targetIsCurrentlyActive && !newIsActive)
        {
            if (TenantAdminRoles.Contains(targetRole) && otherActiveTenantAdminsCount <= 0)
            {
                throw new InvalidOperationException("Cannot deactivate the last active administrator in this organization.");
            }

            if (PrincipalOrOwnerRoles.Contains(targetRole) && otherActivePrincipalsOrOwnersCount <= 0)
            {
                throw new InvalidOperationException("Cannot deactivate the last active Principal or Owner in this organization.");
            }
        }
    }

    public static void ValidatePasswordResetEligibility(
        IReadOnlyCollection<string> actorRoles,
        SystemRole targetRole,
        bool targetIsPlatformAdmin,
        bool targetIsActive)
    {
        if (!IsAuthorizedStaffManager(actorRoles))
        {
            throw new UnauthorizedAccessException("You are not authorized to reset staff passwords.");
        }

        var actorIsPlatformAdmin = actorRoles.Contains(nameof(SystemRole.PlatformAdmin), StringComparer.OrdinalIgnoreCase);
        var actorIsOwner = actorRoles.Contains(nameof(SystemRole.Owner), StringComparer.OrdinalIgnoreCase);

        if ((targetIsPlatformAdmin || targetRole == SystemRole.PlatformAdmin) && !actorIsPlatformAdmin)
        {
            throw new UnauthorizedAccessException("Only a Platform Administrator can reset a PlatformAdmin password.");
        }

        if (targetRole == SystemRole.Owner && !actorIsPlatformAdmin && !actorIsOwner)
        {
            throw new UnauthorizedAccessException("Only an Organization Owner or Platform Administrator can reset an Owner password.");
        }

        if (!targetIsActive)
        {
            throw new InvalidOperationException("Cannot issue a password reset for an inactive account. Reactivate the account first.");
        }
    }

    public static string SerializeRedactedAuditValues(IDictionary<string, object?> values)
    {
        var sanitized = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        foreach (var kvp in values)
        {
            if (SensitiveAuditKeys.Contains(kvp.Key))
            {
                sanitized[kvp.Key] = "[REDACTED]";
            }
            else
            {
                sanitized[kvp.Key] = kvp.Value;
            }
        }

        return JsonSerializer.Serialize(sanitized);
    }
}
