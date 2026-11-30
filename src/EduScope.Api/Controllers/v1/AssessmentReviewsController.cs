using EduScope.Application.Common.Interfaces;
using EduScope.Application.Interfaces;
using EduScope.Contracts.Common;
using EduScope.Contracts.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduScope.Api.Controllers.v1;

[Authorize(Roles = "Principal,VicePrincipal,AcademicHead,SeniorCoordinator,HOD,HeadOfDepartment,SchoolAdmin,Owner,PlatformAdmin,Coordinator")]
[ApiController]
[Route("api/v1/assessment-reviews")]
public class AssessmentReviewsController : ControllerBase
{
    private readonly IAssessmentReviewService _reviewService;
    private readonly ICurrentTenantContext _tenantContext;

    public AssessmentReviewsController(
        IAssessmentReviewService reviewService,
        ICurrentTenantContext tenantContext)
    {
        _reviewService = reviewService;
        _tenantContext = tenantContext;
    }

    [HttpGet]
    [HttpGet("pending")]
    [Authorize(Roles = "Principal,VicePrincipal,AcademicHead,SeniorCoordinator,HOD,HeadOfDepartment,SchoolAdmin,Owner,PlatformAdmin")]
    public async Task<IActionResult> GetPendingReviews([FromQuery] ReviewFilter filter, CancellationToken ct)
    {
        var list = await _reviewService.GetPendingReviewsAsync(filter, ct);
        return Ok(ApiResponse<List<PendingReviewDto>>.Ok(list));
    }

    [HttpPost("{id:guid}/approve")]
    public async Task<IActionResult> ApproveAssessment(Guid id, [FromBody] ApproveAssessmentRequest request, CancellationToken ct)
    {
        var userEmail = _tenantContext.UserEmail ?? "Reviewer";
        try
        {
            var approved = await _reviewService.ApproveAssessmentAsync(id, request, userEmail, ct);
            return Ok(ApiResponse<AssessmentInstanceDto>.Ok(approved));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ApiResponse<object>.Fail(ex.Message));
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(403, ApiResponse<object>.Fail(ex.Message));
        }
        catch (System.Security.SecurityException ex)
        {
            return StatusCode(403, ApiResponse<object>.Fail(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message));
        }
    }

    [HttpPost("{id:guid}/return")]
    public async Task<IActionResult> ReturnAssessment(Guid id, [FromBody] ReturnAssessmentRequest request, CancellationToken ct)
    {
        var userEmail = _tenantContext.UserEmail ?? "Reviewer";
        try
        {
            var returned = await _reviewService.ReturnAssessmentAsync(id, request, userEmail, ct);
            return Ok(ApiResponse<AssessmentInstanceDto>.Ok(returned));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ApiResponse<object>.Fail(ex.Message));
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(403, ApiResponse<object>.Fail(ex.Message));
        }
        catch (System.Security.SecurityException ex)
        {
            return StatusCode(403, ApiResponse<object>.Fail(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message));
        }
    }
}

