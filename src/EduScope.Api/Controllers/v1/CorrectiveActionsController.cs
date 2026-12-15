using EduScope.Application.Common.Interfaces;
using EduScope.Application.Interfaces;
using EduScope.Contracts.Common;
using EduScope.Contracts.Quality;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduScope.Api.Controllers.v1;

[Authorize]
[ApiController]
[Route("api/v1/corrective-actions")]
public class CorrectiveActionsController : ControllerBase
{
    private readonly ICorrectiveActionService _service;
    private readonly ICurrentTenantContext _tenantContext;

    public CorrectiveActionsController(
        ICorrectiveActionService service,
        ICurrentTenantContext tenantContext)
    {
        _service = service;
        _tenantContext = tenantContext;
    }

    [HttpGet]
    public async Task<IActionResult> GetBoard(
        [FromQuery] string? status,
        [FromQuery] string? priority,
        [FromQuery] Guid? branchId,
        [FromQuery] Guid? assignedToUserId,
        [FromQuery] Guid? assessmentInstanceId,
        [FromQuery] string? search,
        [FromQuery] string? sortBy,
        CancellationToken ct)
    {
        var filter = new CorrectiveActionFilter
        {
            Status = status,
            Priority = priority,
            BranchId = branchId,
            AssignedToUserId = assignedToUserId,
            AssessmentInstanceId = assessmentInstanceId,
            Search = search,
            SortBy = sortBy
        };

        var board = await _service.GetBoardAsync(filter, ct);
        return Ok(ApiResponse<CorrectiveActionBoardDto>.Ok(board));
    }

    [HttpGet("my")]
    public async Task<IActionResult> GetMyActions(
        [FromQuery] string? status,
        [FromQuery] string? priority,
        [FromQuery] string? search,
        [FromQuery] string? sortBy,
        CancellationToken ct)
    {
        var filter = new CorrectiveActionFilter
        {
            Status = status,
            Priority = priority,
            Search = search,
            SortBy = sortBy
        };

        var list = await _service.GetMyActionsAsync(filter, ct);
        return Ok(ApiResponse<List<CorrectiveActionSummaryDto>>.Ok(list));
    }

    [HttpGet("by-assessment/{assessmentInstanceId:guid}")]
    public async Task<IActionResult> GetByAssessmentInstance(Guid assessmentInstanceId, CancellationToken ct)
    {
        var list = await _service.GetByAssessmentInstanceAsync(assessmentInstanceId, ct);
        return Ok(ApiResponse<List<CorrectiveActionSummaryDto>>.Ok(list));
    }

    [HttpGet("eligible-assignees")]
    [Authorize(Roles = "Principal,VicePrincipal,AcademicHead,SeniorCoordinator,HOD,HeadOfDepartment")]
    public async Task<IActionResult> GetEligibleAssignees(
        [FromQuery] Guid? branchId,
        [FromQuery] Guid? assessmentInstanceId,
        CancellationToken ct)
    {
        try
        {
            var list = await _service.GetEligibleAssigneesAsync(branchId, assessmentInstanceId, ct);
            return Ok(ApiResponse<List<CorrectiveActionAssigneeOptionDto>>.Ok(list));
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(403, ApiResponse<object>.Fail(ex.Message));
        }
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetDetail(Guid id, CancellationToken ct)
    {
        var detail = await _service.GetDetailAsync(id, ct);
        if (detail == null)
            return NotFound(ApiResponse<object>.Fail($"Corrective action '{id}' was not found."));

        return Ok(ApiResponse<CorrectiveActionDetailDto>.Ok(detail));
    }

    [HttpPost]
    [Authorize(Roles = "Principal,VicePrincipal,AcademicHead,SeniorCoordinator,HOD,HeadOfDepartment")]
    public async Task<IActionResult> Create([FromBody] CreateCorrectiveActionRequest request, CancellationToken ct)
    {
        return await ExecuteMutationAsync(
            () => _service.CreateAsync(request, ActorEmail, ct),
            "Corrective action created.",
            created: true);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = "Principal,VicePrincipal,AcademicHead,SeniorCoordinator,HOD,HeadOfDepartment")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateCorrectiveActionRequest request, CancellationToken ct)
    {
        return await ExecuteMutationAsync(
            () => _service.UpdateAsync(id, request, ActorEmail, ct),
            "Corrective action updated.");
    }

    [HttpPost("{id:guid}/assign")]
    [Authorize(Roles = "Principal,VicePrincipal,AcademicHead,SeniorCoordinator,HOD,HeadOfDepartment")]
    public async Task<IActionResult> Assign(Guid id, [FromBody] AssignCorrectiveActionRequest request, CancellationToken ct)
    {
        return await ExecuteMutationAsync(
            () => _service.AssignAsync(id, request, ActorEmail, ct),
            "Corrective action reassigned.");
    }

