using EduScope.Contracts.Templates;
using EduScope.Domain.Enums;
using EduScope.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduScope.Web.Controllers;

[Route("templates")]
[Authorize]
public class TemplatesController : Controller
{
    private readonly IEduScopeApiClient _apiClient;
    private readonly ILogger<TemplatesController> _logger;

    public TemplatesController(
        IEduScopeApiClient apiClient,
        ILogger<TemplatesController> logger)
    {
        _apiClient = apiClient;
        _logger = logger;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index([FromQuery] string? type, CancellationToken ct)
    {
        ViewBag.ActiveModule = "templates";
        ViewBag.Title = "Assessment Template Builder & Rubrics — EduScope";

        TemplateType? templateType = null;
        if (!string.IsNullOrWhiteSpace(type) && Enum.TryParse<TemplateType>(type, true, out var parsedType))
        {
            templateType = parsedType;
        }

        var templates = await _apiClient.GetTemplatesAsync(type: templateType, cancellationToken: ct);
        ViewBag.SelectedType = type;
        return View(templates);
    }

    [HttpPost("create")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SchoolAdmin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([FromForm] CreateTemplateRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.Code))
        {
            TempData["ErrorMessage"] = "Template Name and Code are required.";
            return RedirectToAction(nameof(Index));
        }

        var response = await _apiClient.CreateTemplateAsync(request, ct);
        if (response?.Success == true && response.Data != null)
        {
            TempData["SuccessMessage"] = $"Template '{response.Data.Name}' ({response.Data.Code}) created successfully.";
            return RedirectToAction(nameof(Builder), new { id = response.Data.Id });
        }

        TempData["ErrorMessage"] = response?.Message ?? "Failed to create assessment template.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("{id}/update")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SchoolAdmin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Update(Guid id, [FromForm] UpdateTemplateRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            TempData["ErrorMessage"] = "Template Name is required.";
            return RedirectToAction(nameof(Index));
        }

        // Robust boolean parsing for form submissions where unchecked checkbox is omitted or submits hidden "false"
        if (Request.HasFormContentType && Request.Form.ContainsKey("IsActive"))
        {
            var activeValues = Request.Form["IsActive"].ToString();
            request.IsActive = activeValues.Split(',').Any(v => bool.TryParse(v.Trim(), out var b) && b);
        }
        else
        {
            request.IsActive = false;
        }

