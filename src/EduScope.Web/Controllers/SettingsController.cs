using EduScope.Application.Common.Interfaces;
using EduScope.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduScope.Web.Controllers;

[Route("settings")]
[Authorize(Roles = "PlatformAdmin,Owner,Principal,SchoolAdmin")]
public class SettingsController : Controller
{
    private readonly IEduScopeApiClient _apiClient;
    private readonly ICurrentTenantContext _tenantContext;

    public SettingsController(IEduScopeApiClient apiClient, ICurrentTenantContext tenantContext)
    {
        _apiClient = apiClient;
        _tenantContext = tenantContext;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        ViewBag.ActiveModule = "settings";
        ViewBag.Title = "System & School Settings — EduScope";

        var schools = await _apiClient.GetSchoolsAsync(null, ct);
        var activeSchool = (_tenantContext.SchoolId.HasValue
            ? schools.FirstOrDefault(s => s.Id == _tenantContext.SchoolId.Value)
            : null) ?? schools.FirstOrDefault();

        ViewBag.SchoolId = activeSchool?.Id;
        ViewBag.SchoolName = activeSchool?.Name ?? "School";
        ViewBag.ApprovalMode = activeSchool?.ApprovalMode ?? "SingleTier";
        ViewBag.ObservationReleaseMode = activeSchool?.ObservationReleaseMode ?? "AutoOnApproval";
        ViewBag.SuccessMessage = TempData["SuccessMessage"]?.ToString();
        ViewBag.ErrorMessage = TempData["ErrorMessage"]?.ToString();
        return View();
    }

    [HttpPost("approval-policy")]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal")]
    public async Task<IActionResult> UpdateApprovalPolicy([FromForm] Guid schoolId, [FromForm] string approvalMode, CancellationToken ct)
    {
        var result = await _apiClient.UpdateSchoolApprovalPolicyAsync(schoolId, approvalMode, ct);
        if (result != null && result.Success)
        {
            TempData["SuccessMessage"] = $"Approval policy updated to '{result.Data?.ApprovalMode ?? approvalMode}'.";
        }
        else
        {
            TempData["ErrorMessage"] = result?.Message ?? "Unable to update approval policy.";
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("release-policy")]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal")]
    public async Task<IActionResult> UpdateReleasePolicy([FromForm] Guid schoolId, [FromForm] string observationReleaseMode, CancellationToken ct)
    {
        var result = await _apiClient.UpdateSchoolReleasePolicyAsync(schoolId, observationReleaseMode, ct);
        if (result != null && result.Success)
        {
            TempData["SuccessMessage"] = $"Observation release policy updated to '{result.Data?.ObservationReleaseMode ?? observationReleaseMode}'.";
        }
        else
        {
            TempData["ErrorMessage"] = result?.Message ?? "Unable to update observation release policy.";
        }
        return RedirectToAction(nameof(Index));
    }
}
