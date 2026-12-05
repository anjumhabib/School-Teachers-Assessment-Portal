using EduScope.Application.Common.Exceptions;
using EduScope.Application.Common.Interfaces;
using EduScope.Application.Interfaces;
using EduScope.Contracts.Common;
using EduScope.Contracts.Tenancy;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduScope.Api.Controllers.v1;

[Authorize]
[ApiController]
[Route("api/v1/[controller]")]
public class SchoolsController : ControllerBase
{
    private readonly ISchoolBranchService _schoolBranchService;
    private readonly ICurrentTenantContext _tenantContext;

    public SchoolsController(
        ISchoolBranchService schoolBranchService,
        ICurrentTenantContext tenantContext)
    {
        _schoolBranchService = schoolBranchService;
        _tenantContext = tenantContext;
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
}
