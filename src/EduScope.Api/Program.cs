using EduScope.Api.Middleware;
using EduScope.Application;
using EduScope.Contracts.Common;
using EduScope.Infrastructure;
using EduScope.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

// Add Infrastructure & Application
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddApplication();

// JWT Authentication
const string DevJwtFallbackSecret = "EduScope_Super_Secret_Key_For_Jwt_Signing_Must_Be_Long_Enough_2026!";
var configuredSecret = builder.Configuration["JwtSettings:Secret"];
if (!builder.Environment.IsDevelopment() && !builder.Environment.IsEnvironment("Testing"))
{
    if (string.IsNullOrWhiteSpace(configuredSecret) ||
        configuredSecret.Length < 32 ||
        string.Equals(configuredSecret, DevJwtFallbackSecret, StringComparison.Ordinal))
    {
        throw new InvalidOperationException("JwtSettings:Secret must be configured with a strong non-default secret (>= 32 characters) in non-development environments.");
    }
}
var secret = string.IsNullOrWhiteSpace(configuredSecret) ? DevJwtFallbackSecret : configuredSecret;
var key = Encoding.UTF8.GetBytes(secret);

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.RequireHttpsMetadata = false;
    options.SaveToken = true;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(key),
        ValidateIssuer = true,
        ValidIssuer = builder.Configuration["JwtSettings:Issuer"] ?? "https://eduscope.app",
        ValidateAudience = true,
        ValidAudience = builder.Configuration["JwtSettings:Audience"] ?? "https://eduscope.app",
        ClockSkew = TimeSpan.Zero
    };
    options.Events = new JwtBearerEvents
    {
        OnTokenValidated = async context =>
        {
            var userIdStr = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!Guid.TryParse(userIdStr, out var userId))
            {
                context.Fail("Invalid user identifier.");
                return;
            }

            var db = context.HttpContext.RequestServices.GetRequiredService<EduScopeDbContext>();
            var userState = await db.Users.AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => new { u.IsActive, u.SecurityStamp, u.IsPlatformAdmin, u.CurrentTenantId })
                .FirstOrDefaultAsync(context.HttpContext.RequestAborted);

            if (userState == null || !userState.IsActive)
            {
                context.Fail("Account is inactive or has been disabled.");
                return;
            }

            var tokenStamp = context.Principal?.FindFirstValue("security_stamp");
            if (tokenStamp != null && !string.Equals(tokenStamp, userState.SecurityStamp ?? string.Empty, StringComparison.Ordinal))
            {
                context.Fail("Session has been revoked due to account security changes.");
            }
        }
    };
});

builder.Services.AddAuthorization();
builder.Services.AddControllers();
builder.Services.AddProblemDetails();

// Rate Limiting (partitioned to avoid school-wide NAT IP lockouts)
var loginLimit = builder.Configuration.GetValue("RateLimiting:LoginPermitLimit", 60);
var loginWindowSec = builder.Configuration.GetValue("RateLimiting:LoginWindowSeconds", 60);
var resetLimit = builder.Configuration.GetValue("RateLimiting:PasswordResetPermitLimit", 8);
var resetWindowSec = builder.Configuration.GetValue("RateLimiting:PasswordResetWindowSeconds", 300);
var heavyLimit = builder.Configuration.GetValue("RateLimiting:HeavyEndpointPermitLimit", 30);
var heavyWindowSec = builder.Configuration.GetValue("RateLimiting:HeavyEndpointWindowSeconds", 60);

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, ct) =>
    {
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            context.HttpContext.Response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString();
        }
        context.HttpContext.Response.ContentType = "application/json";
        await context.HttpContext.Response.WriteAsJsonAsync(
            ApiResponse<object>.Fail("Too many requests. Please wait a moment and try again."),
            cancellationToken: ct);
    };

    options.AddPolicy("auth-login", httpContext =>
    {
        var cfg = httpContext.RequestServices.GetRequiredService<IConfiguration>();
        var limit = cfg.GetValue("RateLimiting:LoginPermitLimit", 60);
        var window = cfg.GetValue("RateLimiting:LoginWindowSeconds", 60);
        var ip = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: $"login:{ip}",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = limit,
                Window = TimeSpan.FromSeconds(window),
                QueueLimit = 0,
                AutoReplenishment = true
            });
    });

    options.AddPolicy("auth-reset", httpContext =>
    {
        var cfg = httpContext.RequestServices.GetRequiredService<IConfiguration>();
        var limit = cfg.GetValue("RateLimiting:PasswordResetPermitLimit", 8);
        var window = cfg.GetValue("RateLimiting:PasswordResetWindowSeconds", 300);
        var ip = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: $"reset:{ip}",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = limit,
                Window = TimeSpan.FromSeconds(window),
                QueueLimit = 0,
                AutoReplenishment = true
            });
    });

    options.AddPolicy("upload-heavy", httpContext =>
    {
        var userId = httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier)
                     ?? httpContext.Connection.RemoteIpAddress?.ToString()
                     ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: $"upload:{userId}",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = heavyLimit,
                Window = TimeSpan.FromSeconds(heavyWindowSec),
                QueueLimit = 0,
                AutoReplenishment = true
            });
    });
});

// Forwarded Headers (trust only loopback proxies unless configured)
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
});

// CORS (restricted to configured origins)
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>();
if ((allowedOrigins == null || allowedOrigins.Length == 0) &&
    (builder.Environment.IsDevelopment() || builder.Environment.IsEnvironment("Testing")))
{
    allowedOrigins = ["https://localhost:7172", "http://localhost:5172", "https://localhost:7055", "http://localhost:5055"];
}

builder.Services.AddCors(options =>
{
    options.AddPolicy("ConfiguredOrigins", policy =>
    {
        if (allowedOrigins is { Length: > 0 })
        {
            policy.WithOrigins(allowedOrigins)
                  .AllowAnyHeader()
                  .AllowAnyMethod()
                  .AllowCredentials();
        }
    });
});

var app = builder.Build();

// Seed Database
try
{
    using var scope = app.Services.CreateScope();
    await DatabaseSeeder.SeedAsync(scope.ServiceProvider);
}
catch (Exception ex)
{
    var logger = app.Services.GetRequiredService<ILogger<Program>>();
    logger.LogError(ex, "Error occurred during database seeding/migration.");
}

app.UseForwardedHeaders();
app.UseExceptionHandler();

app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers.TryAdd("Referrer-Policy", "no-referrer");
    context.Response.Headers.TryAdd("Content-Security-Policy", "default-src 'none'; frame-ancestors 'none'");
    await next();
});

app.UseCors("ConfiguredOrigins");
app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<ReadOnlySupportModeMiddleware>();

app.MapControllers();

app.Run();

// Make Program accessible to WebApplicationFactory in integration tests
namespace EduScope.Api
{
    public partial class Program { }
}
