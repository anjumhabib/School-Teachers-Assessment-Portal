using EduScope.Application.Common.Interfaces;
using EduScope.Contracts.Auth;
using EduScope.Contracts.Common;
using EduScope.Domain.Entities.Audit;
using EduScope.Infrastructure.Identity;
using EduScope.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace EduScope.Api.Controllers.v1;

[ApiController]
[Route("api/v1/[controller]")]
public class AuthController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly EduScopeDbContext _context;
    private readonly IConfiguration _configuration;
    private readonly ICurrentTenantContext _tenantContext;

    public AuthController(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        EduScopeDbContext context,
        IConfiguration configuration,
        ICurrentTenantContext tenantContext)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _context = context;
        _configuration = configuration;
        _tenantContext = tenantContext;
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
    {
        var user = await _userManager.FindByEmailAsync(request.Email);
        if (user == null || !user.IsActive)
        {
            return Unauthorized(ApiResponse<object>.Fail("Invalid credentials or account is inactive."));
        }

        var result = await _signInManager.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: false);
        if (!result.Succeeded)
        {
            return Unauthorized(ApiResponse<object>.Fail("Invalid credentials."));
        }

        var roles = await _userManager.GetRolesAsync(user);
        var primaryRole = roles.FirstOrDefault() ?? "Viewer";

        // Query tenant and branch details if applicable
        string? tenantName = null;
        string? schoolName = null;
        string? branchName = null;

        if (user.CurrentTenantId.HasValue)
        {
            var t = await _context.Tenants.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Id == user.CurrentTenantId.Value);
            tenantName = t?.Name;
        }

        if (user.CurrentSchoolId.HasValue)
        {
            var s = await _context.Schools.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Id == user.CurrentSchoolId.Value);
            schoolName = s?.Name;
        }

        if (user.CurrentBranchId.HasValue)
        {
            var b = await _context.Branches.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Id == user.CurrentBranchId.Value);
            branchName = b?.Name;
        }

        // Generate JWT token
        var tokenHandler = new JwtSecurityTokenHandler();
        var secret = _configuration["JwtSettings:Secret"] ?? "EduScope_Super_Secret_Key_For_Jwt_Signing_Must_Be_Long_Enough_2026!";
        var key = Encoding.UTF8.GetBytes(secret);

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Email, user.Email ?? string.Empty),
            new(ClaimTypes.Name, user.FullName),
            new("is_platform_admin", user.IsPlatformAdmin.ToString()),
            new("security_stamp", user.SecurityStamp ?? string.Empty)
        };

        if (roles.Count > 0)
        {
            foreach (var r in roles.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                claims.Add(new Claim(ClaimTypes.Role, r));
            }
        }
        else
        {
            claims.Add(new Claim(ClaimTypes.Role, primaryRole));
        }

        if (user.CurrentTenantId.HasValue)
            claims.Add(new Claim("tenant_id", user.CurrentTenantId.Value.ToString()));
        if (user.CurrentSchoolId.HasValue)
            claims.Add(new Claim("school_id", user.CurrentSchoolId.Value.ToString()));
        if (user.CurrentBranchId.HasValue)
            claims.Add(new Claim("branch_id", user.CurrentBranchId.Value.ToString()));

        var tokenDescriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Expires = DateTime.UtcNow.AddMinutes(int.Parse(_configuration["JwtSettings:ExpiryMinutes"] ?? "120")),
            Issuer = _configuration["JwtSettings:Issuer"] ?? "https://eduscope.app",
            Audience = _configuration["JwtSettings:Audience"] ?? "https://eduscope.app",
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(key), SecurityAlgorithms.HmacSha256Signature)
        };

        var token = tokenHandler.CreateToken(tokenDescriptor);
        var tokenString = tokenHandler.WriteToken(token);

        var profile = new UserProfileDto(
            Id: user.Id,
            Email: user.Email ?? string.Empty,
            FullName: user.FullName,
            Role: primaryRole,
            TenantId: user.CurrentTenantId,
            TenantName: tenantName,
            SchoolId: user.CurrentSchoolId,
            SchoolName: schoolName,
            BranchId: user.CurrentBranchId,
            BranchName: branchName,
            IsPlatformAdmin: user.IsPlatformAdmin,
            Permissions: roles.ToArray()
        );

        return Ok(ApiResponse<LoginResponse>.Ok(new LoginResponse(
            Token: tokenString,
            RefreshToken: Guid.NewGuid().ToString("N"),
            ExpiresAtUtc: tokenDescriptor.Expires.Value,
            User: profile
        ), "Sign-in successful."));
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<IActionResult> GetCurrentUser()
    {
        var uid = _tenantContext.UserId;
        if (!uid.HasValue) return Unauthorized(ApiResponse<object>.Fail("Unauthorized."));

        var user = await _userManager.FindByIdAsync(uid.Value.ToString());
        if (user == null) return NotFound(ApiResponse<object>.Fail("User not found."));

        var roles = await _userManager.GetRolesAsync(user);
        var primaryRole = roles.FirstOrDefault() ?? "Viewer";

        var profile = new UserProfileDto(
            Id: user.Id,
            Email: user.Email ?? string.Empty,
            FullName: user.FullName,
            Role: primaryRole,
            TenantId: user.CurrentTenantId,
            TenantName: null,
            SchoolId: user.CurrentSchoolId,
            SchoolName: null,
            BranchId: user.CurrentBranchId,
            BranchName: null,
            IsPlatformAdmin: user.IsPlatformAdmin,
            Permissions: roles.ToArray()
        );

        return Ok(ApiResponse<UserProfileDto>.Ok(profile));
    }

    [AllowAnonymous]
    [HttpPost("reset-password")]
    public async Task<IActionResult> CompletePasswordReset([FromBody] CompletePasswordResetRequest request)
    {
        Response.Headers["Cache-Control"] = "private, no-store, no-cache, must-revalidate";
        Response.Headers["Pragma"] = "no-cache";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        if (request.UserId == Guid.Empty || string.IsNullOrWhiteSpace(request.Token) || string.IsNullOrWhiteSpace(request.NewPassword))
        {
            return BadRequest(ApiResponse<object>.Fail("Reset link and new password are required."));
        }

        var user = await _userManager.FindByIdAsync(request.UserId.ToString());
        if (user == null || !user.IsActive)
        {
            return BadRequest(ApiResponse<object>.Fail("Invalid or expired password reset link."));
        }

        var result = await _userManager.ResetPasswordAsync(user, request.Token, request.NewPassword);
        if (!result.Succeeded)
        {
            var errText = string.Join(" ", result.Errors.Select(e => e.Description));
            _context.AuditLogs.Add(new AuditLog
            {
                TenantId = user.CurrentTenantId,
                SchoolId = user.CurrentSchoolId,
                BranchId = user.CurrentBranchId,
                UserId = user.Id,
                UserEmail = user.Email,
                Action = "Staff.PasswordResetFailed",
                EntityType = "StaffAccount",
                EntityId = user.Id.ToString(),
                NewValuesJson = "{\"Method\":\"SelfServiceResetLink\"}",
                TimestampUtc = DateTime.UtcNow
            });
            await _context.SaveChangesAsync();

            return BadRequest(ApiResponse<object>.Fail(errText));
        }

        await _userManager.UpdateSecurityStampAsync(user);

        _context.AuditLogs.Add(new AuditLog
        {
            TenantId = user.CurrentTenantId,
            SchoolId = user.CurrentSchoolId,
            BranchId = user.CurrentBranchId,
            UserId = user.Id,
            UserEmail = user.Email,
            Action = "Staff.PasswordResetCompleted",
            EntityType = "StaffAccount",
            EntityId = user.Id.ToString(),
            NewValuesJson = "{\"Method\":\"SelfServiceResetLink\",\"SessionsRevoked\":true}",
            TimestampUtc = DateTime.UtcNow
        });
        await _context.SaveChangesAsync();

        return Ok(ApiResponse<object>.Ok(new { completed = true }, "Your password has been reset successfully. Please sign in with your new password."));
    }
}
