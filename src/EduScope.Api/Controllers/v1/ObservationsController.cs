using EduScope.Application.Common.Interfaces;
using EduScope.Application.Interfaces;
using EduScope.Contracts.Common;
using EduScope.Contracts.Observations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduScope.Api.Controllers.v1;

[Authorize]
[ApiController]
[Route("api/v1/[controller]")]
public class ObservationsController : ControllerBase
{
    private readonly IObservationService _observationService;
    private readonly ICurrentTenantContext _tenantContext;

    public ObservationsController(
        IObservationService observationService,
        ICurrentTenantContext tenantContext)
    {
        _observationService = observationService;
        _tenantContext = tenantContext;
    }

    [HttpGet]
    public async Task<IActionResult> GetMyObservations(
        [FromQuery] string? status,
        [FromQuery] Guid? branchId,
        [FromQuery] string? search,
        CancellationToken ct)
    {
        var filter = new ObservationFilter
        {
            Status = status,
            BranchId = branchId,
            Search = search
        };
        var list = await _observationService.GetTeacherObservationsAsync(filter, ct);
        return Ok(ApiResponse<List<ObservationSummaryDto>>.Ok(list));
    }

    [HttpGet("awaiting-release")]
    [Authorize(Roles = "Principal,VicePrincipal,AcademicHead,SeniorCoordinator,HOD,HeadOfDepartment,SchoolAdmin,Owner,PlatformAdmin")]
    public async Task<IActionResult> GetAwaitingRelease(
        [FromQuery] Guid? branchId,
        [FromQuery] string? search,
        CancellationToken ct)
    {
        try
        {
            var filter = new ObservationFilter
            {
                BranchId = branchId,
                Search = search
            };
            var list = await _observationService.GetAwaitingReleaseObservationsAsync(filter, ct);
            return Ok(ApiResponse<List<ObservationSummaryDto>>.Ok(list));
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(403, ApiResponse<object>.Fail(ex.Message));
        }
    }

    [HttpGet("supervisory")]
    [Authorize(Roles = "Principal,VicePrincipal,AcademicHead,SeniorCoordinator,HOD,HeadOfDepartment,SchoolAdmin,Owner,PlatformAdmin")]
    public async Task<IActionResult> GetSupervisoryObservations(
        [FromQuery] string? status,
        [FromQuery] Guid? branchId,
        [FromQuery] string? search,
        CancellationToken ct)
    {
        try
        {
            var filter = new ObservationFilter
            {
                Status = status,
                BranchId = branchId,
                Search = search
            };
            var list = await _observationService.GetSupervisoryObservationsAsync(filter, ct);
            return Ok(ApiResponse<List<ObservationSummaryDto>>.Ok(list));
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(403, ApiResponse<object>.Fail(ex.Message));
        }
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetObservationDetail(Guid id, CancellationToken ct)
    {
        var detail = await _observationService.GetObservationDetailAsync(id, ct);
        if (detail == null)
        {
            return NotFound(ApiResponse<object>.Fail($"Observation '{id}' was not found."));
        }

        return Ok(ApiResponse<ObservationDetailDto>.Ok(detail));
    }

    [HttpPost("{id:guid}/release")]
    [Authorize(Roles = "Principal,VicePrincipal,AcademicHead,SeniorCoordinator,HOD,HeadOfDepartment")]
    public async Task<IActionResult> ReleaseObservation(Guid id, CancellationToken ct)
    {
        var userEmail = _tenantContext.UserEmail ?? "Supervisor";
        try
        {
            var result = await _observationService.ReleaseObservationAsync(id, userEmail, ct);
            return Ok(ApiResponse<ObservationSummaryDto>.Ok(result, "Observation released to teacher."));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ApiResponse<object>.Fail(ex.Message));
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(403, ApiResponse<object>.Fail(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            if (ex.Message.Contains("concurrently", StringComparison.OrdinalIgnoreCase))
                return Conflict(ApiResponse<object>.Fail(ex.Message));

            return BadRequest(ApiResponse<object>.Fail(ex.Message));
        }
    }

    [HttpPost("{id:guid}/acknowledge")]
    public async Task<IActionResult> AcknowledgeObservation(
        Guid id,
        [FromBody] AcknowledgeObservationRequest? request,
        CancellationToken ct)
    {
        var userEmail = _tenantContext.UserEmail ?? "Teacher";
        try
        {
            var result = await _observationService.AcknowledgeObservationAsync(
                id,
                request ?? new AcknowledgeObservationRequest(),
                userEmail,
                ct);
            return Ok(ApiResponse<ObservationDetailDto>.Ok(result, "Observation acknowledged."));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ApiResponse<object>.Fail(ex.Message));
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(403, ApiResponse<object>.Fail(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            if (ex.Message.Contains("concurrently", StringComparison.OrdinalIgnoreCase))
                return Conflict(ApiResponse<object>.Fail(ex.Message));

            return BadRequest(ApiResponse<object>.Fail(ex.Message));
        }
    }
}
