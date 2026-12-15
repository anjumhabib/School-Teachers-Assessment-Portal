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
    public async Task<IActionResult> Index([FromQuery] string? tab, [FromQuery] string? search, [FromQuery] Guid? assigneeUserId = null, CancellationToken ct = default)
    {
        ViewBag.ActiveModule = "tasks";
        ViewBag.Title = "My Tasks & Execution — EduScope";

        var rawTab = !string.IsNullOrWhiteSpace(tab) ? tab.Trim().ToLowerInvariant() : "all";
        var effectiveTab = rawTab switch
        {
            "to-do" or "pending" => "todo",
            "inprogress" => "in-progress",
            "actionneeded" => "action-needed",
            _ => rawTab
        };

        var allTasks = await _apiClient.GetTasksFilteredAsync(null, assigneeUserId: assigneeUserId, cancellationToken: ct);
        var today = DateTime.UtcNow.Date;

        static string ResolveBucket(TaskDto t)
        {
            if (!string.IsNullOrWhiteSpace(t.TaskBucket))
                return t.TaskBucket;

            if (t.Status == "Returned" || t.ReturnedInstancesCount > 0)
                return "action-needed";
            if (t.Status == "Approved" || t.Status == "Submitted" || t.Status == "UnderReview")
                return "completed";
            if (t.Status == "InProgress" || t.HasSavedWork)
                return "in-progress";
            return "todo";
        }

        int toDoCount = allTasks.Count(t => ResolveBucket(t) == "todo");
        int inProgressCount = allTasks.Count(t => ResolveBucket(t) == "in-progress");
        int actionNeededCount = allTasks.Count(t => ResolveBucket(t) == "action-needed");
        var completedTasks = allTasks.Where(t => ResolveBucket(t) == "completed").ToList();
        int approvedBucketCount = completedTasks.Count(t => string.Equals(t.Status, "Approved", StringComparison.OrdinalIgnoreCase));
        int submittedAwaitingCount = completedTasks.Count - approvedBucketCount;

        IEnumerable<TaskDto> filtered = effectiveTab switch
        {
            "todo" => allTasks.Where(t => ResolveBucket(t) == "todo"),
            "in-progress" => allTasks.Where(t => ResolveBucket(t) == "in-progress"),
            "action-needed" => allTasks.Where(t => ResolveBucket(t) == "action-needed"),
            "returned" => allTasks.Where(t => ResolveBucket(t) == "action-needed" || t.Status == "Returned"),
            "completed" => completedTasks,
            "submitted" => allTasks.Where(t => t.Status == "Submitted" || t.Status == "UnderReview"),
            "approved" => allTasks.Where(t => t.Status == "Approved"),
            "today" => allTasks.Where(t => (t.ScheduledDate.Date == today || t.DueDate.Date == today) && t.Status != "Approved" && t.Status != "Cancelled"),
            "upcoming" => allTasks.Where(t => t.IsUpcoming || (t.ScheduledDate.Date > today && t.Status != "Submitted" && t.Status != "UnderReview" && t.Status != "Approved")),
            "overdue" => allTasks.Where(t => t.IsOverdue || (t.DueDate.Date < today && t.Status != "Submitted" && t.Status != "UnderReview" && t.Status != "Approved")),
            _ => allTasks
        };

        if (!string.IsNullOrWhiteSpace(search))
        {
            var q = search.Trim().ToLowerInvariant();
            filtered = filtered.Where(t =>
                (t.Title?.ToLowerInvariant().Contains(q) ?? false) ||
                (t.Code?.ToLowerInvariant().Contains(q) ?? false) ||
                (t.TargetName?.ToLowerInvariant().Contains(q) ?? false) ||
                (t.GradeName?.ToLowerInvariant().Contains(q) ?? false) ||
                (t.SectionName?.ToLowerInvariant().Contains(q) ?? false) ||
                (t.SubjectName?.ToLowerInvariant().Contains(q) ?? false) ||
                (t.TemplateName?.ToLowerInvariant().Contains(q) ?? false) ||
                (t.AssigneeName?.ToLowerInvariant().Contains(q) ?? false)
            );
        }

        static int BucketPriority(string bucket) => bucket switch
        {
            "action-needed" => 0,
            "in-progress" => 1,
            "todo" => 2,
            "completed" => 3,
            _ => 4
        };

        var orderedTasks = filtered
            .OrderBy(t => BucketPriority(ResolveBucket(t)))
            .ThenBy(t => t.DueDate)
            .ToList();

        var vm = new TasksIndexViewModel
        {
            Tasks = orderedTasks,
            ActiveTab = effectiveTab,
            Search = search,
            ToDoCount = toDoCount,
            InProgressCount = inProgressCount,
            ActionNeededCount = actionNeededCount,
            CompletedBucketCount = completedTasks.Count,
            SubmittedAwaitingReviewCount = submittedAwaitingCount,
            ApprovedBucketCount = approvedBucketCount,
            TotalTasksCount = allTasks.Count,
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
    [ValidateAntiForgeryToken]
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
    [ValidateAntiForgeryToken]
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
    [ValidateAntiForgeryToken]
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
    [ValidateAntiForgeryToken]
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
