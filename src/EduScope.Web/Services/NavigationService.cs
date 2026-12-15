using System.Security.Claims;

namespace EduScope.Web.Services;

public class NavigationService : INavigationService
{
    public IReadOnlyList<NavigationSection> GetNavigationSections(ClaimsPrincipal? user, string activePageKey)
    {
        if (user == null || !user.Identity?.IsAuthenticated == true)
        {
            return Array.Empty<NavigationSection>();
        }

        var isPlatformAdmin = user.IsInRole("PlatformAdmin") || user.FindFirst("is_platform_admin")?.Value == "True";
        var isOwner = user.IsInRole("Owner");
        var isPrincipal = user.IsInRole("Principal") || user.IsInRole("VicePrincipal") || user.IsInRole("AcademicHead");
        var isSeniorCoordinator = user.IsInRole("SeniorCoordinator");
        var isCoordinator = user.IsInRole("Coordinator");
        var isHod = user.IsInRole("HOD") || user.IsInRole("HeadOfDepartment");
        var isTeacher = user.IsInRole("Teacher");
        var isSchoolAdmin = user.IsInRole("SchoolAdmin");
        var isManagementViewer = user.IsInRole("ManagementViewer");

        var sections = new List<NavigationSection>();

        // 1. PlatformAdmin Navigation
        if (isPlatformAdmin)
        {
            var platformOps = new List<NavigationItem>
            {
                Item("Platform Overview", "/platform", "▦", "platform", activePageKey),
                Item("School Tenants", "/platform/organizations", "⌂", "tenants", activePageKey),
                Item("Review Oversight", "/reviews", "✓", "reviews", activePageKey),
                Item("SaaS Packages", "/platform/packages", "🏷", "packages", activePageKey),
                Item("Subscriptions", "/platform/subscriptions", "💳", "subscriptions", activePageKey)
            };

            bool hasSupportSchoolContext =
                (Guid.TryParse(user.FindFirst("school_id")?.Value, out var supportSchoolId) &&
                 supportSchoolId != Guid.Empty) ||
                (Guid.TryParse(user.FindFirst("tenant_id")?.Value, out var supportTenantId) &&
                 supportTenantId != Guid.Empty);
            if (hasSupportSchoolContext)
            {
                platformOps.Add(Item("Corrective Actions", "/corrective-actions", "⚑", "actions", activePageKey));
                platformOps.Add(Item("School Analytics", "/analytics", "▥", "insights", activePageKey));
                platformOps.Add(Item("Reports & Documents", "/reports", "▧", "reports", activePageKey));
            }

            sections.Add(new NavigationSection("Platform Administration", platformOps));

            sections.Add(new NavigationSection("Administration", new List<NavigationItem>
            {
                Item("Audit History", "/audit", "↻", "audit", activePageKey),
                Item("Settings", "/settings", "⚙", "settings", activePageKey)
            }, IsCollapsible: true, IsCollapsed: false));

            return DeduplicateSections(sections);
        }

        // 2. Organization Owner Navigation
        if (isOwner)
        {
            sections.Add(new NavigationSection("Daily Operations", new List<NavigationItem>
            {
                Item("Org Dashboard", "/organization/dashboard", "▦", "org-dashboard", activePageKey),
                Item("Schools & Campuses", "/platform/organizations", "⌂", "tenants", activePageKey),
                Item("Review Oversight", "/reviews", "✓", "reviews", activePageKey),
                Item("Observations", "/observations", "◈", "observations", activePageKey),
                Item("Corrective Actions", "/corrective-actions", "⚑", "actions", activePageKey),
                Item("Analytics", "/analytics", "▥", "insights", activePageKey),
                Item("Reports & Documents", "/reports", "▧", "reports", activePageKey),
                Item("Subscription & Plan", "/platform/subscriptions", "💳", "subscriptions", activePageKey)
            }));

            sections.Add(new NavigationSection("Administration & Setup", new List<NavigationItem>
            {
                Item("Settings", "/settings", "⚙", "settings", activePageKey),
                Item("Audit History", "/audit", "↻", "audit", activePageKey)
            }, IsCollapsible: true, IsCollapsed: true));

            return DeduplicateSections(sections);
        }

        // 3. Principal / Academic Head Navigation
        if (isPrincipal)
        {
            // Daily Operations: Core high-priority workflows
            sections.Add(new NavigationSection("Daily Operations", new List<NavigationItem>
            {
                Item("Dashboard", "/dashboard", "▦", "overview", activePageKey),
                Item("Assign Assessments", "/assignments", "⇄", "assignments", activePageKey),
                Item("Pending Reviews", "/reviews", "✓", "reviews", activePageKey),
                Item("Observations", "/observations", "◈", "observations", activePageKey),
                Item("Corrective Actions", "/corrective-actions", "⚑", "actions", activePageKey),
                Item("Analytics", "/analytics", "▥", "insights", activePageKey),
                Item("Reports & Documents", "/reports", "▧", "reports", activePageKey),
                Item("My Tasks", "/tasks", "☑", "tasks", activePageKey),
                Item("Planner", "/calendar", "▤", "calendar", activePageKey)
            }));

            // Collapsible Administration & Setup: Less frequently used configuration
            sections.Add(new NavigationSection("Administration & Setup", new List<NavigationItem>
            {
                Item("Academic Setup", "/academic", "▥", "academic", activePageKey),
                Item("Students & Enrollments", "/students", "🎓", "students", activePageKey),
                Item("People & Access", "/staff", "♙", "directory", activePageKey),
                Item("Assessment Builder", "/templates", "◫", "templates", activePageKey),
                Item("Teacher Forms", "/teacher-forms", "▣", "teacherForms", activePageKey),
                Item("Settings", "/settings", "⚙", "settings", activePageKey),
                Item("Audit History", "/audit", "↻", "audit", activePageKey)
            }, IsCollapsible: true, IsCollapsed: true));

            return DeduplicateSections(sections);
        }

        // 4. Senior Coordinator Navigation
        if (isSeniorCoordinator)
        {
            sections.Add(new NavigationSection("Daily Operations", new List<NavigationItem>
            {
                Item("Overview", "/dashboard", "▦", "overview", activePageKey),
                Item("My Tasks", "/tasks", "☑", "tasks", activePageKey),
                Item("Assign Assessments", "/assignments", "⇄", "assignments", activePageKey),
                Item("Pending Reviews", "/reviews", "✓", "reviews", activePageKey),
                Item("Observations", "/observations", "◈", "observations", activePageKey),
                Item("Corrective Actions", "/corrective-actions", "⚑", "actions", activePageKey),
                Item("Planner", "/calendar", "▤", "calendar", activePageKey),
                Item("Analytics", "/analytics", "▥", "insights", activePageKey),
                Item("Reports & Documents", "/reports", "▧", "reports", activePageKey)
            }));

            sections.Add(new NavigationSection("Administration & Setup", new List<NavigationItem>
            {
                Item("Teacher Forms", "/teacher-forms", "▣", "teacherForms", activePageKey),
                Item("Notifications", "/notifications", "♧", "notifications", activePageKey)
            }, IsCollapsible: true, IsCollapsed: true));

            return DeduplicateSections(sections);
        }

        // 5. Coordinator Navigation
        if (isCoordinator)
        {
            sections.Add(new NavigationSection("Daily Operations", new List<NavigationItem>
            {
                Item("Dashboard", "/dashboard", "▦", "overview", activePageKey),
                Item("My Tasks", "/tasks", "☑", "tasks", activePageKey),
                Item("My Improvement Actions", "/corrective-actions", "⚑", "actions", activePageKey),
                Item("Schedule / Planner", "/calendar", "▤", "calendar", activePageKey),
                Item("Completed Assessments", "/assessments", "📝", "assessments", activePageKey),
                Item("My Progress", "/analytics", "▥", "insights", activePageKey),
                Item("Reports & Documents", "/reports", "▧", "reports", activePageKey)
            }));

            sections.Add(new NavigationSection("Forms & Actions", new List<NavigationItem>
            {
                Item("Teacher Forms", "/teacher-forms", "▣", "teacherForms", activePageKey),
                Item("Notifications", "/notifications", "♧", "notifications", activePageKey)
            }, IsCollapsible: true, IsCollapsed: true));

            return DeduplicateSections(sections);
        }

        // 5b. Head of Department (HOD) Navigation
        if (isHod)
        {
            sections.Add(new NavigationSection("Daily Operations", new List<NavigationItem>
            {
                Item("Overview", "/dashboard", "▦", "overview", activePageKey),
                Item("My Tasks", "/tasks", "☑", "tasks", activePageKey),
                Item("Pending Reviews", "/reviews", "✓", "reviews", activePageKey),
                Item("Observations", "/observations", "◈", "observations", activePageKey),
                Item("Corrective Actions", "/corrective-actions", "⚑", "actions", activePageKey),
                Item("Planner", "/calendar", "▤", "calendar", activePageKey),
                Item("Analytics", "/analytics", "▥", "insights", activePageKey),
                Item("Reports & Documents", "/reports", "▧", "reports", activePageKey)
            }));

            sections.Add(new NavigationSection("Forms & Actions", new List<NavigationItem>
            {
                Item("Teacher Forms", "/teacher-forms", "▣", "teacherForms", activePageKey),
                Item("Notifications", "/notifications", "♧", "notifications", activePageKey)
            }, IsCollapsible: true, IsCollapsed: true));

            return DeduplicateSections(sections);
        }

        // 6. Teacher Navigation
        if (isTeacher)
        {
            sections.Add(new NavigationSection("Daily Operations", new List<NavigationItem>
            {
                Item("My Dashboard", "/analytics", "▦", "insights", activePageKey),
                Item("My Assigned Forms", "/teacher-forms", "▣", "teacherForms", activePageKey),
                Item("My Observations", "/observations", "◈", "observations", activePageKey),
                Item("My Improvement Actions", "/corrective-actions", "⚑", "actions", activePageKey)
            }));

            sections.Add(new NavigationSection("Intelligence", new List<NavigationItem>
            {
                Item("Notifications", "/notifications", "♧", "notifications", activePageKey)
            }));

            return DeduplicateSections(sections);
        }

        // 7. School Admin Navigation
        if (isSchoolAdmin)
        {
            sections.Add(new NavigationSection("Daily Operations", new List<NavigationItem>
            {
                Item("Overview", "/dashboard", "▦", "overview", activePageKey),
                Item("Review Oversight", "/reviews", "✓", "reviews", activePageKey),
                Item("Observations", "/observations", "◈", "observations", activePageKey),
                Item("Corrective Actions", "/corrective-actions", "⚑", "actions", activePageKey),
                Item("Teacher Forms", "/teacher-forms", "▣", "teacherForms", activePageKey),
                Item("Analytics", "/analytics", "▥", "insights", activePageKey),
                Item("Reports & Documents", "/reports", "▧", "reports", activePageKey)
            }));

            sections.Add(new NavigationSection("Administration & Setup", new List<NavigationItem>
            {
                Item("Academic Setup", "/academic", "▥", "academic", activePageKey),
                Item("Students & Enrollments", "/students", "🎓", "students", activePageKey),
                Item("People & Access", "/staff", "♙", "directory", activePageKey),
                Item("Settings", "/settings", "⚙", "settings", activePageKey),
                Item("Audit History", "/audit", "↻", "audit", activePageKey)
            }, IsCollapsible: true, IsCollapsed: false));

            return sections;
        }

        // 8. Management Viewer Navigation
        if (isManagementViewer)
        {
            sections.Add(new NavigationSection("Intelligence", new List<NavigationItem>
            {
                Item("Overview", "/dashboard", "▦", "overview", activePageKey),
                Item("Analytics", "/analytics", "▥", "insights", activePageKey),
                Item("Reports & Documents", "/reports", "▧", "reports", activePageKey)
            }));

            return sections;
        }

        // Fallback default: Overview & Tasks
        sections.Add(new NavigationSection("Workspace", new List<NavigationItem>
        {
            Item("Overview", "/dashboard", "▦", "overview", activePageKey),
            Item("My Tasks", "/tasks", "☑", "tasks", activePageKey)
        }));

        return sections;
    }