        var response = await _apiClient.UpdateTemplateAsync(id, request, ct);
        if (response?.Success == true)
        {
            TempData["SuccessMessage"] = $"Template '{request.Name}' updated successfully.";
        }
        else
        {
            TempData["ErrorMessage"] = response?.Message ?? "Failed to update template.";
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost("{id}/archive")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SchoolAdmin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Archive(Guid id, CancellationToken ct)
    {
        var success = await _apiClient.ArchiveTemplateAsync(id, ct);
        if (success)
        {
            TempData["SuccessMessage"] = "Template archived successfully. It has been deactivated for future assignments while preserving historical data.";
        }
        else
        {
            TempData["ErrorMessage"] = "Failed to archive template.";
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpGet("{id}/builder")]
    [HttpGet("{id}/edit")]
    public async Task<IActionResult> Builder(Guid id, [FromQuery] Guid? versionId, CancellationToken ct)
    {
        ViewBag.ActiveModule = "templates";

        var template = await _apiClient.GetTemplateByIdAsync(id, ct);
        if (template == null)
        {
            TempData["ErrorMessage"] = $"Template with ID '{id}' was not found.";
            return RedirectToAction(nameof(Index));
        }

        var versions = await _apiClient.GetTemplateVersionsAsync(id, ct);
        TemplateVersionDto? activeVersion = null;

        if (versionId.HasValue)
        {
            activeVersion = await _apiClient.GetTemplateVersionDetailsAsync(id, versionId.Value, ct);
        }
        else
        {
            // Default to draft if available, else latest version
            var draft = versions.FirstOrDefault(v => v.Status == TemplateStatus.Draft);
            if (draft != null)
            {
                activeVersion = await _apiClient.GetTemplateVersionDetailsAsync(id, draft.Id, ct);
            }
            else if (versions.Count > 0)
            {
                activeVersion = await _apiClient.GetTemplateVersionDetailsAsync(id, versions[0].Id, ct);
            }
        }

        ViewBag.Template = template;
        ViewBag.Versions = versions;
        ViewBag.ActiveVersion = activeVersion;
        ViewBag.Title = $"Builder: {template.Name} ({template.Code}) — EduScope";

        return View(activeVersion);
    }

    [HttpPost("{id}/criteria/create")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SchoolAdmin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateCriterion(
        Guid id,
        [FromForm] Guid versionId,
        [FromForm] CreateCriterionRequest request,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Title))
        {
            TempData["ErrorMessage"] = "Criterion title is required.";
            return RedirectToAction(nameof(Builder), new { id, versionId });
        }

        var response = await _apiClient.AddCriterionAsync(id, versionId, request, ct);
        if (response?.Success == true)
        {
            TempData["SuccessMessage"] = $"Criterion '{request.Title}' added successfully.";
        }
        else
        {
            TempData["ErrorMessage"] = response?.Message ?? "Failed to add criterion.";
        }

        return RedirectToAction(nameof(Builder), new { id, versionId });
    }

    [HttpPost("{id}/criteria/{criterionId}/update")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SchoolAdmin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateCriterion(
        Guid id,
        Guid criterionId,
        [FromForm] Guid versionId,
        [FromForm] UpdateCriterionRequest request,
        CancellationToken ct)
    {
        var response = await _apiClient.UpdateCriterionAsync(id, versionId, criterionId, request, ct);
        if (response?.Success == true)
        {
            TempData["SuccessMessage"] = $"Criterion '{request.Title}' updated successfully.";
        }
        else
        {
            TempData["ErrorMessage"] = response?.Message ?? "Failed to update criterion.";
        }

        return RedirectToAction(nameof(Builder), new { id, versionId });
    }

    [HttpPost("{id}/criteria/{criterionId}/delete")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SchoolAdmin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteCriterion(
        Guid id,
        Guid criterionId,
        [FromForm] Guid versionId,
        CancellationToken ct)
    {
        var success = await _apiClient.DeleteCriterionAsync(id, versionId, criterionId, ct);
        if (success)
        {
            TempData["SuccessMessage"] = "Criterion and its sub-criteria were deleted successfully.";
        }
        else
        {
            TempData["ErrorMessage"] = "Failed to delete criterion. Check if the version is already published.";
        }

        return RedirectToAction(nameof(Builder), new { id, versionId });
    }

    [HttpPost("{id}/criteria/{criterionId}/move")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SchoolAdmin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MoveCriterion(
        Guid id,
        Guid criterionId,
        [FromForm] Guid versionId,
        [FromForm] MoveCriterionRequest request,
        CancellationToken ct)
    {
        var success = await _apiClient.MoveCriterionAsync(id, versionId, criterionId, request, ct);
        if (!success)
        {
            TempData["ErrorMessage"] = "Could not move criterion.";
        }

        return RedirectToAction(nameof(Builder), new { id, versionId });
    }

    [HttpPost("{id:guid}/versions/{versionId:guid}/hierarchy")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SchoolAdmin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveHierarchy(
        Guid id,
        Guid versionId,
        [FromBody] SaveTemplateHierarchyRequest request,
        CancellationToken ct)
    {
        var response = await _apiClient.SaveTemplateHierarchyAsync(id, versionId, request, ct);
        if (response != null && response.Success)
        {
            return Ok(new { success = true, message = "Rubric arrangement saved successfully.", data = response.Data });
        }
        return BadRequest(new { success = false, message = response?.Message ?? "Failed to save rubric arrangement." });
    }

    [HttpPost("{id}/publish")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SchoolAdmin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> PublishVersion(
        Guid id,
        [FromForm] Guid versionId,
        [FromForm] PublishTemplateVersionRequest request,
        CancellationToken ct)
    {
        var response = await _apiClient.PublishTemplateVersionAsync(id, versionId, request, ct);
        if (response?.Success == true)
        {
            TempData["SuccessMessage"] = $"Template version {response.Data?.VersionNumber} has been published successfully and is now immutable!";
        }
        else
        {
            TempData["ErrorMessage"] = response?.Message ?? "Failed to publish template version.";
        }

        return RedirectToAction(nameof(Builder), new { id, versionId });
    }

    [HttpPost("{id}/new-version")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SchoolAdmin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateNewVersion(
        Guid id,
        [FromForm] CreateNewVersionRequest request,
        CancellationToken ct)
    {
        var response = await _apiClient.CreateNewTemplateVersionAsync(id, request, ct);
        if (response?.Success == true && response.Data != null)
        {
            TempData["SuccessMessage"] = $"Draft Version {response.Data.VersionNumber} created successfully.";
            return RedirectToAction(nameof(Builder), new { id, versionId = response.Data.Id });
        }

        TempData["ErrorMessage"] = response?.Message ?? "Failed to create new draft version.";
        return RedirectToAction(nameof(Builder), new { id });
    }

    [HttpPost("preview-calculate")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> PreviewCalculate(
        [FromBody] ScoreCalculationPreviewRequest request,
        CancellationToken ct)
    {
        var result = await _apiClient.PreviewCalculateScoreAsync(request, ct);
        if (result != null)
        {
            return Json(new { success = true, data = result });
        }
        return BadRequest(new { success = false, message = "Failed to calculate preview score." });
    }

    [HttpGet("{id}/preview")]
    public async Task<IActionResult> Preview(Guid id, [FromQuery] Guid? versionId, CancellationToken ct)
    {
        ViewBag.ActiveModule = "templates";

        var template = await _apiClient.GetTemplateByIdAsync(id, ct);
        if (template == null)
        {
            TempData["ErrorMessage"] = $"Template with ID '{id}' was not found.";
            return RedirectToAction(nameof(Index));
        }

        TemplateVersionDto? version = null;
        if (versionId.HasValue)
        {
            version = await _apiClient.GetTemplateVersionDetailsAsync(id, versionId.Value, ct);
        }
        else
        {
            version = await _apiClient.GetPublishedTemplateVersionAsync(id, ct);
            if (version == null)
            {
                var versions = await _apiClient.GetTemplateVersionsAsync(id, ct);
                if (versions.Count > 0)
                {
                    version = await _apiClient.GetTemplateVersionDetailsAsync(id, versions[0].Id, ct);
                }
            }
        }

        ViewBag.Template = template;
        ViewBag.Version = version;
        ViewBag.Title = $"Preview: {template.Name} ({template.Code}) — EduScope";

        return View(version);
    }
}
