using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using EduScope.Contracts.Auth;
using EduScope.Web.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace EduScope.Web.Controllers;

public class AuthController : Controller
{
    private readonly IEduScopeApiClient _apiClient;
    private readonly ILandingPageService _landingPageService;
    private readonly IWebHostEnvironment _environment;
    private readonly IConfiguration _configuration;
    private readonly ILogger<AuthController> _logger;

    public AuthController(
        IEduScopeApiClient apiClient,
        ILandingPageService landingPageService,
        IWebHostEnvironment environment,
        IConfiguration configuration,
        ILogger<AuthController> logger)
    {
        _apiClient = apiClient;
        _landingPageService = landingPageService;
        _environment = environment;
        _configuration = configuration;
        _logger = logger;
    }

    [HttpGet("auth/login")]
    public IActionResult Login([FromQuery] string? returnUrl = null)
    {
        // If already authenticated, redirect directly to role landing page
        if (User.Identity?.IsAuthenticated == true)
        {
            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl) && _landingPageService.IsAuthorizedForUrl(User, returnUrl))
            {
                return Redirect(returnUrl);
            }
            return Redirect(_landingPageService.GetLandingPage(User));
        }

        ViewBag.ReturnUrl = returnUrl;
        ViewBag.Title = "Sign In — EduScope";
        return View();
    }

    [HttpPost("auth/login")]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("web-auth-login")]
    public async Task<IActionResult> Login([FromForm] string email, [FromForm] string password, [FromForm] string? returnUrl = null)
    {
        ViewBag.ReturnUrl = returnUrl;
        ViewBag.Title = "Sign In — EduScope";

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            ViewBag.ErrorMessage = "Please enter both email and password.";
            return View();
        }

        var response = await _apiClient.LoginAsync(new LoginRequest(email.Trim(), password));
        if (response == null || !response.Success || response.Data == null)
        {
            ViewBag.ErrorMessage = response?.Message ?? "Invalid credentials. Please verify your email and password.";
            return View();
        }

        var principal = await SignInUserAsync(response.Data);

        // Safe local redirect validation
        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl) && _landingPageService.IsAuthorizedForUrl(principal, returnUrl))
        {
            return Redirect(returnUrl);
        }

        return Redirect(_landingPageService.GetLandingPage(principal));
    }

    [HttpPost("auth/switch-demo")]
    [HttpGet("auth/switch-demo")]
    public async Task<IActionResult> SwitchDemo([FromQuery] string persona, [FromQuery] string? returnUrl = null)
    {
        // Guard: Demo quick login is unconditionally prohibited in Production and Staging
        if (!IsDemoQuickLoginAllowed(_environment, _configuration))
        {
            _logger.LogWarning("Attempted to access demo switcher in disallowed environment '{Environment}'.", _environment.EnvironmentName);
            return NotFound();
        }

        (string Email, string Password)? credentials = persona?.ToLowerInvariant() switch
        {
            "admin" or "platformadmin" => ("admin@eduscope.app", "Admin@123!"),
            "owner" or "greenfield-owner" => ("owner@greenfield.edu.pk", "Password123!"),
            "principal" or "nadia" => ("nadia@greenfield.edu.pk", "Password123!"),
            "seniorcoordinator" or "farah" => ("farah@greenfield.edu.pk", "Password123!"),
            "coordinator" or "sana" => ("sana@greenfield.edu.pk", "Password123!"),
            "usman" => ("usman@greenfield.edu.pk", "Password123!"),
            "teacher" or "ayesha" => ("ayesha@greenfield.edu.pk", "Password123!"),
            "beacon-owner" => ("owner@beacon.edu.pk", "Password123!"),
            "beacon-coordinator" => ("coordinator@beacon.edu.pk", "Password123!"),
            _ => null
        };

        if (credentials == null)
        {
            return BadRequest("Unknown demo persona.");
        }

        // Complete invalidation of prior session and cookies
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        Response.Cookies.Delete("EduScope.Auth");
        Response.Cookies.Delete("eduscope_jwt");

        var response = await _apiClient.LoginAsync(new LoginRequest(credentials.Value.Email, credentials.Value.Password));
        if (response == null || !response.Success || response.Data == null)
        {
            TempData["ErrorMessage"] = $"Failed to switch to persona '{persona}'.";
            return Redirect("/auth/login");
        }

        var principal = await SignInUserAsync(response.Data);

        // Check if ReturnUrl is valid, local, and authorized for the new persona
        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl) && _landingPageService.IsAuthorizedForUrl(principal, returnUrl))
        {
            return Redirect(returnUrl);
        }

        return Redirect(_landingPageService.GetLandingPage(principal));
    }

    [HttpPost("auth/logout")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        Response.Cookies.Delete("eduscope_jwt");
        Response.Cookies.Delete("eduscope_support_session");
        Response.Cookies.Delete("EduScope.Auth");
        return Redirect("/auth/login");
    }

    [HttpGet("auth/access-denied")]
    public IActionResult AccessDenied()
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        ViewBag.Title = "Access Denied — EduScope";
        return View();
    }

    [AllowAnonymous]
    [HttpGet("auth/reset-password")]
    public IActionResult ResetPassword([FromQuery] Guid userId, [FromQuery] string? token)
    {
        Response.Headers["Cache-Control"] = "private, no-store, no-cache, must-revalidate";
        Response.Headers["Pragma"] = "no-cache";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        ViewBag.Title = "Reset Password — EduScope";
        ViewBag.UserId = userId;
        ViewBag.Token = token ?? string.Empty;
        if (userId == Guid.Empty || string.IsNullOrWhiteSpace(token))
        {
            ViewBag.ErrorMessage = "This password reset link is incomplete or invalid. Please ask your school administrator for a new reset link.";
        }
        return View();
    }

    [AllowAnonymous]
    [HttpPost("auth/reset-password")]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("web-auth-reset")]
    public async Task<IActionResult> ResetPassword(
        [FromForm] Guid userId,
        [FromForm] string token,
        [FromForm] string newPassword,
        [FromForm] string confirmPassword,
        CancellationToken cancellationToken)
    {
        Response.Headers["Cache-Control"] = "private, no-store, no-cache, must-revalidate";
        Response.Headers["Pragma"] = "no-cache";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        ViewBag.Title = "Reset Password — EduScope";
        ViewBag.UserId = userId;
        ViewBag.Token = token;

        if (userId == Guid.Empty || string.IsNullOrWhiteSpace(token))
        {
            ViewBag.ErrorMessage = "This password reset link is invalid or expired.";
            return View();
        }

        if (string.IsNullOrWhiteSpace(newPassword) || newPassword.Length < 6)
        {
            ViewBag.ErrorMessage = "Password must be at least 6 characters long.";
            return View();
        }

        if (!string.Equals(newPassword, confirmPassword, StringComparison.Ordinal))
        {
            ViewBag.ErrorMessage = "New password and confirmation do not match.";
            return View();
        }

        var res = await _apiClient.CompletePasswordResetAsync(new CompletePasswordResetRequest(userId, token, newPassword), cancellationToken);
        if (res?.Success == true)
        {
            ViewBag.SuccessMessage = res.Message ?? "Your password has been reset successfully. You may now sign in.";
            ViewBag.Token = string.Empty;
            return View();
        }

        ViewBag.ErrorMessage = res?.Message ?? "Unable to reset password. The reset link may have expired or already been used.";
        return View();
    }

    public static bool IsDemoQuickLoginAllowed(IWebHostEnvironment environment, IConfiguration configuration)
    {
        if (environment.IsProduction() || environment.IsStaging())
            return false;

        if (environment.IsDevelopment())
            return configuration.GetValue("EnableDemoQuickLogin", true);

        if (environment.IsEnvironment("Testing"))
            return configuration.GetValue<bool>("EnableDemoQuickLogin");

        return false;
    }

    private async Task<ClaimsPrincipal> SignInUserAsync(LoginResponse data)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, data.User.Id.ToString()),
            new(ClaimTypes.Name, data.User.FullName),
            new(ClaimTypes.Email, data.User.Email),
            new(ClaimTypes.Role, data.User.Role),
            new("access_token", data.Token),
            new("is_platform_admin", data.User.IsPlatformAdmin.ToString())
        };

        try
        {
            var jwt = new JwtSecurityTokenHandler().ReadJwtToken(data.Token);
            var stamp = jwt.Claims.FirstOrDefault(c => c.Type == "security_stamp")?.Value;
            if (!string.IsNullOrEmpty(stamp))
            {
                claims.Add(new Claim("security_stamp", stamp));
            }
        }
        catch
        {
            // Ignore malformed token parse; API validation will enforce
        }

        // Also add role claim if is_platform_admin is true
        if (data.User.IsPlatformAdmin && !claims.Any(c => c.Type == ClaimTypes.Role && c.Value == "PlatformAdmin"))
        {
            claims.Add(new Claim(ClaimTypes.Role, "PlatformAdmin"));
        }

        if (data.User.TenantId.HasValue)
            claims.Add(new Claim("tenant_id", data.User.TenantId.Value.ToString()));
        if (!string.IsNullOrEmpty(data.User.TenantName))
            claims.Add(new Claim("tenant_name", data.User.TenantName));

        if (data.User.SchoolId.HasValue)
            claims.Add(new Claim("school_id", data.User.SchoolId.Value.ToString()));
        if (!string.IsNullOrEmpty(data.User.SchoolName))
            claims.Add(new Claim("school_name", data.User.SchoolName));

        if (data.User.BranchId.HasValue)
            claims.Add(new Claim("branch_id", data.User.BranchId.Value.ToString()));
        if (!string.IsNullOrEmpty(data.User.BranchName))
            claims.Add(new Claim("branch_name", data.User.BranchName));

        if (data.User.Permissions != null)
        {
            foreach (var perm in data.User.Permissions)
            {
                claims.Add(new Claim("permission", perm));
                // If permission matches a system role, add as ClaimTypes.Role
                if (!claims.Any(c => c.Type == ClaimTypes.Role && c.Value == perm))
                {
                    claims.Add(new Claim(ClaimTypes.Role, perm));
                }
            }
        }

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(identity);

        var authProperties = new AuthenticationProperties
        {
            IsPersistent = true,
            ExpiresUtc = data.ExpiresAtUtc,
            IssuedUtc = DateTime.UtcNow
        };

        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal, authProperties);

        // Store JWT cookie for client-side API requests
        Response.Cookies.Append("eduscope_jwt", data.Token, new CookieOptions
        {
            HttpOnly = false,
            Secure = true,
            SameSite = SameSiteMode.Lax,
            Expires = data.ExpiresAtUtc
        });

        return principal;
    }
}
