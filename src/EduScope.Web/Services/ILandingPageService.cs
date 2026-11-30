using System.Security.Claims;

namespace EduScope.Web.Services;

public interface ILandingPageService
{
    string GetLandingPage(ClaimsPrincipal? user);
    bool IsAuthorizedForUrl(ClaimsPrincipal? user, string url);
}
