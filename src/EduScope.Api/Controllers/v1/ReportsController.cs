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
    private readonly IReportExportService _exportService;

    public ReportsController(IReportingService reportingService, IReportExportService exportService)
    {
        _reportingService = reportingService;
        _exportService = exportService;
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

    [HttpGet("export/docx")]
    public Task<IActionResult> ExportDocx([FromQuery] string? report, [FromQuery] ReportFilterRequest filter, CancellationToken ct)
        => ExecuteExportAsync(report, ReportExportFormat.Docx, filter, ct);

    [HttpGet("export/pdf")]
    public Task<IActionResult> ExportPdf([FromQuery] string? report, [FromQuery] ReportFilterRequest filter, CancellationToken ct)
        => ExecuteExportAsync(report, ReportExportFormat.Pdf, filter, ct);

    [HttpGet("export/csv")]
    public Task<IActionResult> ExportCsv([FromQuery] string? report, [FromQuery] ReportFilterRequest filter, CancellationToken ct)
        => ExecuteExportAsync(report, ReportExportFormat.Csv, filter, ct);

    private async Task<IActionResult> ExecuteExportAsync(
        string? report,
        ReportExportFormat format,
        ReportFilterRequest filter,
        CancellationToken ct)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(report))
                return BadRequest(ApiResponse<object>.Fail("Report identifier ('report') is required."));

            var result = await _exportService.ExportReportAsync(report, format, filter, ct);
            Response.Headers.CacheControl = "no-store, no-cache, must-revalidate, private";
            Response.Headers.Pragma = "no-cache";
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            return File(result.Content, result.ContentType, result.FileName);
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<object>.Fail(ex.Message));
        }
        catch (SecurityException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<object>.Fail(ex.Message));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message));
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
