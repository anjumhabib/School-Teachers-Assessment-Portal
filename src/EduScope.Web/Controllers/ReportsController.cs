using EduScope.Application.Common.Helpers;
using EduScope.Contracts.Reports;
using EduScope.Web.Models;
using EduScope.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduScope.Web.Controllers;

[Route("reports")]
[Authorize]
public class ReportsController : Controller
{
    private readonly IEduScopeApiClient _apiClient;

    public ReportsController(IEduScopeApiClient apiClient)
    {
        _apiClient = apiClient;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(
        [FromQuery] string? report,
        [FromQuery] DateTime? dateFrom,
        [FromQuery] DateTime? dateTo,
        [FromQuery] Guid? academicSessionId,
        [FromQuery] Guid? schoolId,
        [FromQuery] Guid? branchId,
        [FromQuery] Guid? gradeClassId,
        [FromQuery] Guid? classSectionId,
        [FromQuery] Guid? subjectId,
        [FromQuery] string? targetType,
        [FromQuery] string? status,
        [FromQuery] Guid? coordinatorId,
        [FromQuery] Guid? teacherId,
        [FromQuery] Guid? assignedToUserId,
        [FromQuery] string? priority,
        [FromQuery] string? search,
        [FromQuery] string? sortBy,
        [FromQuery] string? sortDir,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 25,
        [FromQuery] bool clear = false,
        CancellationToken ct = default)
    {
        ViewBag.ActiveModule = "reports";
        ViewBag.Title = "School Reports — EduScope";

        var metaResp = await _apiClient.GetReportFilterMetadataAsync(ct);
        var metadata = metaResp?.Data ?? new ReportFilterMetadataDto();

        if (metaResp != null && !metaResp.Success)
        {
            return View(new ReportsIndexViewModel
            {
                Metadata = metadata,
                ErrorMessage = metaResp.Message ?? "Unable to load reporting options."
            });
        }

        if (metadata.RequiresSupportContext)
        {
            return View(new ReportsIndexViewModel
            {
                Metadata = metadata,
                ErrorMessage = metadata.SupportContextMessage
            });
        }

        if (metadata.AvailableReports.Count == 0)
        {
            Response.StatusCode = StatusCodes.Status403Forbidden;
            return View(new ReportsIndexViewModel
            {
                Metadata = metadata,
                IsUnauthorizedReport = true,
                ErrorMessage = "You do not have permission to view any reports in this workspace."
            });
        }

        var defaultReport = metadata.DefaultReportKey;
        var activeReport = string.IsNullOrWhiteSpace(report) ? defaultReport : report.Trim().ToLowerInvariant();

        if (!metadata.AvailableReports.Any(r => string.Equals(r.Key, activeReport, StringComparison.OrdinalIgnoreCase)))
        {
            if (string.IsNullOrWhiteSpace(report))
            {
                activeReport = metadata.AvailableReports[0].Key;
            }
            else
            {
                Response.StatusCode = StatusCodes.Status403Forbidden;
                return View(new ReportsIndexViewModel
                {
                    Metadata = metadata,
                    ActiveReport = activeReport,
                    IsUnauthorizedReport = true,
                    ErrorMessage = "You do not have permission to access this report."
                });
            }
        }

        // Default date range to sensible current month when neither DateFrom nor DateTo is explicitly supplied
        DateTime? effectiveFrom = dateFrom;
        DateTime? effectiveTo = dateTo;
        if (!clear && !dateFrom.HasValue && !dateTo.HasValue && !academicSessionId.HasValue)
        {
            effectiveFrom = metadata.DefaultDateFrom != default
                ? metadata.DefaultDateFrom
                : new DateTime(SchoolDateTimeHelper.GetLocalToday().Year, SchoolDateTimeHelper.GetLocalToday().Month, 1);
            effectiveTo = metadata.DefaultDateTo != default
                ? metadata.DefaultDateTo
                : SchoolDateTimeHelper.GetLocalToday();
        }
        else if (clear)
        {
            effectiveFrom = metadata.DefaultDateFrom;
            effectiveTo = metadata.DefaultDateTo;
        }

        var filter = new ReportFilterRequest
        {
            DateFrom = effectiveFrom,
            DateTo = effectiveTo,
            AcademicSessionId = clear ? null : academicSessionId,
            SchoolId = clear ? null : schoolId,
            BranchId = clear ? null : branchId,
            GradeClassId = clear ? null : gradeClassId,
            ClassSectionId = clear ? null : classSectionId,
            SubjectId = clear ? null : subjectId,
            TargetType = clear ? null : targetType,
            Status = clear ? null : status,
            CoordinatorId = clear ? null : coordinatorId,
            TeacherId = clear ? null : teacherId,
            AssignedToUserId = clear ? null : assignedToUserId,
            Priority = clear ? null : priority,
            Search = clear ? null : search,
            SortBy = clear ? null : sortBy,
            SortDir = clear ? null : sortDir,
            PageNumber = Math.Max(1, pageNumber),
            PageSize = Math.Clamp(pageSize <= 0 ? 25 : pageSize, 1, 100)
        };

        var vm = new ReportsIndexViewModel
        {
            Metadata = metadata,
            ActiveReport = activeReport,
            Filter = filter
        };

        if (filter.DateFrom.HasValue && filter.DateTo.HasValue && filter.DateFrom.Value.Date > filter.DateTo.Value.Date)
        {
            vm.ErrorMessage = "From Date cannot be later than To Date. Please adjust the reporting dates.";
            return View(vm);
        }

        switch (activeReport)
        {
            case ReportTypes.AssessmentSummary:
            {
                var resp = await _apiClient.GetAssessmentSummaryReportAsync(filter, ct);
                if (resp?.Success == true) vm.AssessmentSummary = resp.Data;
                else vm.ErrorMessage = resp?.Message ?? "Unable to load Assessment Summary.";
                break;
            }
            case ReportTypes.CoordinatorWorkload:
            {
                var resp = await _apiClient.GetCoordinatorWorkloadReportAsync(filter, ct);
                if (resp?.Success == true) vm.CoordinatorWorkload = resp.Data;
                else vm.ErrorMessage = resp?.Message ?? "Unable to load Coordinator Work Summary.";
                break;
            }
            case ReportTypes.TeacherObservations:
            {
                var resp = await _apiClient.GetTeacherObservationReportAsync(filter, ct);
                if (resp?.Success == true) vm.TeacherObservations = resp.Data;
                else vm.ErrorMessage = resp?.Message ?? "Unable to load Teacher Observations Summary.";
                break;
            }
            case ReportTypes.StudentAssessments:
            {
                var resp = await _apiClient.GetStudentAssessmentReportAsync(filter, ct);
                if (resp?.Success == true) vm.StudentAssessments = resp.Data;
                else vm.ErrorMessage = resp?.Message ?? "Unable to load Student Assessments Summary.";
                break;
            }
            case ReportTypes.CorrectiveActions:
            {
                var resp = await _apiClient.GetCorrectiveActionReportAsync(filter, ct);
                if (resp?.Success == true) vm.CorrectiveActions = resp.Data;
                else vm.ErrorMessage = resp?.Message ?? "Unable to load Improvement Actions Summary.";
                break;
            }
            case ReportTypes.SchoolComparison:
            {
                var resp = await _apiClient.GetSchoolComparisonReportAsync(filter, ct);
                if (resp?.Success == true) vm.SchoolComparison = resp.Data;
                else vm.ErrorMessage = resp?.Message ?? "Unable to load School Comparison.";
                break;
            }
        }

        return View(vm);
    }

    [HttpGet("export")]
    public async Task<IActionResult> Export(
        [FromQuery] string? report,
        [FromQuery] string? format,
        [FromQuery] DateTime? dateFrom,
        [FromQuery] DateTime? dateTo,
        [FromQuery] Guid? academicSessionId,
        [FromQuery] Guid? schoolId,
        [FromQuery] Guid? branchId,
        [FromQuery] Guid? gradeClassId,
        [FromQuery] Guid? classSectionId,
        [FromQuery] Guid? subjectId,
        [FromQuery] string? targetType,
        [FromQuery] string? status,
        [FromQuery] Guid? coordinatorId,
        [FromQuery] Guid? teacherId,
        [FromQuery] Guid? assignedToUserId,
        [FromQuery] string? priority,
        [FromQuery] string? search,
        [FromQuery] string? sortBy,
        [FromQuery] string? sortDir,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(report) || string.IsNullOrWhiteSpace(format))
        {
            return BadRequest(new { success = false, message = "Report and export format are required." });
        }

        var filter = new ReportFilterRequest
        {
            DateFrom = dateFrom,
            DateTo = dateTo,
            AcademicSessionId = academicSessionId,
            SchoolId = schoolId,
            BranchId = branchId,
            GradeClassId = gradeClassId,
            ClassSectionId = classSectionId,
            SubjectId = subjectId,
            TargetType = targetType,
            Status = status,
            CoordinatorId = coordinatorId,
            TeacherId = teacherId,
            AssignedToUserId = assignedToUserId,
            Priority = priority,
            Search = search,
            SortBy = sortBy,
            SortDir = sortDir
        };

        var resp = await _apiClient.ExportReportAsync(report, format, filter, ct);
        if (!resp.Success)
        {
            return StatusCode(resp.StatusCode > 0 ? resp.StatusCode : StatusCodes.Status400BadRequest,
                new { success = false, message = resp.ErrorMessage ?? "Unable to export report." });
        }

        Response.Headers.CacheControl = "no-store, no-cache, must-revalidate, private";
        Response.Headers.Pragma = "no-cache";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(resp.Content, resp.ContentType, resp.FileName);
    }
}
