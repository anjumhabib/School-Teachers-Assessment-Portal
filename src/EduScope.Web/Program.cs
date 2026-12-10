using EduScope.Application;
using EduScope.Infrastructure;
using EduScope.Infrastructure.Persistence;
using EduScope.Web.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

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

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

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
