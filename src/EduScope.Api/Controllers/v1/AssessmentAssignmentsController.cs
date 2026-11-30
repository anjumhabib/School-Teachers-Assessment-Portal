using EduScope.Application.Common.Interfaces;
using EduScope.Application.Interfaces;
using EduScope.Contracts.Common;
using EduScope.Contracts.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduScope.Api.Controllers.v1;

[Authorize(Roles = "Principal,VicePrincipal,AcademicHead,SeniorCoordinator,SchoolAdmin,Owner,PlatformAdmin,Coordinator")]
[ApiController]
[Route("api/v1/assessment-assignments")]
public class AssessmentAssignmentsController : ControllerBase
{
    private readonly IAssignmentPlanService _assignmentService;
    private readonly ICurrentTenantContext _tenantContext;

    public AssessmentAssignmentsController(
        IAssignmentPlanService assignmentService,
        ICurrentTenantContext tenantContext)
    {
        _assignmentService = assignmentService;
        _tenantContext = tenantContext;
    }

    [HttpGet]
    public async Task<IActionResult> GetAssignments([FromQuery] AssignmentPlanFilter filter, CancellationToken ct)
    {
        var list = await _assignmentService.GetAssignmentPlansAsync(filter, ct);
        return Ok(ApiResponse<List<AssignmentPlanDto>>.Ok(list));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetAssignmentById(Guid id, CancellationToken ct)
    {
        var plan = await _assignmentService.GetAssignmentPlanByIdAsync(id, ct);
        if (plan == null)
            return NotFound(ApiResponse<object>.Fail($"Assignment plan with ID '{id}' was not found."));

        return Ok(ApiResponse<AssignmentPlanDto>.Ok(plan));
    }

    [HttpPost]
    [Authorize(Roles = "Principal,VicePrincipal,AcademicHead,SeniorCoordinator,SchoolAdmin,Owner,PlatformAdmin")]
    public async Task<IActionResult> CreateAssignment([FromBody] CreateAssignmentPlanRequest request, CancellationToken ct)
    {
        var userEmail = _tenantContext.UserEmail ?? "User";
        try
        {
            var created = await _assignmentService.CreateAssignmentPlanAsync(request, userEmail, ct);
            return Ok(ApiResponse<AssignmentPlanDto>.Ok(created));
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<object>.Fail(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ApiResponse<object>.Fail(ex.Message));
        }
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> UpdateAssignment(Guid id, [FromBody] UpdateAssignmentPlanRequest request, CancellationToken ct)
    {
        var userEmail = _tenantContext.UserEmail ?? "User";
        try
        {
            var updated = await _assignmentService.UpdateAssignmentPlanAsync(id, request, userEmail, ct);
            return Ok(ApiResponse<AssignmentPlanDto>.Ok(updated));
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<object>.Fail(ex.Message));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ApiResponse<object>.Fail(ex.Message));
        }
    }

    [HttpPost("{id:guid}/pause")]
    public async Task<IActionResult> PauseAssignment(Guid id, CancellationToken ct)
    {
        var userEmail = _tenantContext.UserEmail ?? "User";
        try
        {
            var result = await _assignmentService.PauseAssignmentPlanAsync(id, userEmail, ct);
            return Ok(ApiResponse<AssignmentPlanDto>.Ok(result));
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<object>.Fail(ex.Message));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ApiResponse<object>.Fail(ex.Message));
        }
    }

    [HttpPost("{id:guid}/resume")]
    public async Task<IActionResult> ResumeAssignment(Guid id, CancellationToken ct)
    {
        var userEmail = _tenantContext.UserEmail ?? "User";
        try
        {
            var result = await _assignmentService.ResumeAssignmentPlanAsync(id, userEmail, ct);
            return Ok(ApiResponse<AssignmentPlanDto>.Ok(result));
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<object>.Fail(ex.Message));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ApiResponse<object>.Fail(ex.Message));
        }
    }

    [HttpPost("{id:guid}/reassign")]
    public async Task<IActionResult> ReassignCoordinator(Guid id, [FromBody] ReassignCoordinatorRequest request, CancellationToken ct)
    {
        var userEmail = _tenantContext.UserEmail ?? "User";
        try
        {
            var result = await _assignmentService.ReassignCoordinatorAsync(id, request, userEmail, ct);
            return Ok(ApiResponse<AssignmentPlanDto>.Ok(result));
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<object>.Fail(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ApiResponse<object>.Fail(ex.Message));
        }
    }

    [HttpPost("{id:guid}/close")]
    public async Task<IActionResult> CloseAssignment(Guid id, CancellationToken ct)
    {
        var userEmail = _tenantContext.UserEmail ?? "User";
        try
        {
            var result = await _assignmentService.CloseAssignmentPlanAsync(id, userEmail, ct);
            return Ok(ApiResponse<AssignmentPlanDto>.Ok(result));
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<object>.Fail(ex.Message));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ApiResponse<object>.Fail(ex.Message));
        }
    }

    [HttpPost("generate-due")]
    public async Task<IActionResult> GenerateDueOccurrences([FromBody] GenerateDueOccurrencesRequest request, CancellationToken ct)
    {
        var userEmail = _tenantContext.UserEmail ?? "System";
        try
        {
            var result = await _assignmentService.GenerateDueOccurrencesAsync(request, userEmail, ct);
            return Ok(ApiResponse<GenerateDueOccurrencesResult>.Ok(result));
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<object>.Fail(ex.Message));
        }
    }
}
