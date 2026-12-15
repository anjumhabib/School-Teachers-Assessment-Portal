using EduScope.Api.Middleware;
using EduScope.Application;
using EduScope.Infrastructure;
using EduScope.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.Security.Claims;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

// Add Infrastructure & Application
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddApplication();

// JWT Authentication
var secret = builder.Configuration["JwtSettings:Secret"] ?? "EduScope_Super_Secret_Key_For_Jwt_Signing_Must_Be_Long_Enough_2026!";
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

// CORS
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod();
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

app.UseExceptionHandler();
app.UseCors("AllowAll");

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