    public IReadOnlyList<NavigationItem> GetBottomNavigation(ClaimsPrincipal? user, string activePageKey)
    {
        if (user == null || !user.Identity?.IsAuthenticated == true)
        {
            return Array.Empty<NavigationItem>();
        }

        if (user.IsInRole("PlatformAdmin") || user.FindFirst("is_platform_admin")?.Value == "True")
        {
            return new List<NavigationItem>
            {
                Item("Platform", "/platform", "▦", "platform", activePageKey),
                Item("Tenants", "/platform/organizations", "⌂", "tenants", activePageKey),
                Item("Reviews", "/reviews", "✓", "reviews", activePageKey),
                Item("Subs", "/platform/subscriptions", "💳", "subscriptions", activePageKey)
            };
        }

        if (user.IsInRole("Owner"))
        {
            return new List<NavigationItem>
            {
                Item("Dashboard", "/organization/dashboard", "▦", "org-dashboard", activePageKey),
                Item("Schools", "/platform/organizations", "⌂", "tenants", activePageKey),
                Item("Reviews", "/reviews", "✓", "reviews", activePageKey),
                Item("Reports", "/reports", "▧", "reports", activePageKey)
            };
        }

        if (user.IsInRole("Teacher"))
        {
            return new List<NavigationItem>
            {
                Item("Forms", "/teacher-forms", "▣", "teacherForms", activePageKey),
                Item("Observations", "/observations", "◈", "observations", activePageKey),
                Item("My Actions", "/corrective-actions", "⚑", "actions", activePageKey),
                Item("Alerts", "/notifications", "♧", "notifications", activePageKey)
            };
        }

        if (user.IsInRole("HOD") || user.IsInRole("HeadOfDepartment"))
        {
            return new List<NavigationItem>
            {
                Item("Overview", "/dashboard", "▦", "overview", activePageKey),
                Item("Tasks", "/tasks", "☑", "tasks", activePageKey),
                Item("Reviews", "/reviews", "✓", "reviews", activePageKey),
                Item("Alerts", "/notifications", "♧", "notifications", activePageKey)
            };
        }

        if (user.IsInRole("Coordinator"))
        {
            return new List<NavigationItem>
            {
                Item("Dashboard", "/dashboard", "▦", "overview", activePageKey),
                Item("Tasks", "/tasks", "☑", "tasks", activePageKey),
                Item("Planner", "/calendar", "▤", "calendar", activePageKey),
                Item("Assessments", "/assessments", "📝", "assessments", activePageKey)
            };
        }

        if (user.IsInRole("SchoolAdmin"))
        {
            return new List<NavigationItem>
            {
                Item("Overview", "/dashboard", "▦", "overview", activePageKey),
                Item("Reviews", "/reviews", "✓", "reviews", activePageKey),
                Item("Academic", "/academic", "▥", "academic", activePageKey),
                Item("Settings", "/settings", "⚙", "settings", activePageKey)
            };
        }

        if (user.IsInRole("ManagementViewer"))
        {
            return new List<NavigationItem>
            {
                Item("Overview", "/dashboard", "▦", "overview", activePageKey),
                Item("Analytics", "/analytics", "▥", "insights", activePageKey),
                Item("Reports", "/reports", "▧", "reports", activePageKey)
            };
        }

        // Default / Principal / SeniorCoordinator / AcademicHead
        return new List<NavigationItem>
        {
            Item("Overview", "/dashboard", "▦", "overview", activePageKey),
            Item("Assign", "/assignments", "⇄", "assignments", activePageKey),
            Item("Reviews", "/reviews", "✓", "reviews", activePageKey),
            Item("Tasks", "/tasks", "☑", "tasks", activePageKey)
        };
    }

    private static IReadOnlyList<NavigationSection> DeduplicateSections(List<NavigationSection> sections)
    {
        var seenUrls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<NavigationSection>(sections.Count);

        foreach (var section in sections)
        {
            var uniqueItems = new List<NavigationItem>();
            foreach (var item in section.Items)
            {
                var key = item.Url.Trim().ToLowerInvariant();
                if (seenUrls.Add(key))
                {
                    uniqueItems.Add(item);
                }
            }

            if (uniqueItems.Count > 0)
            {
                result.Add(section with { Items = uniqueItems });
            }
        }

        return result;
    }

    private static NavigationItem Item(string title, string url, string icon, string key, string activeKey)
    {
        var isActive = string.Equals(key, activeKey, StringComparison.OrdinalIgnoreCase);
        return new NavigationItem(title, url, icon, key, isActive);
    }
}
