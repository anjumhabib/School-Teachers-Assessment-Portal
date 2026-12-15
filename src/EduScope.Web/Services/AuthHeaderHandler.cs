using System.Net.Http.Headers;

namespace EduScope.Web.Services;

public class AuthHeaderHandler : DelegatingHandler
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public AuthHeaderHandler(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var httpContext = _httpContextAccessor.HttpContext;
        if (httpContext != null)
        {
            // Forward JWT Bearer token from user claims or cookie
            var token = httpContext.User.FindFirst("access_token")?.Value;
            if (string.IsNullOrEmpty(token))
            {
                token = httpContext.Request.Cookies["eduscope_jwt"];
            }

            if (!string.IsNullOrEmpty(token) && request.Headers.Authorization == null)
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            }

            // Forward active branch context if available
            var branchId = httpContext.User.FindFirst("branch_id")?.Value
                ?? httpContext.Request.Headers["X-Branch-Context"].FirstOrDefault();

            if (!string.IsNullOrEmpty(branchId) && !request.Headers.Contains("X-Branch-Context"))
            {
                request.Headers.Add("X-Branch-Context", branchId);
            }

            // Forward active PlatformAdmin support session if present
            var supportSessionId = httpContext.Request.Cookies["eduscope_support_session"]
                ?? httpContext.Request.Headers["X-Support-Session"].FirstOrDefault();

            if (!string.IsNullOrEmpty(supportSessionId) && !request.Headers.Contains("X-Support-Session"))
            {
                request.Headers.Add("X-Support-Session", supportSessionId);
            }
        }

        return base.SendAsync(request, cancellationToken);
    }
}