    [HttpPost("{id:guid}/start")]
    public async Task<IActionResult> StartWork(Guid id, CancellationToken ct)
    {
        return await ExecuteMutationAsync(
            () => _service.StartWorkAsync(id, ActorEmail, ct),
            "Corrective action marked In Progress.");
    }

    [HttpPost("{id:guid}/updates")]
    public async Task<IActionResult> AddUpdate(Guid id, [FromBody] AddCorrectiveActionUpdateRequest request, CancellationToken ct)
    {
        return await ExecuteMutationAsync(
            () => _service.AddUpdateAsync(id, request, ActorEmail, ct),
            "Progress update recorded.");
    }

    [HttpPost("{id:guid}/submit")]
    public async Task<IActionResult> SubmitForVerification(Guid id, [FromBody] SubmitCorrectiveActionRequest request, CancellationToken ct)
    {
        return await ExecuteMutationAsync(
            () => _service.SubmitForVerificationAsync(id, request, ActorEmail, ct),
            "Submitted for supervisor verification.");
    }

    [HttpPost("{id:guid}/verify")]
    [Authorize(Roles = "Principal,VicePrincipal,AcademicHead,SeniorCoordinator,HOD,HeadOfDepartment")]
    public async Task<IActionResult> VerifyAndClose(Guid id, [FromBody] VerifyCorrectiveActionRequest request, CancellationToken ct)
    {
        return await ExecuteMutationAsync(
            () => _service.VerifyAndCloseAsync(id, request, ActorEmail, ct),
            "Corrective action verified and closed.");
    }

    [HttpPost("{id:guid}/return")]
    [Authorize(Roles = "Principal,VicePrincipal,AcademicHead,SeniorCoordinator,HOD,HeadOfDepartment")]
    public async Task<IActionResult> ReturnForWork(Guid id, [FromBody] ReturnCorrectiveActionRequest request, CancellationToken ct)
    {
        return await ExecuteMutationAsync(
            () => _service.ReturnForWorkAsync(id, request, ActorEmail, ct),
            "Corrective action returned for more work.");
    }

    [HttpPost("{id:guid}/reopen")]
    [Authorize(Roles = "Principal,VicePrincipal,AcademicHead,SeniorCoordinator,HOD,HeadOfDepartment")]
    public async Task<IActionResult> Reopen(Guid id, [FromBody] ReopenCorrectiveActionRequest request, CancellationToken ct)
    {
        return await ExecuteMutationAsync(
            () => _service.ReopenAsync(id, request, ActorEmail, ct),
            "Corrective action reopened.");
    }

    [HttpPost("{id:guid}/cancel")]
    [Authorize(Roles = "Principal,VicePrincipal,AcademicHead,SeniorCoordinator,HOD,HeadOfDepartment")]
    public async Task<IActionResult> Cancel(Guid id, [FromBody] CancelCorrectiveActionRequest request, CancellationToken ct)
    {
        return await ExecuteMutationAsync(
            () => _service.CancelAsync(id, request, ActorEmail, ct),
            "Corrective action cancelled.");
    }

    [HttpGet("{id:guid}/evidence/{fileId:guid}")]
    public async Task<IActionResult> DownloadEvidence(Guid id, Guid fileId, CancellationToken ct)
    {
        var fileData = await _service.GetEvidenceFileAsync(id, fileId, ct);
        if (fileData == null)
            return NotFound(ApiResponse<object>.Fail("Evidence file was not found or access is denied."));

        AttachmentsController.ApplySecureDownloadHeaders(Response);
        return File(fileData.Value.stream, fileData.Value.contentType, fileData.Value.fileName);
    }

    private string ActorEmail => _tenantContext.UserEmail ?? "User";

    private async Task<IActionResult> ExecuteMutationAsync(
        Func<Task<CorrectiveActionDetailDto>> action,
        string successMessage,
        bool created = false)
    {
        try
        {
            var result = await action();
            var payload = ApiResponse<CorrectiveActionDetailDto>.Ok(result, successMessage);
            return created
                ? CreatedAtAction(nameof(GetDetail), new { id = result.Id }, payload)
                : Ok(payload);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ApiResponse<object>.Fail(ex.Message));
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(403, ApiResponse<object>.Fail(ex.Message));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message));
        }
        catch (InvalidOperationException ex) when (
            ex.Message.Contains("concurrently", StringComparison.OrdinalIgnoreCase) ||
            ex.Message.Contains("locked", StringComparison.OrdinalIgnoreCase) ||
            ex.Message.Contains("already been submitted", StringComparison.OrdinalIgnoreCase))
        {
            return Conflict(ApiResponse<object>.Fail(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message));
        }
    }
}
