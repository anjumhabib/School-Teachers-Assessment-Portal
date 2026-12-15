using EduScope.Application;
using EduScope.Infrastructure;
using EduScope.Infrastructure.Persistence;
using EduScope.Web.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

// Add Clean Architecture Layers
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddApplication();

// Register HTTP Context Accessor and Delegating Handler for API forwarding
builder.Services.AddHttpContextAccessor();
builder.Services.AddTransient<AuthHeaderHandler>();

// Register Landing Page & Dynamic Navigation Services
builder.Services.AddScoped<ILandingPageService, LandingPageService>();
builder.Services.AddScoped<INavigationService, NavigationService>();

// Configure Web-to-API HTTP Client with standard secure HTTPS certificate validation
var apiBaseUrl = builder.Configuration["ApiSettings:BaseUrl"] ?? "https://localhost:7055";
builder.Services.AddHttpClient<IEduScopeApiClient, EduScopeApiClient>(client =>
{
    client.BaseAddress = new Uri(apiBaseUrl);
    client.DefaultRequestHeaders.Add("Accept", "application/json");
})
.AddHttpMessageHandler<AuthHeaderHandler>();

// Add Cookie Authentication for MVC Web shell
// Explicitly configure all default schemes to CookieAuthenticationDefaults.AuthenticationScheme
builder.Services.AddAuthentication(options =>
{
    options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
    options.DefaultAuthenticateScheme = CookieAuthenticationDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = CookieAuthenticationDefaults.AuthenticationScheme;
    options.DefaultSignInScheme = CookieAuthenticationDefaults.AuthenticationScheme;
})
.AddCookie(CookieAuthenticationDefaults.AuthenticationScheme, options =>
{
    options.LoginPath = "/auth/login";
    options.LogoutPath = "/auth/logout";
    options.AccessDeniedPath = "/auth/access-denied";
    options.Cookie.Name = "EduScope.Auth";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment() || builder.Environment.IsEnvironment("Testing")
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always;
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = true;
    options.Events = new CookieAuthenticationEvents
    {
        OnValidatePrincipal = async context =>
        {
            var userIdStr = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!Guid.TryParse(userIdStr, out var userId))
            {
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                return;
            }

            var db = context.HttpContext.RequestServices.GetRequiredService<EduScopeDbContext>();
            var userState = await db.Users.AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => new { u.IsActive, u.SecurityStamp, u.IsPlatformAdmin, u.CurrentTenantId })
                .FirstOrDefaultAsync(context.HttpContext.RequestAborted);

            var cookieStamp = context.Principal?.FindFirstValue("security_stamp");
            var env = context.HttpContext.RequestServices.GetRequiredService<IWebHostEnvironment>();
            if (userState == null)
            {
                if (!string.IsNullOrEmpty(cookieStamp) || !env.IsEnvironment("Testing"))
                {
                    context.RejectPrincipal();
                    await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                    context.HttpContext.Response.Cookies.Delete("eduscope_jwt");
                }
                return;
            }

            var stampMismatch = !string.IsNullOrEmpty(cookieStamp) && !string.Equals(cookieStamp, userState.SecurityStamp ?? string.Empty, StringComparison.Ordinal);

            if (!userState.IsActive || stampMismatch)
            {
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                context.HttpContext.Response.Cookies.Delete("eduscope_jwt");
            }
        }
    };
});

// Configure ASP.NET Core Identity Application Cookie to also redirect to /auth/login and /auth/access-denied
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/auth/login";
    options.LogoutPath = "/auth/logout";
    options.AccessDeniedPath = "/auth/access-denied";
});

// Add MVC Services
builder.Services.AddControllersWithViews();

// Rate Limiting for Web authentication endpoints
var webLoginLimit = builder.Configuration.GetValue("RateLimiting:LoginPermitLimit", 60);
var webLoginWindowSec = builder.Configuration.GetValue("RateLimiting:LoginWindowSeconds", 60);
var webResetLimit = builder.Configuration.GetValue("RateLimiting:PasswordResetPermitLimit", 8);
var webResetWindowSec = builder.Configuration.GetValue("RateLimiting:PasswordResetWindowSeconds", 300);

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, ct) =>
    {
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            context.HttpContext.Response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString();
        }
        await context.HttpContext.Response.WriteAsync("Too many requests. Please wait a moment and try again.", ct);
    };

    options.AddPolicy("web-auth-login", httpContext =>
    {
        var ip = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: $"web-login:{ip}",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = webLoginLimit,
                Window = TimeSpan.FromSeconds(webLoginWindowSec),
                QueueLimit = 0,
                AutoReplenishment = true
            });
    });

    options.AddPolicy("web-auth-reset", httpContext =>
    {
        var ip = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: $"web-reset:{ip}",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = webResetLimit,
                Window = TimeSpan.FromSeconds(webResetWindowSec),
                QueueLimit = 0,
                AutoReplenishment = true
            });
    });
});

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
});

var app = builder.Build();

// Run Database Seeding on startup
try
{
    using var scope = app.Services.CreateScope();
    await DatabaseSeeder.SeedAsync(scope.ServiceProvider);
}
catch (Exception ex)
{
    var logger = app.Services.GetRequiredService<ILogger<Program>>();
    logger.LogError(ex, "Error occurred during database seeding/migration in Web host.");
}

// Configure HTTP Pipeline
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseForwardedHeaders();
app.UseHttpsRedirection();
app.UseStaticFiles();

var apiOrigin = new Uri(apiBaseUrl).GetLeftPart(UriPartial.Authority);
var cspConnectSrc = builder.Environment.IsDevelopment() || builder.Environment.IsEnvironment("Testing")
    ? $"'self' {apiOrigin} https://localhost:7055 http://localhost:5055 ws: wss:"
    : $"'self' {apiOrigin}";
var webCsp = $"default-src 'self'; script-src 'self' 'unsafe-inline'; style-src 'self' 'unsafe-inline'; img-src 'self' data: blob:; font-src 'self' data:; connect-src {cspConnectSrc}; frame-ancestors 'none'; object-src 'none'; base-uri 'self'; form-action 'self'";

app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers.TryAdd("Referrer-Policy", "strict-origin-when-cross-origin");
    context.Response.Headers["Permissions-Policy"] = "geolocation=(), microphone=(), camera=()";
    context.Response.Headers.TryAdd("Content-Security-Policy", webCsp);
    await next();
});

app.UseRouting();
app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();

namespace EduScope.Web
{
    public partial class Program { }
}
