using System.Security.Claims;

namespace EduScope.Web.Services;

public record NavigationItem(
    string Title,
    string Url,
    string Icon,
    string PageKey,
    bool IsActive = false
);

public record NavigationSection(
    string Title,
    IReadOnlyList<NavigationItem> Items,
    bool IsCollapsible = false,
    bool IsCollapsed = false
);

public interface INavigationService
{
    IReadOnlyList<NavigationSection> GetNavigationSections(ClaimsPrincipal? user, string activePageKey);
    IReadOnlyList<NavigationItem> GetBottomNavigation(ClaimsPrincipal? user, string activePageKey);
}
