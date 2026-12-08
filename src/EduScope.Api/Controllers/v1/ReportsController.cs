using System.Security;
using EduScope.Application.Interfaces;
using EduScope.Contracts.Common;
using EduScope.Contracts.Reports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduScope.Api.Controllers.v1;

[Authorize]
[ApiController]
[Route("api/v1/reports")]
public class ReportsController : ControllerBase
{
    private readonly IReportingService _reportingService;

    public ReportsController(IReportingService reportingService)
    {
        _reportingService = reportingService;
    }

    [HttpGet("metadata")]
    public async Task<IActionResult> GetMetadata(CancellationToken ct)
    {
        return await ExecuteReportAsync(() => _reportingService.GetFilterMetadataAsync(ct));
    }

    [HttpGet("assessment-summary")]
    public async Task<IActionResult> GetAssessmentSummary([FromQuery] ReportFilterRequest filter, CancellationToken ct)
    {
        return await ExecuteReportAsync(() => _reportingService.GetAssessmentSummaryAsync(filter, ct));
    }

    [HttpGet("coordinator-workload")]
    public async Task<IActionResult> GetCoordinatorWorkload([FromQuery] ReportFilterRequest filter, CancellationToken ct)
    {
        return await ExecuteReportAsync(() => _reportingService.GetCoordinatorWorkloadAsync(filter, ct));
    }

    [HttpGet("teacher-observations")]
    public async Task<IActionResult> GetTeacherObservations([FromQuery] ReportFilterRequest filter, CancellationToken ct)
    {
        return await ExecuteReportAsync(() => _reportingService.GetTeacherObservationsAsync(filter, ct));
    }

    [HttpGet("student-assessments")]
    public async Task<IActionResult> GetStudentAssessments([FromQuery] ReportFilterRequest filter, CancellationToken ct)
    {
        return await ExecuteReportAsync(() => _reportingService.GetStudentAssessmentsAsync(filter, ct));
    }

    [HttpGet("corrective-actions")]
    public async Task<IActionResult> GetCorrectiveActions([FromQuery] ReportFilterRequest filter, CancellationToken ct)
    {
        return await ExecuteReportAsync(() => _reportingService.GetCorrectiveActionsAsync(filter, ct));
    }

    [HttpGet("school-comparison")]
    public async Task<IActionResult> GetSchoolComparison([FromQuery] ReportFilterRequest filter, CancellationToken ct)
    {
        return await ExecuteReportAsync(() => _reportingService.GetSchoolComparisonAsync(filter, ct));
    }

    private async Task<IActionResult> ExecuteReportAsync<T>(Func<Task<T>> action)
    {
        try
        {
            var data = await action();
            return Ok(ApiResponse<T>.Ok(data));
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<object>.Fail(ex.Message));
        }
        catch (SecurityException ex)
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
}
