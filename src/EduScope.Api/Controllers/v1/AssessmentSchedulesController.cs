using EduScope.Application.Common.Interfaces;
using EduScope.Application.Interfaces;
using EduScope.Contracts.Common;
using EduScope.Contracts.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduScope.Api.Controllers.v1;

[Authorize]
[ApiController]
[Route("api/v1/assessment-schedules")]
public class AssessmentSchedulesController : ControllerBase
{
    private readonly IAssignmentPlanService _assignmentService;
    private readonly ICurrentTenantContext _tenantContext;

    public AssessmentSchedulesController(
        IAssignmentPlanService assignmentService,
        ICurrentTenantContext tenantContext)
    {
        _assignmentService = assignmentService;
        _tenantContext = tenantContext;
    }

    [HttpGet("planner")]
    public async Task<IActionResult> GetPlannerSchedule(
        [FromQuery] DateTime? startDate,
        [FromQuery] DateTime? endDate,
        [FromQuery] Guid? branchId,
        [FromQuery] Guid? assigneeUserId,
        CancellationToken ct)
    {
        var start = startDate ?? DateTime.UtcNow.Date.AddDays(-7);
        var end = endDate ?? DateTime.UtcNow.Date.AddDays(21);

        var events = await _assignmentService.GetPlannerScheduleAsync(start, end, branchId, assigneeUserId, ct);
        return Ok(ApiResponse<List<ScheduleEventDto>>.Ok(events));
    }

    [HttpPost("generate-due")]
    public async Task<IActionResult> GenerateDueOccurrences([FromBody] GenerateDueOccurrencesRequest request, CancellationToken ct)
    {
        var userEmail = _tenantContext.UserEmail ?? "System";
        var result = await _assignmentService.GenerateDueOccurrencesAsync(request, userEmail, ct);
        return Ok(ApiResponse<GenerateDueOccurrencesResult>.Ok(result));
    }
}
