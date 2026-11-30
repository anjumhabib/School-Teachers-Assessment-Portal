using System.Security.Claims;

namespace EduScope.Web.Services;

public class LandingPageService : ILandingPageService
{
    // Role precedence order for multi-role accounts
    private static readonly string[] RolePrecedence =
    {
        "PlatformAdmin",
        "Owner",
        "Principal",
        "VicePrincipal",
        "AcademicHead",
        "SeniorCoordinator",
        "Coordinator",
        "HOD",
        "SchoolAdmin",
        "Teacher",
        "ManagementViewer"
    };

    public string GetLandingPage(ClaimsPrincipal? user)
    {
        if (user == null || !user.Identity?.IsAuthenticated == true)
        {
            return "/dashboard";
        }

        // Check platform admin claim or role
        if (user.IsInRole("PlatformAdmin") || user.FindFirst("is_platform_admin")?.Value == "True")
        {
            return "/platform";
        }

        // Find primary role based on defined deterministic precedence
        foreach (var role in RolePrecedence)
        {
            if (user.IsInRole(role))
            {
                return MapRoleToLandingPage(role);
            }
        }

        // Check generic role claim if not matched above
        var roleClaim = user.FindFirst(ClaimTypes.Role)?.Value;
        if (!string.IsNullOrEmpty(roleClaim))
        {
            return MapRoleToLandingPage(roleClaim);
        }

        return "/dashboard";
    }

    public bool IsAuthorizedForUrl(ClaimsPrincipal? user, string url)
    {
        if (string.IsNullOrWhiteSpace(url)) return false;

        var cleanPath = url.Split('?')[0].Trim().ToLowerInvariant();

        // Publicly accessible paths
        if (cleanPath.StartsWith("/auth/")) return true;

        if (user == null || !user.Identity?.IsAuthenticated == true) return false;

        var isPlatformAdmin = user.IsInRole("PlatformAdmin") || user.FindFirst("is_platform_admin")?.Value == "True";
        var isOwner = user.IsInRole("Owner");

        if (cleanPath == "/tenants" || cleanPath.StartsWith("/tenants") || cleanPath == "/platform/tenants")
        {
            return isPlatformAdmin || isOwner || user.IsInRole("Principal");
        }

        // Platform-specific routes
        if (cleanPath.StartsWith("/platform/packages"))
        {
            return isPlatformAdmin;
        }

        if (cleanPath == "/platform" || cleanPath.StartsWith("/platform/"))
        {
            if (cleanPath.StartsWith("/platform/organizations") || cleanPath.StartsWith("/platform/subscriptions"))
            {
                return isPlatformAdmin || isOwner;
            }
            return isPlatformAdmin;
        }

        if (cleanPath.StartsWith("/organization/"))
        {
            return isOwner || isPlatformAdmin;
        }

        // Assignments & recurrence management
        if (cleanPath.StartsWith("/assignments"))
        {
            return isPlatformAdmin || isOwner ||
                   user.IsInRole("Principal") || user.IsInRole("VicePrincipal") ||
                   user.IsInRole("AcademicHead") || user.IsInRole("SeniorCoordinator") ||
                   user.IsInRole("SchoolAdmin");
        }

        // Reviews & approvals
        if (cleanPath.StartsWith("/reviews"))
        {
            return isPlatformAdmin || isOwner ||
                   user.IsInRole("Principal") || user.IsInRole("VicePrincipal") ||
                   user.IsInRole("AcademicHead") || user.IsInRole("SeniorCoordinator") ||
                   user.IsInRole("HOD") || user.IsInRole("HeadOfDepartment") ||
                   user.IsInRole("SchoolAdmin");
        }

        // Task execution & calendar planner
        if (cleanPath.StartsWith("/tasks") || cleanPath.StartsWith("/calendar"))
        {
            return isPlatformAdmin || isOwner ||
                   user.IsInRole("Coordinator") || user.IsInRole("SeniorCoordinator") ||
                   user.IsInRole("Principal") || user.IsInRole("VicePrincipal") ||
                   user.IsInRole("AcademicHead") || user.IsInRole("HOD") ||
                   user.IsInRole("SchoolAdmin");
        }

        // Evaluations & observations list
        if (cleanPath.StartsWith("/assessments"))
        {
            return isPlatformAdmin || isOwner ||
                   user.IsInRole("Coordinator") || user.IsInRole("SeniorCoordinator") ||
                   user.IsInRole("Principal") || user.IsInRole("VicePrincipal") ||
                   user.IsInRole("AcademicHead") || user.IsInRole("HOD") ||
                   user.IsInRole("SchoolAdmin");
        }

        // Teacher forms: Teacher, Coordinator, SeniorCoordinator, Principal
        if (cleanPath.StartsWith("/teacher-forms") || cleanPath.StartsWith("/observations"))
        {
            return user.IsInRole("Teacher") || user.IsInRole("Principal") || user.IsInRole("Coordinator") || user.IsInRole("SeniorCoordinator");
        }

        // Academic setup & directory: Principal, SchoolAdmin, Owner
        if (cleanPath.StartsWith("/academic") || cleanPath.StartsWith("/students") || cleanPath.StartsWith("/staff") || cleanPath.StartsWith("/templates"))
        {
            return user.IsInRole("Principal") || user.IsInRole("SchoolAdmin") || user.IsInRole("Owner");
        }

        // General workspace pages are permitted for authenticated tenant users
        return true;
    }

    private static string MapRoleToLandingPage(string role)
    {
        return role switch
        {
            "PlatformAdmin" => "/platform",
            "Owner" => "/organization/dashboard",
            "Principal" => "/dashboard",
            "VicePrincipal" => "/dashboard",
            "AcademicHead" => "/dashboard",
            "SeniorCoordinator" => "/dashboard",
            "Coordinator" => "/tasks",
            "Teacher" => "/teacher-forms",
            "HOD" => "/dashboard",
            "SchoolAdmin" => "/academic",
            "ManagementViewer" => "/analytics",
            _ => "/dashboard"
        };
    }
}
