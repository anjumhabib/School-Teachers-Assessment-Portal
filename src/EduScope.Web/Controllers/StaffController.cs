using EduScope.Contracts.Staff;
using EduScope.Web.Models;
using EduScope.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduScope.Web.Controllers;

[Authorize]
public class StaffController : Controller
{
    private readonly IEduScopeApiClient _apiClient;
    private readonly ILogger<StaffController> _logger;

    public StaffController(IEduScopeApiClient apiClient, ILogger<StaffController> logger)
    {
        _apiClient = apiClient;
        _logger = logger;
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

        var viewModel = new StaffIndexViewModel
        {
            StaffList = staffList,
            Branches = branches,
            Grades = grades,
            Subjects = subjects,
            SelectedRole = role,
            SelectedBranchId = branchId,
            SuccessMessage = TempData["SuccessMessage"] as string,
            ErrorMessage = TempData["ErrorMessage"] as string
        };

        return View(viewModel);
    }

    [HttpPost("staff")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SchoolAdmin")]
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

    [HttpPost("staff/scopes")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SchoolAdmin")]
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
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SchoolAdmin")]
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
}
