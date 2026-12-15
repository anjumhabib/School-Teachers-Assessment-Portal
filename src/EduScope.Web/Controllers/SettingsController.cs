using EduScope.Application.Common.Interfaces;
using EduScope.Contracts.Tenancy;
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
    public async Task<IActionResult> Index([FromQuery] Guid? schoolId, CancellationToken ct)
    {
        ViewBag.ActiveModule = "settings";
        ViewBag.Title = "System & School Settings — EduScope";

        var schools = await _apiClient.GetSchoolsAsync(null, ct);
        var targetSchool = (schoolId.HasValue && (User.IsInRole("PlatformAdmin") || User.IsInRole("Owner"))
            ? schools.FirstOrDefault(s => s.Id == schoolId.Value)
            : null)
            ?? (_tenantContext.SchoolId.HasValue
                ? schools.FirstOrDefault(s => s.Id == _tenantContext.SchoolId.Value)
                : null)
            ?? schools.FirstOrDefault();

        SchoolSettingsDto? settings = null;
        if (targetSchool != null)
        {
            settings = await _apiClient.GetSchoolSettingsAsync(targetSchool.Id, ct);
        }

        ViewBag.Schools = schools;
        ViewBag.Settings = settings;
        ViewBag.SchoolId = settings?.SchoolId ?? targetSchool?.Id;
        ViewBag.SchoolName = settings?.Name ?? targetSchool?.Name ?? "School";
        ViewBag.ApprovalMode = settings?.ApprovalMode ?? targetSchool?.ApprovalMode ?? "SingleTier";
        ViewBag.ObservationReleaseMode = settings?.ObservationReleaseMode ?? targetSchool?.ObservationReleaseMode ?? "AutoOnApproval";
        ViewBag.SuccessMessage = TempData["SuccessMessage"]?.ToString();
        ViewBag.ErrorMessage = TempData["ErrorMessage"]?.ToString();
        return View(settings);
    }

    [HttpPost("profile")]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal")]
    public async Task<IActionResult> UpdateProfile(
        [FromForm] Guid schoolId,
        [FromForm] string name,
        [FromForm] string? contactEmail,
        [FromForm] string? contactPhone,
        [FromForm] string? address,
        [FromForm] string timeZoneId,
        CancellationToken ct)
    {
        var result = await _apiClient.UpdateSchoolProfileAsync(
            schoolId,
            new UpdateSchoolProfileRequest(name, contactEmail, contactPhone, address, timeZoneId),
            ct);

        if (result != null && result.Success)
            TempData["SuccessMessage"] = "School profile and branding details updated.";
        else
            TempData["ErrorMessage"] = result?.Message ?? "Unable to update school profile.";

        return RedirectToAction(nameof(Index), new { schoolId });
    }

    [HttpPost("logo")]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal")]
    [RequestSizeLimit(2 * 1024 * 1024 + 64 * 1024)]
    public async Task<IActionResult> UploadLogo([FromForm] Guid schoolId, [FromForm] IFormFile? logoFile, CancellationToken ct)
    {
        if (logoFile == null || logoFile.Length == 0)
        {
            TempData["ErrorMessage"] = "Please select a PNG or JPG logo image.";
            return RedirectToAction(nameof(Index), new { schoolId });
        }

        await using var stream = logoFile.OpenReadStream();
        var result = await _apiClient.UploadSchoolLogoAsync(schoolId, stream, logoFile.FileName, logoFile.ContentType, ct);
        if (result != null && result.Success)
            TempData["SuccessMessage"] = "School logo updated for reports and exports.";
        else
            TempData["ErrorMessage"] = result?.Message ?? "Unable to upload school logo.";

        return RedirectToAction(nameof(Index), new { schoolId });
    }

    [HttpPost("logo/remove")]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal")]
    public async Task<IActionResult> RemoveLogo([FromForm] Guid schoolId, CancellationToken ct)
    {
        var result = await _apiClient.RemoveSchoolLogoAsync(schoolId, ct);
        if (result != null && result.Success)
            TempData["SuccessMessage"] = "School logo removed.";
        else
            TempData["ErrorMessage"] = result?.Message ?? "Unable to remove school logo.";

        return RedirectToAction(nameof(Index), new { schoolId });
    }

    [HttpGet("logo/{schoolId:guid}")]
    public async Task<IActionResult> GetLogo(Guid schoolId, CancellationToken ct)
    {
        var fileData = await _apiClient.DownloadSchoolLogoAsync(schoolId, ct);
        if (fileData == null) return NotFound();

        AttachmentsController.ApplySecureDownloadHeaders(Response);
        return File(fileData.Value.bytes, fileData.Value.contentType, fileData.Value.fileName);
    }

    [HttpPost("approval-policy")]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal")]
    public async Task<IActionResult> UpdateApprovalPolicy([FromForm] Guid schoolId, [FromForm] string approvalMode, CancellationToken ct)
    {
        var result = await _apiClient.UpdateSchoolApprovalPolicyAsync(schoolId, approvalMode, ct);
        if (result != null && result.Success)
            TempData["SuccessMessage"] = $"Approval policy updated to '{result.Data?.ApprovalMode ?? approvalMode}'.";
        else
            TempData["ErrorMessage"] = result?.Message ?? "Unable to update approval policy.";

        return RedirectToAction(nameof(Index), new { schoolId });
    }

    [HttpPost("release-policy")]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal")]
    public async Task<IActionResult> UpdateReleasePolicy([FromForm] Guid schoolId, [FromForm] string observationReleaseMode, CancellationToken ct)
    {
        var result = await _apiClient.UpdateSchoolReleasePolicyAsync(schoolId, observationReleaseMode, ct);
        if (result != null && result.Success)
            TempData["SuccessMessage"] = $"Observation release policy updated to '{result.Data?.ObservationReleaseMode ?? observationReleaseMode}'.";
        else
            TempData["ErrorMessage"] = result?.Message ?? "Unable to update observation release policy.";

        return RedirectToAction(nameof(Index), new { schoolId });
    }

    [HttpPost("deadlines-policy")]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal")]
    public async Task<IActionResult> UpdateDeadlinesPolicy(
        [FromForm] Guid schoolId,
        [FromForm] int defaultDueDaysOffset,
        [FromForm] string[]? workingDays,
        [FromForm] string? holidaysText,
        CancellationToken ct)
    {
        var holidays = string.IsNullOrWhiteSpace(holidaysText)
            ? Array.Empty<string>()
            : holidaysText.Split(new[] { '\r', '\n', ',' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var result = await _apiClient.UpdateSchoolDeadlinesPolicyAsync(
            schoolId,
            new UpdateSchoolDeadlinesPolicyRequest(defaultDueDaysOffset, workingDays ?? Array.Empty<string>(), holidays),
            ct);

        if (result != null && result.Success)
            TempData["SuccessMessage"] = "Deadlines and working-days policy updated for new assignments.";
        else
            TempData["ErrorMessage"] = result?.Message ?? "Unable to update deadlines policy.";

        return RedirectToAction(nameof(Index), new { schoolId });
    }

    [HttpPost("notification-policy")]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal")]
    public async Task<IActionResult> UpdateNotificationPolicy(
        [FromForm] Guid schoolId,
        [FromForm] bool enableDueTomorrowReminders,
        [FromForm] bool enableOverdueReminders,
        [FromForm] bool enableAcknowledgementReminders,
        [FromForm] bool enableCorrectiveActionReminders,
        [FromForm] int reminderLeadDays,
        [FromForm] int overdueEscalationDays,
        [FromForm] string escalationRecipientRole,
        CancellationToken ct)
    {
        var result = await _apiClient.UpdateSchoolNotificationPolicyAsync(
            schoolId,
            new UpdateSchoolNotificationPolicyRequest(
                enableDueTomorrowReminders,
                enableOverdueReminders,
                enableAcknowledgementReminders,
                enableCorrectiveActionReminders,
                reminderLeadDays,
                overdueEscalationDays,
                escalationRecipientRole),
            ct);

        if (result != null && result.Success)
            TempData["SuccessMessage"] = "Notification and reminder settings updated.";
        else
            TempData["ErrorMessage"] = result?.Message ?? "Unable to update notification settings.";

        return RedirectToAction(nameof(Index), new { schoolId });
    }
}
