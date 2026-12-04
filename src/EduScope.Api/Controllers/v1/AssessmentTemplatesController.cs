using System.Security.Claims;
using EduScope.Application.Common.Interfaces;
using EduScope.Application.Interfaces;
using EduScope.Contracts.Common;
using EduScope.Contracts.Templates;
using EduScope.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduScope.Api.Controllers.v1;

[Authorize]
[ApiController]
[Route("api/v1/assessment-templates")]
public class AssessmentTemplatesController : ControllerBase
{
    private readonly ITemplateService _templateService;
    private readonly ICurrentTenantContext _tenantContext;

    public AssessmentTemplatesController(
        ITemplateService templateService,
        ICurrentTenantContext tenantContext)
    {
        _templateService = templateService;
        _tenantContext = tenantContext;
    }

    [HttpGet]
    public async Task<IActionResult> GetTemplates(
        [FromQuery] Guid? schoolId,
        [FromQuery] Guid? branchId,
        [FromQuery] TemplateType? type,
        CancellationToken ct)
    {
        var tenantId = _tenantContext.TenantId;
        var templates = await _templateService.GetTemplatesAsync(tenantId, schoolId, branchId, type, ct);
        return Ok(ApiResponse<IReadOnlyList<AssessmentTemplateDto>>.Ok(templates));
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetTemplateById(Guid id, CancellationToken ct)
    {
        var template = await _templateService.GetTemplateByIdAsync(id, ct);
        if (template == null)
        {
            return NotFound(ApiResponse<object>.Fail($"Assessment template with ID '{id}' was not found."));
        }
        return Ok(ApiResponse<AssessmentTemplateDto>.Ok(template));
    }

    [HttpPost]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SchoolAdmin")]
    public async Task<IActionResult> CreateTemplate(
        [FromBody] CreateTemplateRequest request,
        CancellationToken ct)
    {
        try
        {
            var tenantId = _tenantContext.TenantId;
            var userEmail = _tenantContext.UserEmail ?? "system@eduscope.local";
            var template = await _templateService.CreateTemplateAsync(tenantId, request, userEmail, ct);
            return CreatedAtAction(nameof(GetTemplateById), new { id = template.Id }, ApiResponse<AssessmentTemplateDto>.Ok(template, "Assessment template created successfully with initial Draft Version 1."));
        }
        catch (Exception ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message));
        }
    }

    [HttpPut("{id}")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SchoolAdmin")]
    public async Task<IActionResult> UpdateTemplate(
        Guid id,
        [FromBody] UpdateTemplateRequest request,
        CancellationToken ct)
    {
        try
        {
            var template = await _templateService.UpdateTemplateAsync(id, request, ct);
            return Ok(ApiResponse<AssessmentTemplateDto>.Ok(template, "Assessment template updated successfully."));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ApiResponse<object>.Fail(ex.Message));
        }
        catch (Exception ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message));
        }
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SchoolAdmin")]
    public async Task<IActionResult> ArchiveTemplate(Guid id, CancellationToken ct)
    {
        var result = await _templateService.ArchiveTemplateAsync(id, ct);
        if (!result)
        {
            return NotFound(ApiResponse<object>.Fail($"Assessment template with ID '{id}' was not found."));
        }
        return Ok(ApiResponse<bool>.Ok(true, "Template and all associated versions archived."));
    }

    [HttpGet("{id}/versions")]
    public async Task<IActionResult> GetVersions(Guid id, CancellationToken ct)
    {
        var versions = await _templateService.GetVersionsAsync(id, ct);
        return Ok(ApiResponse<IReadOnlyList<TemplateVersionDto>>.Ok(versions));
    }

    [HttpGet("{id}/versions/{versionId}")]
    public async Task<IActionResult> GetVersionDetails(Guid id, Guid versionId, CancellationToken ct)
    {
        var version = await _templateService.GetVersionDetailsAsync(versionId, ct);
        if (version == null)
        {
            return NotFound(ApiResponse<object>.Fail($"Template version with ID '{versionId}' was not found."));
        }
        return Ok(ApiResponse<TemplateVersionDto>.Ok(version));
    }

    [HttpGet("{id}/published-version")]
    public async Task<IActionResult> GetCurrentPublishedVersion(Guid id, CancellationToken ct)
    {
        var version = await _templateService.GetCurrentPublishedVersionAsync(id, ct);
        if (version == null)
        {
            return NotFound(ApiResponse<object>.Fail($"Template with ID '{id}' does not have an active published version."));
        }
        return Ok(ApiResponse<TemplateVersionDto>.Ok(version));
    }

    [HttpPost("{id}/versions/{versionId}/publish")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SchoolAdmin")]
    public async Task<IActionResult> PublishVersion(
        Guid id,
        Guid versionId,
        [FromBody] PublishTemplateVersionRequest request,
        CancellationToken ct)
    {
        try
        {
            var userId = _tenantContext.UserId ?? Guid.Empty;
            var userEmail = _tenantContext.UserEmail ?? "system@eduscope.local";
            var published = await _templateService.PublishVersionAsync(versionId, request, userId, userEmail, ct);
            return Ok(ApiResponse<TemplateVersionDto>.Ok(published, $"Template Version {published.VersionNumber} published successfully and is now immutable."));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ApiResponse<object>.Fail(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message));
        }
        catch (Exception ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message));
        }
    }

    [HttpPost("{id}/versions")]
    [HttpPost("{id}/versions/new-version")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SchoolAdmin")]
    public async Task<IActionResult> CreateNewVersion(
        Guid id,
        [FromBody] CreateNewVersionRequest request,
        CancellationToken ct)
    {
        try
        {
            var userEmail = _tenantContext.UserEmail;
            if (string.IsNullOrWhiteSpace(userEmail))
            {
                return Unauthorized(ApiResponse<object>.Fail("Authenticated user identity is required to create a template version."));
            }
            var newVer = await _templateService.CreateNewDraftVersionAsync(id, request, userEmail, ct);
            return Ok(ApiResponse<TemplateVersionDto>.Ok(newVer, $"Draft Version {newVer.VersionNumber} created successfully."));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ApiResponse<object>.Fail(ex.Message));
        }
        catch (Exception ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message));
        }
    }

    [HttpPost("{id}/versions/{versionId}/criteria")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SchoolAdmin")]
    public async Task<IActionResult> AddCriterion(
        Guid id,
        Guid versionId,
        [FromBody] CreateCriterionRequest request,
        CancellationToken ct)
    {
        try
        {
            var criterion = await _templateService.AddCriterionAsync(versionId, request, ct);
            return Ok(ApiResponse<TemplateCriterionDto>.Ok(criterion, "Criterion added successfully."));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ApiResponse<object>.Fail(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message));
        }
        catch (Exception ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message));
        }
    }

    [HttpPut("{id}/versions/{versionId}/criteria/{criterionId}")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SchoolAdmin")]
    public async Task<IActionResult> UpdateCriterion(
        Guid id,
        Guid versionId,
        Guid criterionId,
        [FromBody] UpdateCriterionRequest request,
        CancellationToken ct)
    {
        try
        {
            var criterion = await _templateService.UpdateCriterionAsync(criterionId, request, ct);
            return Ok(ApiResponse<TemplateCriterionDto>.Ok(criterion, "Criterion updated successfully."));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ApiResponse<object>.Fail(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message));
        }
        catch (Exception ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message));
        }
    }

    [HttpDelete("{id}/versions/{versionId}/criteria/{criterionId}")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SchoolAdmin")]
    public async Task<IActionResult> DeleteCriterion(
        Guid id,
        Guid versionId,
        Guid criterionId,
        CancellationToken ct)
    {
        try
        {
            var success = await _templateService.DeleteCriterionAsync(criterionId, ct);
            if (!success)
            {
                return NotFound(ApiResponse<object>.Fail($"Criterion with ID '{criterionId}' was not found."));
            }
            return Ok(ApiResponse<bool>.Ok(true, "Criterion and any child criteria deleted successfully."));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message));
        }
        catch (Exception ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message));
        }
    }

    [HttpPost("{id}/versions/{versionId}/criteria/{criterionId}/move")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SchoolAdmin")]
    public async Task<IActionResult> MoveCriterion(
        Guid id,
        Guid versionId,
        Guid criterionId,
        [FromBody] MoveCriterionRequest request,
        CancellationToken ct)
    {
        try
        {
            var success = await _templateService.MoveCriterionAsync(criterionId, request, ct);
            if (!success)
            {
                return BadRequest(ApiResponse<object>.Fail("Could not reorder criterion. Ensure it is not already at the boundary."));
            }
            return Ok(ApiResponse<bool>.Ok(true, "Criterion reordered successfully."));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message));
        }
        catch (Exception ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message));
        }
    }

    [HttpPut("{id:guid}/versions/{versionId:guid}/hierarchy")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SchoolAdmin")]
    public async Task<IActionResult> SaveHierarchy(
        Guid id,
        Guid versionId,
        [FromBody] SaveTemplateHierarchyRequest request,
        CancellationToken ct)
    {
        try
        {
            var updated = await _templateService.SaveHierarchyAsync(id, versionId, request, ct);
            return Ok(ApiResponse<TemplateVersionDto>.Ok(updated, "Rubric hierarchy saved successfully."));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ApiResponse<object>.Fail(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message));
        }
    }

    [HttpPost("preview-calculate")]
    public async Task<IActionResult> PreviewCalculateScore(
        [FromBody] ScoreCalculationPreviewRequest request,
        CancellationToken ct)
    {
        try
        {
            var result = await _templateService.PreviewCalculateScoreAsync(request, ct);
            return Ok(ApiResponse<ScoreCalculationPreviewResponse>.Ok(result));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ApiResponse<object>.Fail(ex.Message));
        }
        catch (Exception ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message));
        }
    }
}
