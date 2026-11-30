using EduScope.Contracts.Tasks;
using EduScope.Web.Models;
using EduScope.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduScope.Web.Controllers;

[Authorize]
[Route("tasks")]
public class TasksController : Controller
{
    private readonly IEduScopeApiClient _apiClient;

    public TasksController(IEduScopeApiClient apiClient)
    {
        _apiClient = apiClient;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index([FromQuery] string? tab, [FromQuery] string? search, CancellationToken ct)
    {
        ViewBag.ActiveModule = "tasks";
        ViewBag.Title = "My Tasks & Execution — EduScope";

        var effectiveTab = !string.IsNullOrWhiteSpace(tab) ? tab.ToLowerInvariant() : "all";
        var tasks = await _apiClient.GetTasksFilteredAsync(effectiveTab, cancellationToken: ct);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var q = search.Trim().ToLowerInvariant();
            tasks = tasks.Where(t =>
                (t.Title?.ToLowerInvariant().Contains(q) ?? false) ||
                (t.Code?.ToLowerInvariant().Contains(q) ?? false) ||
                (t.TargetName?.ToLowerInvariant().Contains(q) ?? false) ||
                (t.GradeName?.ToLowerInvariant().Contains(q) ?? false) ||
                (t.SubjectName?.ToLowerInvariant().Contains(q) ?? false)
            ).ToList();
        }

        var vm = new TasksIndexViewModel
        {
            Tasks = tasks,
            ActiveTab = effectiveTab,
            Search = search,
            SuccessMessage = TempData["SuccessMessage"]?.ToString(),
            ErrorMessage = TempData["ErrorMessage"]?.ToString()
        };

        return View(vm);
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> Details(string id, [FromQuery] Guid? instanceId, CancellationToken ct)
    {
        ViewBag.ActiveModule = "tasks";

        var taskDetail = await _apiClient.GetTaskDetailsAsync(id, instanceId, ct);
        if (taskDetail == null || taskDetail.Task == null)
        {
            Response.StatusCode = 404;
            ViewBag.NotFoundMessage = $"Task '{id}' was not found in the assessment schedule or may belong to another branch/tenant.";
            return View("NotFound");
        }

        ViewBag.Title = $"{taskDetail.Task.Code} — {taskDetail.Task.Title} | EduScope";
        return View("Details", taskDetail);
    }

    [HttpPost("{id}/draft")]
    public async Task<IActionResult> SaveDraft(string id, [FromQuery] Guid? instanceId, [FromBody] SaveAssessmentDraftRequest request, CancellationToken ct)
    {
        Guid targetInstanceId;
        if (instanceId.HasValue && instanceId.Value != Guid.Empty)
        {
            targetInstanceId = instanceId.Value;
        }
        else if (request?.InstanceId.HasValue == true && request.InstanceId.Value != Guid.Empty)
        {
            targetInstanceId = request.InstanceId.Value;
        }
        else
        {
            var taskDetail = await _apiClient.GetTaskDetailsAsync(id, instanceId, ct);
            if (taskDetail == null) return NotFound(new { success = false, message = "Task not found." });

            if (taskDetail.AssessmentInstances.Count > 1 || taskDetail.Task.ExecutionMode == "PerStudent" || taskDetail.Task.ExecutionMode == "Batch")
            {
                return BadRequest(new { success = false, message = "AssessmentInstanceId is required for student batch tasks. Please select a specific student." });
            }

            var primary = taskDetail.AssessmentInstances.FirstOrDefault(i => i.Status == "Draft" || i.Status == "Returned")
                ?? taskDetail.AssessmentInstances.FirstOrDefault();
            if (primary == null) return NotFound(new { success = false, message = "Assessment instance not found." });
            targetInstanceId = primary.Id;
        }

        var response = await _apiClient.SaveAssessmentDraftAsync(targetInstanceId, request ?? new SaveAssessmentDraftRequest(), ct);
        if (response != null && response.Success)
        {
            return Ok(new { success = true, message = "Assessment draft saved successfully.", data = response.Data });
        }

        var errorMsg = response?.Message ?? "Failed to save draft.";
        int statusCode = (errorMsg.Contains("Unauthorized", StringComparison.OrdinalIgnoreCase) || errorMsg.Contains("designated evaluator", StringComparison.OrdinalIgnoreCase)) ? 403 : 400;
        return StatusCode(statusCode, new { success = false, message = errorMsg });
    }

    [HttpPost("{id}/submit")]
    public async Task<IActionResult> SubmitAssessment(string id, [FromQuery] Guid? instanceId, [FromBody] SubmitAssessmentRequest request, CancellationToken ct)
    {
        Guid targetInstanceId;
        if (instanceId.HasValue && instanceId.Value != Guid.Empty)
        {
            targetInstanceId = instanceId.Value;
        }
        else if (request?.InstanceId.HasValue == true && request.InstanceId.Value != Guid.Empty)
        {
            targetInstanceId = request.InstanceId.Value;
        }
        else
        {
            var taskDetail = await _apiClient.GetTaskDetailsAsync(id, instanceId, ct);
            if (taskDetail == null) return NotFound(new { success = false, message = "Task not found." });

            if (taskDetail.AssessmentInstances.Count > 1 || taskDetail.Task.ExecutionMode == "PerStudent" || taskDetail.Task.ExecutionMode == "Batch")
            {
                return BadRequest(new { success = false, message = "AssessmentInstanceId is required for student batch tasks. Please select a specific student." });
            }

            var primary = taskDetail.AssessmentInstances.FirstOrDefault(i => i.Status == "Draft" || i.Status == "Returned")
                ?? taskDetail.AssessmentInstances.FirstOrDefault();
            if (primary == null) return NotFound(new { success = false, message = "Assessment instance not found." });
            targetInstanceId = primary.Id;
        }

        var response = await _apiClient.SubmitAssessmentAsync(targetInstanceId, request ?? new SubmitAssessmentRequest(), ct);
        if (response != null && response.Success)
        {
            return Ok(new { success = true, message = "Assessment submitted for supervisory review.", data = response.Data });
        }

        var errorMsg = response?.Message ?? "Failed to submit assessment.";
        int statusCode = (errorMsg.Contains("Unauthorized", StringComparison.OrdinalIgnoreCase) || errorMsg.Contains("designated evaluator", StringComparison.OrdinalIgnoreCase)) ? 403 : 400;
        return StatusCode(statusCode, new { success = false, message = errorMsg });
    }

    [HttpPost("{id}/batch-draft")]
    public async Task<IActionResult> BatchSaveDraft(string id, [FromBody] BatchSaveDraftRequest request, CancellationToken ct)
    {
        var items = request?.Items ?? request?.StudentDrafts;
        if (request == null || items == null || items.Count == 0)
        {
            return BadRequest(new { success = false, message = "Student drafts payload is required." });
        }

        if (request.TaskOccurrenceId == Guid.Empty && Guid.TryParse(id, out var occId))
        {
            request.TaskOccurrenceId = occId;
        }

        var response = await _apiClient.BatchSaveDraftAsync(request, ct);
        if (response != null && response.Success)
        {
            return Ok(new { success = true, message = $"Saved drafts for {response.Data} student(s)." });
        }

        var errorMsg = response?.Message ?? "Failed to save batch drafts.";
        int statusCode = (errorMsg.Contains("Unauthorized", StringComparison.OrdinalIgnoreCase) || errorMsg.Contains("designated evaluator", StringComparison.OrdinalIgnoreCase)) ? 403 : 400;
        return StatusCode(statusCode, new { success = false, message = errorMsg });
    }

    [HttpPost("{id}/batch-submit")]
    public async Task<IActionResult> BatchSubmit(string id, [FromBody] BatchSubmitRequest request, CancellationToken ct)
    {
        var ids = request?.AssessmentInstanceIds ?? request?.InstanceIds;
        if (request == null || ids == null || ids.Count == 0)
        {
            return BadRequest(new { success = false, message = "Instance IDs are required for batch submit." });
        }

        if (request.TaskOccurrenceId == Guid.Empty && Guid.TryParse(id, out var occId))
        {
            request.TaskOccurrenceId = occId;
        }

        var response = await _apiClient.BatchSubmitAsync(request, ct);
        if (response != null && response.Success)
        {
            return Ok(new { success = true, message = $"Submitted {response.Data} assessment instance(s) for supervisory review." });
        }

        var errorMsg = response?.Message ?? "Failed to batch submit.";
        int statusCode = (errorMsg.Contains("Unauthorized", StringComparison.OrdinalIgnoreCase) || errorMsg.Contains("designated evaluator", StringComparison.OrdinalIgnoreCase)) ? 403 : 400;
        return StatusCode(statusCode, new { success = false, message = errorMsg });
    }

    [HttpPost("{id}/assessments/{instanceId}/approve")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ApproveAssessment(string id, Guid instanceId, [FromForm] string? reviewRemarks, CancellationToken ct)
    {
        var req = new ApproveAssessmentRequest { Remarks = reviewRemarks };
        var response = await _apiClient.ApproveAssessmentAsync(instanceId, req, ct);
        if (response != null && response.Success)
        {
            TempData["SuccessMessage"] = "Assessment successfully approved and finalized.";
        }
        else
        {
            TempData["ErrorMessage"] = response?.Message ?? "Failed to approve assessment.";
        }
        return RedirectToAction(nameof(Details), new { id, instanceId });
    }

    [HttpPost("{id}/assessments/{instanceId}/return")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ReturnAssessment(string id, Guid instanceId, [FromForm] string returnReason, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(returnReason))
        {
            TempData["ErrorMessage"] = "A return reason is mandatory when returning an evaluation for revision.";
            return RedirectToAction(nameof(Details), new { id, instanceId });
        }

        var req = new ReturnAssessmentRequest { ReturnReason = returnReason };
        var response = await _apiClient.ReturnAssessmentAsync(instanceId, req, ct);
        if (response != null && response.Success)
        {
            TempData["SuccessMessage"] = "Assessment returned to evaluator for revision.";
        }
        else
        {
            TempData["ErrorMessage"] = response?.Message ?? "Failed to return assessment.";
        }
        return RedirectToAction(nameof(Details), new { id, instanceId });
    }
}
