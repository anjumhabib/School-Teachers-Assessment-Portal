using EduScope.Application.Common.Exceptions;
using EduScope.Application.Common.Interfaces;
using EduScope.Application.Interfaces;
using EduScope.Contracts.Common;
using EduScope.Contracts.Tenancy;
using EduScope.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EduScope.Api.Controllers.v1;

[Authorize]
[ApiController]
[Route("api/v1/[controller]")]
public class SchoolsController : ControllerBase
{
    private readonly ISchoolBranchService _schoolBranchService;
    private readonly ICurrentTenantContext _tenantContext;
    private readonly IFileStorageService _fileStorageService;
    private readonly EduScopeDbContext _context;

    public SchoolsController(
        ISchoolBranchService schoolBranchService,
        ICurrentTenantContext tenantContext,
        IFileStorageService fileStorageService,
        EduScopeDbContext context)
    {
        _schoolBranchService = schoolBranchService;
        _tenantContext = tenantContext;
        _fileStorageService = fileStorageService;
        _context = context;
    }

    [HttpGet]
    public async Task<IActionResult> GetSchools([FromQuery] Guid? tenantId, CancellationToken cancellationToken)
    {
        var schools = await _schoolBranchService.GetSchoolsAsync(tenantId, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<SchoolDto>>.Ok(schools));
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetSchoolById(Guid id, CancellationToken cancellationToken)
    {
        var school = await _schoolBranchService.GetSchoolByIdAsync(id, cancellationToken);
        if (school == null)
        {
            return NotFound(ApiResponse<object>.Fail($"School with ID '{id}' was not found."));
        }

        return Ok(ApiResponse<SchoolDto>.Ok(school));
    }

    [HttpPost]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal")]
    public async Task<IActionResult> CreateSchool([FromBody] CreateSchoolRequest request, CancellationToken cancellationToken)
    {
        try
        {
            // If caller is not platform admin, enforce their own tenant
            var effectiveTenantId = _tenantContext.IsPlatformAdmin ? request.TenantId : _tenantContext.TenantId;
            var validatedRequest = request with { TenantId = effectiveTenantId };

            var school = await _schoolBranchService.CreateSchoolAsync(validatedRequest, cancellationToken);
            return CreatedAtAction(nameof(GetSchoolById), new { id = school.Id }, ApiResponse<SchoolDto>.Ok(school, "School created successfully."));
        }
        catch (QuotaExceededException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<object>.Fail(ex.Message));
        }
        catch (SubscriptionSuspendedException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<object>.Fail(ex.Message));
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<object>.Fail(ex.Message));
        }
    }

    [HttpPut("{id}")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal")]
    public async Task<IActionResult> UpdateSchool(Guid id, [FromBody] UpdateSchoolRequest request, CancellationToken cancellationToken)
    {
        var updated = await _schoolBranchService.UpdateSchoolAsync(id, request, cancellationToken);
        if (updated == null)
        {
            return NotFound(ApiResponse<object>.Fail($"School with ID '{id}' was not found."));
        }

        return Ok(ApiResponse<SchoolDto>.Ok(updated, "School updated successfully."));
    }

    [HttpPut("{id:guid}/approval-policy")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal")]
    public async Task<IActionResult> UpdateSchoolApprovalPolicy(Guid id, [FromBody] UpdateSchoolApprovalPolicyRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var updated = await _schoolBranchService.UpdateSchoolApprovalPolicyAsync(id, request, cancellationToken);
            if (updated == null)
            {
                return NotFound(ApiResponse<object>.Fail($"School with ID '{id}' was not found."));
            }

            return Ok(ApiResponse<SchoolDto>.Ok(updated, $"School approval policy updated to '{updated.ApprovalMode}'."));
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<object>.Fail(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message));
        }
    }

    [HttpPut("{id:guid}/release-policy")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal")]
    public async Task<IActionResult> UpdateSchoolReleasePolicy(Guid id, [FromBody] UpdateSchoolReleasePolicyRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var updated = await _schoolBranchService.UpdateSchoolReleasePolicyAsync(id, request, cancellationToken);
            if (updated == null)
            {
                return NotFound(ApiResponse<object>.Fail($"School with ID '{id}' was not found."));
            }

            return Ok(ApiResponse<SchoolDto>.Ok(updated, $"School observation release policy updated to '{updated.ObservationReleaseMode}'."));
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<object>.Fail(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message));
        }
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = "PlatformAdmin,Owner")]
    public async Task<IActionResult> DeleteSchool(Guid id, CancellationToken cancellationToken)
    {
        var deleted = await _schoolBranchService.DeleteSchoolAsync(id, cancellationToken);
        if (!deleted)
        {
            return NotFound(ApiResponse<object>.Fail($"School with ID '{id}' was not found."));
        }

        return Ok(ApiResponse<bool>.Ok(true, "School archived successfully."));
    }

    [HttpGet("{id:guid}/settings")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,SchoolAdmin")]
    public async Task<IActionResult> GetSchoolSettings(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            var settings = await _schoolBranchService.GetSchoolSettingsAsync(id, cancellationToken);
            if (settings == null)
                return NotFound(ApiResponse<object>.Fail($"School with ID '{id}' was not found."));

            return Ok(ApiResponse<SchoolSettingsDto>.Ok(settings));
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<object>.Fail(ex.Message));
        }
    }

    [HttpPut("{id:guid}/profile")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal")]
    public async Task<IActionResult> UpdateSchoolProfile(Guid id, [FromBody] UpdateSchoolProfileRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var updated = await _schoolBranchService.UpdateSchoolProfileAsync(id, request, cancellationToken);
            if (updated == null)
                return NotFound(ApiResponse<object>.Fail($"School with ID '{id}' was not found."));

            return Ok(ApiResponse<SchoolSettingsDto>.Ok(updated, "School profile and branding updated."));
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<object>.Fail(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message));
        }
    }

    [HttpPost("{id:guid}/logo")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal")]
    [RequestSizeLimit(2 * 1024 * 1024 + 64 * 1024)]
    public async Task<IActionResult> UploadSchoolLogo(Guid id, IFormFile? file, CancellationToken cancellationToken)
    {
        if (file == null || file.Length == 0)
            return BadRequest(ApiResponse<object>.Fail("Please choose a PNG or JPG logo image."));

        try
        {
            // Verify edit permission before storing file
            var current = await _schoolBranchService.GetSchoolSettingsAsync(id, cancellationToken);
            if (current == null)
                return NotFound(ApiResponse<object>.Fail($"School with ID '{id}' was not found."));
            if (!current.CanEdit)
                return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<object>.Fail("You do not have permission to update this school's logo."));

            await using var stream = file.OpenReadStream();
            var uploaded = await _fileStorageService.SaveFileAsync(
                current.TenantId,
                current.SchoolId,
                null,
                _tenantContext.UserId,
                _tenantContext.UserEmail,
                file.FileName,
                file.ContentType,
                stream,
                "SchoolLogo",
                current.SchoolId,
                cancellationToken);

            var updated = await _schoolBranchService.UpdateSchoolLogoAsync(id, uploaded.FileId, cancellationToken);
            return Ok(ApiResponse<SchoolSettingsDto>.Ok(updated!, "School logo updated."));
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<object>.Fail(ex.Message));
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message));
        }
    }

    [HttpDelete("{id:guid}/logo")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal")]
    public async Task<IActionResult> RemoveSchoolLogo(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            var updated = await _schoolBranchService.RemoveSchoolLogoAsync(id, cancellationToken);
            if (updated == null)
                return NotFound(ApiResponse<object>.Fail($"School with ID '{id}' was not found."));

            return Ok(ApiResponse<SchoolSettingsDto>.Ok(updated, "School logo removed."));
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<object>.Fail(ex.Message));
        }
    }

    [HttpGet("{id:guid}/logo")]
    public async Task<IActionResult> GetSchoolLogo(Guid id, CancellationToken cancellationToken)
    {
        var school = await _context.Schools.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(s => s.Id == id && !s.IsDeleted)
            .Select(s => new { s.Id, s.TenantId, s.LogoFileId })
            .FirstOrDefaultAsync(cancellationToken);

        if (school == null || !school.LogoFileId.HasValue || _tenantContext.TenantId != school.TenantId)
            return NotFound();

        var fileData = await _fileStorageService.GetAuthorizedFileAsync(school.LogoFileId.Value, cancellationToken);
        if (fileData == null)
            return NotFound();

        AttachmentsController.ApplySecureDownloadHeaders(Response);
        return File(fileData.Value.stream, fileData.Value.contentType, fileData.Value.fileName);
    }

    [HttpPut("{id:guid}/deadlines-policy")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal")]
    public async Task<IActionResult> UpdateSchoolDeadlinesPolicy(Guid id, [FromBody] UpdateSchoolDeadlinesPolicyRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var updated = await _schoolBranchService.UpdateSchoolDeadlinesPolicyAsync(id, request, cancellationToken);
            if (updated == null)
                return NotFound(ApiResponse<object>.Fail($"School with ID '{id}' was not found."));

            return Ok(ApiResponse<SchoolSettingsDto>.Ok(updated, "Deadlines and working-days policy updated."));
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<object>.Fail(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message));
        }
    }

    [HttpPut("{id:guid}/notification-policy")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal")]
    public async Task<IActionResult> UpdateSchoolNotificationPolicy(Guid id, [FromBody] UpdateSchoolNotificationPolicyRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var updated = await _schoolBranchService.UpdateSchoolNotificationPolicyAsync(id, request, cancellationToken);
            if (updated == null)
                return NotFound(ApiResponse<object>.Fail($"School with ID '{id}' was not found."));

            return Ok(ApiResponse<SchoolSettingsDto>.Ok(updated, "Notification and reminder settings updated."));
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<object>.Fail(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message));
        }
    }
}
