using EduScope.Application.Common.Interfaces;
using EduScope.Application.Interfaces;
using EduScope.Contracts.Common;
using EduScope.Contracts.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduScope.Api.Controllers.v1;

[Authorize]
[ApiController]
[Route("api/v1/[controller]")]
public class AssessmentsController : ControllerBase
{
    private readonly IAssessmentExecutionService _executionService;
    private readonly ICurrentTenantContext _tenantContext;

    public AssessmentsController(
        IAssessmentExecutionService executionService,
        ICurrentTenantContext tenantContext)
    {
        _executionService = executionService;
        _tenantContext = tenantContext;
    }

    [HttpGet]
    public async Task<IActionResult> GetAssessments(
        [FromQuery] string? status,
        [FromQuery] Guid? branchId,
        [FromQuery] Guid? evaluatorUserId,
        [FromQuery] string? targetType,
        CancellationToken ct)
    {
        var list = await _executionService.GetAssessmentsListAsync(status, branchId, evaluatorUserId, targetType, ct);
        return Ok(ApiResponse<List<AssessmentInstanceDto>>.Ok(list));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetAssessmentById(Guid id, CancellationToken ct)
    {
        var inst = await _executionService.GetAssessmentInstanceAsync(id, ct);
        if (inst == null)
            return NotFound(ApiResponse<object>.Fail($"Assessment instance with ID '{id}' was not found."));

        return Ok(ApiResponse<AssessmentInstanceDto>.Ok(inst));
    }

    [HttpPut("{id:guid}/draft")]
    [HttpPost("{id:guid}/draft")]
    public async Task<IActionResult> SaveDraft(Guid id, [FromBody] SaveAssessmentDraftRequest request, CancellationToken ct)
    {
        var userEmail = _tenantContext.UserEmail ?? "Evaluator";
        try
        {
            var updated = await _executionService.SaveDraftAssessmentAsync(id, request, userEmail, ct);
            return Ok(ApiResponse<AssessmentInstanceDto>.Ok(updated));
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

    [HttpPost("{id:guid}/submit")]
    public async Task<IActionResult> SubmitAssessment(Guid id, [FromBody] SubmitAssessmentRequest request, CancellationToken ct)
    {
        var userEmail = _tenantContext.UserEmail ?? "Evaluator";
        try
        {
            var submitted = await _executionService.SubmitAssessmentAsync(id, request, userEmail, ct);
            return Ok(ApiResponse<AssessmentInstanceDto>.Ok(submitted));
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

    [HttpPost("batch-draft")]
    public async Task<IActionResult> BatchSaveDraft([FromBody] BatchSaveDraftRequest request, CancellationToken ct)
    {
        var userEmail = _tenantContext.UserEmail ?? "Evaluator";
        try
        {
            var count = await _executionService.BatchSaveDraftAsync(request, userEmail, ct);
            return Ok(ApiResponse<int>.Ok(count));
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

    [HttpPost("batch-submit")]
    public async Task<IActionResult> BatchSubmit([FromBody] BatchSubmitRequest request, CancellationToken ct)
    {
        var userEmail = _tenantContext.UserEmail ?? "Evaluator";
        try
        {
            var count = await _executionService.BatchSubmitAsync(request, userEmail, ct);
            return Ok(ApiResponse<int>.Ok(count));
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

