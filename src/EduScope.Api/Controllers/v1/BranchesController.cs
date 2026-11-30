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
public class BranchesController : ControllerBase
{
    private readonly ISchoolBranchService _schoolBranchService;
    private readonly ICurrentTenantContext _tenantContext;

    public BranchesController(
        ISchoolBranchService schoolBranchService,
        ICurrentTenantContext tenantContext)
    {
        _schoolBranchService = schoolBranchService;
        _tenantContext = tenantContext;
    }

    [HttpGet]
    public async Task<IActionResult> GetBranches([FromQuery] Guid? schoolId, [FromQuery] Guid? tenantId, CancellationToken cancellationToken)
    {
        var branches = await _schoolBranchService.GetBranchesAsync(schoolId, tenantId, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<BranchDto>>.Ok(branches));
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetBranchById(Guid id, CancellationToken cancellationToken)
    {
        var branch = await _schoolBranchService.GetBranchByIdAsync(id, cancellationToken);
        if (branch == null)
        {
            return NotFound(ApiResponse<object>.Fail($"Branch with ID '{id}' was not found."));
        }

        return Ok(ApiResponse<BranchDto>.Ok(branch));
    }

    [HttpPost]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal")]
    public async Task<IActionResult> CreateBranch([FromBody] CreateBranchRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var effectiveTenantId = _tenantContext.IsPlatformAdmin ? request.TenantId : _tenantContext.TenantId;
            var validatedRequest = request with { TenantId = effectiveTenantId };

            var branch = await _schoolBranchService.CreateBranchAsync(validatedRequest, cancellationToken);
            return CreatedAtAction(nameof(GetBranchById), new { id = branch.Id }, ApiResponse<BranchDto>.Ok(branch, "Branch created successfully."));
        }
        catch (QuotaExceededException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<object>.Fail(ex.Message));
        }
        catch (SubscriptionSuspendedException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<object>.Fail(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message));
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<object>.Fail(ex.Message));
        }
    }

    [HttpPut("{id}")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal")]
    public async Task<IActionResult> UpdateBranch(Guid id, [FromBody] UpdateBranchRequest request, CancellationToken cancellationToken)
    {
        var updated = await _schoolBranchService.UpdateBranchAsync(id, request, cancellationToken);
        if (updated == null)
        {
            return NotFound(ApiResponse<object>.Fail($"Branch with ID '{id}' was not found."));
        }

        return Ok(ApiResponse<BranchDto>.Ok(updated, "Branch updated successfully."));
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = "PlatformAdmin,Owner")]
    public async Task<IActionResult> DeleteBranch(Guid id, CancellationToken cancellationToken)
    {
        var deleted = await _schoolBranchService.DeleteBranchAsync(id, cancellationToken);
        if (!deleted)
        {
            return NotFound(ApiResponse<object>.Fail($"Branch with ID '{id}' was not found."));
        }

        return Ok(ApiResponse<bool>.Ok(true, "Branch archived successfully."));
    }
}
