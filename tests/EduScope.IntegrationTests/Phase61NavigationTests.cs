using System.Security.Claims;
using EduScope.Web.Services;
using Xunit;

namespace EduScope.IntegrationTests;

public class Phase61NavigationTests
{
    private static ClaimsPrincipal BuildUser(params string[] roles)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
            new(ClaimTypes.Email, "test@greenfield.edu.pk")
        };
        foreach (var r in roles)
        {
            claims.Add(new Claim(ClaimTypes.Role, r));
        }
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"));
    }

    [Theory]
    [InlineData("Principal")]
    [InlineData("AcademicHead")]
    [InlineData("SeniorCoordinator")]
    [InlineData("HOD")]
    public void AuthorizedReviewerRoles_SeePendingReviewsInSidebar(string role)
    {
        var nav = new NavigationService();
        var user = BuildUser(role);
        var sections = nav.GetNavigationSections(user, "reviews");
        var allItems = sections.SelectMany(s => s.Items).ToList();

        Assert.Contains(allItems, i => i.Url == "/reviews" && i.Title == "Pending Reviews");
    }

    [Theory]
    [InlineData("PlatformAdmin")]
    [InlineData("Owner")]
    [InlineData("SchoolAdmin")]
    public void OversightRoles_SeeReviewOversightInSidebar(string role)
    {
        var nav = new NavigationService();
        var user = BuildUser(role);
        var sections = nav.GetNavigationSections(user, "reviews");
        var allItems = sections.SelectMany(s => s.Items).ToList();

        Assert.Contains(allItems, i => i.Url == "/reviews" && i.Title == "Review Oversight");
    }

    [Theory]
    [InlineData("Coordinator")]
    [InlineData("Teacher")]
    [InlineData("ManagementViewer")]
    public void NonReviewerRoles_DoNotSeePendingReviewsInSidebarOrBottomNav(string role)
    {
        var nav = new NavigationService();
        var user = BuildUser(role);
        var sidebarItems = nav.GetNavigationSections(user, "tasks").SelectMany(s => s.Items).ToList();
        var bottomItems = nav.GetBottomNavigation(user, "tasks");

        Assert.DoesNotContain(sidebarItems, i => i.Url == "/reviews");
        Assert.DoesNotContain(bottomItems, i => i.Url == "/reviews");
    }

    [Theory]
    [InlineData("PlatformAdmin")]
    [InlineData("Owner")]
    public void OwnerAndPlatformAdmin_SeeReviewsInMobileBottomNav(string role)
    {
        var nav = new NavigationService();
        var user = BuildUser(role);
        var bottomItems = nav.GetBottomNavigation(user, "reviews");

        Assert.Contains(bottomItems, i => i.Url == "/reviews");
    }
}
