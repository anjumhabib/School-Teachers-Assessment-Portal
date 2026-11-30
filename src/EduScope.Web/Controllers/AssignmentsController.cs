using EduScope.Application.Common.Helpers;
using EduScope.Contracts.Tasks;
using EduScope.Web.Models;
using EduScope.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduScope.Web.Controllers;

[Route("assignments")]
[Authorize(Roles = "Principal,VicePrincipal,AcademicHead,SeniorCoordinator,SchoolAdmin,Owner,PlatformAdmin")]
public class AssignmentsController : Controller
{
    private readonly IEduScopeApiClient _apiClient;

    public AssignmentsController(IEduScopeApiClient apiClient)
    {
        _apiClient = apiClient;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(
        [FromQuery] string? tab,
        [FromQuery] string? status,
        [FromQuery] Guid? branchId,
        [FromQuery] string? targetType,
        CancellationToken ct)
    {
        ViewBag.ActiveModule = "assignments";
        ViewBag.Title = "Assessment Assignments & Recurrence — EduScope";
        ViewBag.SchoolTodayDate = SchoolDateTimeHelper.GetLocalToday().ToString("yyyy-MM-dd");

        var effectiveTab = !string.IsNullOrWhiteSpace(tab) ? tab.ToLowerInvariant() : "all";
        var filterStatus = effectiveTab switch
        {
            "active" => "Active",
            "paused" => "Paused",
            "closed" => "Closed",
            _ => status
        };

        var filter = new AssignmentPlanFilter
        {
            Status = filterStatus,
            BranchId = branchId,
            TargetType = targetType
        };

        var plansTask = _apiClient.GetAssignmentPlansAsync(filter, ct);
        var templatesTask = _apiClient.GetTemplatesAsync(branchId: branchId, cancellationToken: ct);
        var gradesTask = _apiClient.GetGradesAsync(branchId: branchId, cancellationToken: ct);
        var sectionsTask = _apiClient.GetSectionsAsync(branchId: branchId, cancellationToken: ct);
        var subjectsTask = _apiClient.GetSubjectsAsync(branchId: branchId, cancellationToken: ct);
        var staffTask = _apiClient.GetStaffListAsync(branchId: branchId, cancellationToken: ct);
        var sessionsTask = _apiClient.GetAcademicSessionsAsync(branchId: branchId, cancellationToken: ct);
        var branchesTask = _apiClient.GetBranchesAsync(cancellationToken: ct);

        await Task.WhenAll(plansTask, templatesTask, gradesTask, sectionsTask, subjectsTask, staffTask, sessionsTask, branchesTask);

        var staff = staffTask.Result;
        var coordinators = staff.Where(s => s.Role == "Coordinator" || s.Role == "SeniorCoordinator" || s.Role == "Principal" || s.Role == "Admin").ToList();
        var teachers = staff.Where(s => s.Role == "Teacher" || s.Role == "Staff").ToList();

        var vm = new AssignmentsIndexViewModel
        {
            Plans = plansTask.Result,
            Templates = templatesTask.Result.Where(t => t.IsActive && t.CurrentPublishedVersionId.HasValue).ToList(),
            Grades = gradesTask.Result,
            Sections = sectionsTask.Result,
            Subjects = subjectsTask.Result,
            Coordinators = coordinators,
            Teachers = teachers,
            Sessions = sessionsTask.Result,
            Branches = branchesTask.Result,
            ActiveTab = effectiveTab,
            SuccessMessage = TempData["SuccessMessage"]?.ToString(),
            ErrorMessage = TempData["ErrorMessage"]?.ToString()
        };

        return View(vm);
    }

    [HttpPost("create")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateAssignmentPlanRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            TempData["ErrorMessage"] = "Invalid assignment parameters submitted.";
            return RedirectToAction(nameof(Index));
        }

        var response = await _apiClient.CreateAssignmentPlanAsync(request, ct);
        if (response != null && response.Success)
        {
            var planDto = response.Data;
            var occCount = planDto?.TotalOccurrencesCount ?? 0;
            var assignee = !string.IsNullOrWhiteSpace(planDto?.AssigneeName) ? planDto.AssigneeName : "assigned coordinator";
            var schedDateStr = (planDto?.LastOccurrenceDate ?? planDto?.StartDate)?.ToString("MMM d, yyyy");
            if (occCount > 0)
            {
                TempData["SuccessMessage"] = occCount == 1
                    ? $"Assignment created successfully. 1 assessment scheduled for {assignee} on {schedDateStr}."
                    : $"Assignment created successfully. {occCount} assessments scheduled for {assignee} starting on {schedDateStr}.";
            }
            else
            {
                var nextDateStr = (planDto?.NextOccurrenceDate ?? planDto?.StartDate)?.ToString("MMM d, yyyy");
                TempData["SuccessMessage"] = $"Assignment created successfully. Schedule activated for {assignee} (first occurrence due on {nextDateStr}).";
            }
        }
        else
        {
            TempData["ErrorMessage"] = response?.Message ?? "Failed to create assignment plan.";
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost("{id}/pause")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Pause(Guid id, CancellationToken ct)
    {
        var response = await _apiClient.PauseAssignmentPlanAsync(id, ct);
        if (response != null && response.Success)
        {
            TempData["SuccessMessage"] = "Assignment plan paused. No further occurrences will be generated.";
        }
        else
        {
            TempData["ErrorMessage"] = response?.Message ?? "Failed to pause assignment plan.";
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost("{id}/resume")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Resume(Guid id, CancellationToken ct)
    {
        var response = await _apiClient.ResumeAssignmentPlanAsync(id, ct);
        if (response != null && response.Success)
        {
            TempData["SuccessMessage"] = "Assignment plan resumed and schedule activated.";
        }
        else
        {
            TempData["ErrorMessage"] = response?.Message ?? "Failed to resume assignment plan.";
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost("{id}/reassign")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reassign(Guid id, ReassignCoordinatorRequest request, CancellationToken ct)
    {
        if (request.NewAssigneeUserId == Guid.Empty && Request.HasFormContentType)
        {
            var formVal = Request.Form["NewAssigneeUserId"].FirstOrDefault() ?? Request.Form["NewCoordinatorUserId"].FirstOrDefault();
            if (Guid.TryParse(formVal, out var parsedGuid))
            {
                request.NewAssigneeUserId = parsedGuid;
            }
            if (string.IsNullOrEmpty(request.Reason))
            {
                request.Reason = Request.Form["Reason"].FirstOrDefault() ?? Request.Form["ReassignmentReason"].FirstOrDefault();
            }
        }

        var response = await _apiClient.ReassignCoordinatorAsync(id, request, ct);
        if (response != null && response.Success)
        {
            TempData["SuccessMessage"] = "Coordinator reassigned successfully for future occurrences.";
        }
        else
        {
            TempData["ErrorMessage"] = response?.Message ?? "Failed to reassign coordinator.";
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost("{id}/close")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Close(Guid id, CancellationToken ct)
    {
        var response = await _apiClient.CloseAssignmentPlanAsync(id, ct);
        if (response != null && response.Success)
        {
            TempData["SuccessMessage"] = "Assignment plan closed.";
        }
        else
        {
            TempData["ErrorMessage"] = response?.Message ?? "Failed to close assignment plan.";
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost("generate-due")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> GenerateDue([FromForm] int? horizonDays, [FromForm] Guid? planId, [FromForm] string? returnUrl, CancellationToken ct)
    {
        var schoolToday = SchoolDateTimeHelper.GetLocalToday();
        var req = new GenerateDueOccurrencesRequest
        {
            UpToDate = schoolToday.AddDays(horizonDays ?? 14),
            AssignmentPlanId = planId
        };
        var response = await _apiClient.GenerateDueOccurrencesAsync(req, ct);
        if (response != null && response.Success)
        {
            var res = response.Data;
            TempData["SuccessMessage"] = !string.IsNullOrWhiteSpace(res?.Message)
                ? res.Message
                : (res != null && res.GeneratedCount == 0 && res.SkippedExistingCount == 0
                    ? $"Evaluated {res.PlansEvaluatedCount} active plan(s): All scheduled occurrences are up-to-date (no new occurrences due within the {horizonDays ?? 14}-day horizon)."
                    : $"Recurrence engine generated {res?.GeneratedCount ?? 0} new occurrence(s) across {res?.PlansEvaluatedCount ?? 0} plan(s) ({res?.SkippedExistingCount ?? 0} existing skipped).");
        }
        else
        {
            TempData["ErrorMessage"] = response?.Message ?? "Failed to generate due occurrences.";
        }

        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return Redirect(returnUrl);
        }

        return RedirectToAction(nameof(Index));
    }
}
