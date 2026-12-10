using System.Security.Claims;
using EduScope.Application.Common.Helpers;
using EduScope.Contracts.Staff;
using EduScope.Web.Models;
using EduScope.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduScope.Web.Controllers;

[Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SchoolAdmin")]
public class StaffController : Controller
{
    private readonly IEduScopeApiClient _apiClient;
    private readonly ILogger<StaffController> _logger;

    public StaffController(IEduScopeApiClient apiClient, ILogger<StaffController> logger)
    {
        _apiClient = apiClient;
        _logger = logger;
    }

    private IReadOnlyList<string> GetActorRoles()
    {
        return User.FindAll(ClaimTypes.Role).Select(c => c.Value).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    private Guid GetCurrentUserId()
    {
        var raw = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(raw, out var uid) ? uid : Guid.Empty;
    }

    [HttpGet("staff")]
    [HttpGet("directory")]
    public async Task<IActionResult> Index([FromQuery] Guid? branchId, [FromQuery] string? role, CancellationToken cancellationToken)
    {
        ViewBag.ActiveModule = "directory";
        ViewBag.Title = "People & Role Access Directory — EduScope";

        var staffList = await _apiClient.GetStaffListAsync(branchId, role, cancellationToken);
        var branches = await _apiClient.GetBranchesAsync(cancellationToken: cancellationToken);
        var grades = await _apiClient.GetGradesAsync(cancellationToken: cancellationToken);
        var subjects = await _apiClient.GetSubjectsAsync(cancellationToken: cancellationToken);

        var actorRoles = GetActorRoles();
        var assignableRoles = StaffManagementRules.GetAssignableRoles(actorRoles)
            .Select(r => r.ToString())
            .ToList();

        var viewModel = new StaffIndexViewModel
        {
            StaffList = staffList,
            Branches = branches,
            Grades = grades,
            Subjects = subjects,
            AssignableRoles = assignableRoles,
            CurrentUserId = GetCurrentUserId(),
            CanManageStaff = StaffManagementRules.IsAuthorizedStaffManager(actorRoles),
            SelectedRole = role,
            SelectedBranchId = branchId,
            SuccessMessage = TempData["SuccessMessage"] as string,
            ErrorMessage = TempData["ErrorMessage"] as string
        };

        return View(viewModel);
    }

    [HttpPost("staff")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateStaff([FromForm] CreateStaffRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.FullName) || string.IsNullOrWhiteSpace(request.Email))
        {
            TempData["ErrorMessage"] = "Full name and email are required.";
            return RedirectToAction(nameof(Index));
        }

        var result = await _apiClient.CreateStaffAsync(request, cancellationToken);
        if (result?.Success == true)
        {
            TempData["SuccessMessage"] = $"Staff member '{request.FullName}' created successfully.";
        }
        else
        {
            TempData["ErrorMessage"] = result?.Message ?? "Failed to create staff member.";
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost("staff/edit")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditStaff([FromForm] Guid userId, [FromForm] UpdateStaffRequest request, CancellationToken cancellationToken)
    {
        if (userId == Guid.Empty)
        {
            return BadRequest(new { success = false, message = "Invalid staff member identifier." });
        }

        var errors = StaffManagementRules.ValidateProfileFields(request.FullName, request.Email, request.PhoneNumber, requireEmail: true);
        if (errors.Count > 0)
        {
            return BadRequest(new { success = false, message = string.Join(" ", errors) });
        }

        var result = await _apiClient.UpdateStaffAsync(userId, request, cancellationToken);
        if (result?.Success == true)
        {
            return Ok(new { success = true, message = result.Message ?? "Staff details updated successfully.", data = result.Data });
        }

        return BadRequest(new { success = false, message = result?.Message ?? "Failed to update staff member." });
    }

    [HttpPost("staff/activate")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ActivateStaff([FromForm] Guid userId, [FromForm] string? reason, CancellationToken cancellationToken)
    {
        if (userId == Guid.Empty)
        {
            return BadRequest(new { success = false, message = "Invalid staff member identifier." });
        }

        var result = await _apiClient.ActivateStaffAsync(userId, new StaffStatusChangeRequest { Reason = reason }, cancellationToken);
        if (result?.Success == true)
        {
            return Ok(new { success = true, message = result.Message ?? "Staff account reactivated successfully.", data = result.Data });
        }

        return BadRequest(new { success = false, message = result?.Message ?? "Failed to reactivate staff account." });
    }

    [HttpPost("staff/deactivate")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeactivateStaff([FromForm] Guid userId, [FromForm] string? reason, CancellationToken cancellationToken)
    {
        if (userId == Guid.Empty)
        {
            return BadRequest(new { success = false, message = "Invalid staff member identifier." });
        }

        var result = await _apiClient.DeactivateStaffAsync(userId, new StaffStatusChangeRequest { Reason = reason }, cancellationToken);
        if (result?.Success == true)
        {
            return Ok(new { success = true, message = result.Message ?? "Staff account deactivated successfully.", data = result.Data });
        }

        return BadRequest(new { success = false, message = result?.Message ?? "Failed to deactivate staff account." });
    }

    [HttpPost("staff/password-reset/request")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RequestPasswordReset([FromForm] Guid userId, CancellationToken cancellationToken)
    {
        ApplySensitiveNoStoreHeaders();
        if (userId == Guid.Empty)
        {
            return BadRequest(new { success = false, message = "Invalid staff member identifier." });
        }

        var result = await _apiClient.RequestPasswordResetAsync(userId, cancellationToken);
        if (result?.Success == true && result.Data != null)
        {
            return Ok(new
            {
                success = true,
                message = result.Message ?? "Single-use password reset link generated.",
                data = new
                {
                    userId = result.Data.UserId,
                    userEmail = result.Data.UserEmail,
                    resetUrlPath = result.Data.ResetUrlPath,
                    notice = result.Data.Notice
                }
            });
        }

        return BadRequest(new { success = false, message = result?.Message ?? "Failed to generate password reset link." });
    }

    [HttpPost("staff/password-reset/set")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetPassword([FromForm] Guid userId, [FromForm] string newPassword, [FromForm] string confirmPassword, CancellationToken cancellationToken)
    {
        ApplySensitiveNoStoreHeaders();
        if (userId == Guid.Empty)
        {
            return BadRequest(new { success = false, message = "Invalid staff member identifier." });
        }

        if (string.IsNullOrWhiteSpace(newPassword) || newPassword.Length < 6)
        {
            return BadRequest(new { success = false, message = "Password must be at least 6 characters long." });
        }

        if (!string.Equals(newPassword, confirmPassword, StringComparison.Ordinal))
        {
            return BadRequest(new { success = false, message = "Passwords do not match." });
        }

        var result = await _apiClient.AdminResetPasswordAsync(userId, new AdminSetPasswordRequest { NewPassword = newPassword }, cancellationToken);
        if (result?.Success == true)
        {
            return Ok(new { success = true, message = result.Message ?? "Password updated and existing sessions signed out." });
        }

        return BadRequest(new { success = false, message = result?.Message ?? "Failed to reset password." });
    }

    [HttpPost("staff/scopes")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateScopeGrant([FromForm] CreateScopeGrantRequest request, CancellationToken cancellationToken)
    {
        if (request.UserId == Guid.Empty || request.BranchId == Guid.Empty)
        {
            TempData["ErrorMessage"] = "User and Branch selection are required.";
            return RedirectToAction(nameof(Index));
        }

        var result = await _apiClient.CreateScopeGrantAsync(request.UserId, request, cancellationToken);
        if (result?.Success == true)
        {
            TempData["SuccessMessage"] = "Scope grant successfully assigned.";
        }
        else
        {
            TempData["ErrorMessage"] = result?.Message ?? "Failed to assign scope grant.";
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost("staff/scopes/delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RevokeScopeGrant([FromForm] Guid grantId, CancellationToken cancellationToken)
    {
        var success = await _apiClient.RevokeScopeGrantAsync(grantId, cancellationToken);
        if (success)
        {
            TempData["SuccessMessage"] = "Scope grant revoked.";
        }
        else
        {
            TempData["ErrorMessage"] = "Failed to revoke scope grant.";
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpGet("staff/{userId}/scopes")]
    public async Task<IActionResult> GetUserScopes(Guid userId, CancellationToken cancellationToken)
    {
        var scopes = await _apiClient.GetScopeGrantsAsync(userId, cancellationToken);
        return Json(scopes);
    }

    private void ApplySensitiveNoStoreHeaders()
    {
        Response.Headers["Cache-Control"] = "private, no-store, no-cache, must-revalidate";
        Response.Headers["Pragma"] = "no-cache";
        Response.Headers["Referrer-Policy"] = "no-referrer";
    }
}
