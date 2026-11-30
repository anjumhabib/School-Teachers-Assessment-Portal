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
public class TasksController : ControllerBase
{
    private readonly IAssessmentExecutionService _executionService;
    private readonly ICurrentTenantContext _tenantContext;

    public TasksController(
        IAssessmentExecutionService executionService,
        ICurrentTenantContext tenantContext)
    {
        _executionService = executionService;
        _tenantContext = tenantContext;
    }

    [HttpGet]
    public async Task<IActionResult> GetTasks(
        [FromQuery] string? tab,
        [FromQuery] Guid? branchId,
        [FromQuery] Guid? assigneeUserId,
        CancellationToken ct)
    {
        var list = await _executionService.GetTasksAsync(tab, branchId, assigneeUserId, ct);
        return Ok(ApiResponse<List<TaskDto>>.Ok(list));
    }

    [HttpGet("my")]
    public async Task<IActionResult> GetMyTasks([FromQuery] string? tab, CancellationToken ct)
    {
        var list = await _executionService.GetTasksAsync(tab, null, _tenantContext.UserId, ct);
        return Ok(ApiResponse<List<TaskDto>>.Ok(list));
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetTaskById(string id, CancellationToken ct)
    {
        var task = await _executionService.GetTaskByIdOrCodeAsync(id, ct);
        if (task == null)
        {
            return NotFound(ApiResponse<object>.Fail($"Task with identifier '{id}' was not found."));
        }

        return Ok(ApiResponse<TaskDto>.Ok(task));
    }

    [HttpGet("{id}/details")]
    public async Task<IActionResult> GetTaskDetails(string id, [FromQuery] Guid? instanceId, CancellationToken ct)
    {
        var details = await _executionService.GetTaskDetailsAsync(id, instanceId, ct);
        if (details == null)
        {
            return NotFound(ApiResponse<object>.Fail($"Task with identifier '{id}' was not found."));
        }

        return Ok(ApiResponse<TaskDetailDto>.Ok(details));
    }

    [HttpGet("{id:guid}/targets")]
    public async Task<IActionResult> GetTaskTargets(Guid id, CancellationToken ct)
    {
        var roster = await _executionService.GetStudentBatchRosterAsync(id, ct);
        if (roster == null)
        {
            return NotFound(ApiResponse<object>.Fail($"Task with ID '{id}' was not found."));
        }

        return Ok(ApiResponse<StudentBatchRosterDto>.Ok(roster));
    }
}
