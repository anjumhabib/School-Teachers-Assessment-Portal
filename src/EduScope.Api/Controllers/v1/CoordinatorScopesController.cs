using EduScope.Application.Common.Interfaces;
using EduScope.Application.Interfaces;
using EduScope.Contracts.Common;
using EduScope.Contracts.Staff;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduScope.Api.Controllers.v1;

[Authorize]
[ApiController]
[Route("api/v1/[controller]")]
public class CoordinatorScopesController : ControllerBase
{
    private readonly ICoordinatorScopeService _scopeService;
    private readonly ICurrentTenantContext _tenantContext;

    public CoordinatorScopesController(
        ICoordinatorScopeService scopeService,
        ICurrentTenantContext tenantContext)
    {
        _scopeService = scopeService;
        _tenantContext = tenantContext;
    }

    [HttpGet("summary/{userId}")]
    public async Task<IActionResult> GetCoordinatorScopeSummary(Guid userId, [FromQuery] Guid? branchId, CancellationToken cancellationToken)
    {
        if (!CanInspectUserScope(userId))
            return Forbid();

        try
        {
            var summary = await _scopeService.GetCoordinatorScopeSummaryAsync(userId, branchId, cancellationToken);
            return Ok(ApiResponse<CoordinatorScopeSummaryDto>.Ok(summary));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ApiResponse<object>.Fail(ex.Message));
        }
    }

    [HttpGet("my-scope")]
    public async Task<IActionResult> GetMyScope([FromQuery] Guid? branchId, CancellationToken cancellationToken)
    {
        var userId = _tenantContext.UserId;
        if (!userId.HasValue || userId.Value == Guid.Empty)
            return Unauthorized(ApiResponse<object>.Fail("User identity not resolved."));

        var summary = await _scopeService.GetCoordinatorScopeSummaryAsync(userId.Value, branchId, cancellationToken);
        return Ok(ApiResponse<CoordinatorScopeSummaryDto>.Ok(summary));
    }

    [HttpGet("check-evaluation")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SeniorCoordinator,Coordinator,HOD,SchoolAdmin")]
    public async Task<IActionResult> CheckEvaluation(
        [FromQuery] Guid coordinatorUserId,
        [FromQuery] Guid branchId,
        [FromQuery] string? gradeName,
        [FromQuery] string? sectionName,
        [FromQuery] string? subjectName,
        CancellationToken cancellationToken)
    {
        var canEvaluate = await _scopeService.CanEvaluateOccurrenceAsync(coordinatorUserId, branchId, gradeName, sectionName, subjectName, cancellationToken);
        return Ok(ApiResponse<bool>.Ok(canEvaluate));
    }

    private bool CanInspectUserScope(Guid targetUserId)
    {
        if (_tenantContext.UserId.HasValue && _tenantContext.UserId.Value == targetUserId)
            return true;

        return User.IsInRole("PlatformAdmin") ||
               User.IsInRole("Owner") ||
               User.IsInRole("Principal") ||
               User.IsInRole("AcademicHead") ||
               User.IsInRole("BranchManager") ||
               User.IsInRole("SeniorCoordinator") ||
               User.IsInRole("SchoolAdmin");
    }
}
