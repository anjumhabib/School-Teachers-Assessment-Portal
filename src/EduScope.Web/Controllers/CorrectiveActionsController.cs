using EduScope.Application.Common.Helpers;
using EduScope.Contracts.Quality;
using EduScope.Domain.Enums;
using EduScope.Web.Models;
using EduScope.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduScope.Web.Controllers;

[Authorize]
[Route("corrective-actions")]
public class CorrectiveActionsController : Controller
{
    private readonly IEduScopeApiClient _apiClient;

    public CorrectiveActionsController(IEduScopeApiClient apiClient)
    {
        _apiClient = apiClient;
    }

    [HttpGet("")]
    [HttpGet("/actions")]
    public async Task<IActionResult> Index(
        [FromQuery] string? tab,
        [FromQuery] string? priority,
        [FromQuery] string? search,
        [FromQuery] string? sortBy,
        [FromQuery] Guid? assessmentInstanceId,
        [FromQuery] Guid? createForInstanceId,
        [FromQuery] Guid? criterionId,
        CancellationToken ct)
    {
        ViewBag.ActiveModule = "actions";

        var activeTab = string.IsNullOrWhiteSpace(tab) ? "all" : tab.Trim().ToLowerInvariant();
        var filterInstanceId = assessmentInstanceId ?? createForInstanceId;

        var board = await _apiClient.GetCorrectiveActionsBoardAsync(new CorrectiveActionFilter
        {
            Status = activeTab == "all" ? null : activeTab,
            Priority = priority,
            Search = search,
            SortBy = sortBy,
            AssessmentInstanceId = assessmentInstanceId
        }, ct) ?? new CorrectiveActionBoardDto();

        bool isTeacherOnly = !board.IsSupervisorView && User.IsInRole("Teacher");
        ViewBag.Title = isTeacherOnly
            ? "My Improvement Actions — EduScope"
            : "Corrective Actions — EduScope";

        var localToday = SchoolDateTimeHelper.GetLocalToday();
        var vm = new CorrectiveActionsIndexViewModel
        {
            Board = board,
            ActiveTab = activeTab,
            PriorityFilter = priority,
            Search = search,
            SortBy = sortBy,
            AssessmentInstanceId = filterInstanceId,
            CriterionId = criterionId,
            OpenCreateModalOnLoad = createForInstanceId.HasValue && board.CanCreate,
            MinDueDate = localToday.ToString("yyyy-MM-dd"),
            DefaultDueDate = localToday.AddDays(7).ToString("yyyy-MM-dd"),
            SuccessMessage = TempData["SuccessMessage"]?.ToString(),
            ErrorMessage = TempData["ErrorMessage"]?.ToString()
        };

        if (board.CanCreate)
        {
            vm.EligibleAssignees = (await _apiClient.GetEligibleCorrectiveActionAssigneesAsync(
                null, filterInstanceId, ct)).ToList();

            if (createForInstanceId.HasValue)
            {
                var inst = await _apiClient.GetAssessmentByIdAsync(createForInstanceId.Value, ct);
                if (inst == null)
                {
                    vm.OpenCreateModalOnLoad = false;
                    vm.ErrorMessage ??= "The selected source assessment could not be found or you are not authorized to access it.";
                }
                else if (!string.Equals(inst.Status, "Approved", StringComparison.OrdinalIgnoreCase))
                {
                    vm.OpenCreateModalOnLoad = false;
                    vm.ErrorMessage ??= "Corrective actions can only be created from finally approved assessments.";
                }
                else
                {
                    vm.SourceAssessmentTitle = $"{inst.TargetDisplayName} ({inst.Status})";
                }
            }
        }

        return View(vm);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Details(Guid id, CancellationToken ct)
    {
        ViewBag.ActiveModule = "actions";

        var response = await _apiClient.GetCorrectiveActionDetailAsync(id, ct);
        if (response == null || !response.Success || response.Data == null)
        {
            Response.StatusCode = StatusCodes.Status404NotFound;
            ViewBag.Title = "Action Not Available — EduScope";
            return View("NotFound");
        }

        var detail = response.Data;
        var localToday = SchoolDateTimeHelper.GetLocalToday(detail.TimeZoneId);
        var vm = new CorrectiveActionDetailsViewModel
        {
            Action = detail,
            MinDueDate = localToday.ToString("yyyy-MM-dd"),
            SuccessMessage = TempData["SuccessMessage"]?.ToString(),
            ErrorMessage = TempData["ErrorMessage"]?.ToString()
        };

        if (detail.CanReassign)
        {
            vm.EligibleAssignees = (await _apiClient.GetEligibleCorrectiveActionAssigneesAsync(
                detail.BranchId, detail.AssessmentInstanceId, ct)).ToList();
        }

        ViewBag.Title = $"{detail.Title} — Corrective Action";
        return View(vm);
    }

    [HttpPost("create")]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Principal,VicePrincipal,AcademicHead,SeniorCoordinator,HOD,HeadOfDepartment")]
    public async Task<IActionResult> Create(
        [FromForm] Guid? assessmentInstanceId,
        [FromForm] Guid? criterionId,
        [FromForm] string title,
        [FromForm] string description,
        [FromForm] string? expectedOutcome,
        [FromForm] Guid assignedToUserId,
        [FromForm] ActionPriority priority,
        [FromForm] DateTime dueDate,
        [FromForm] string? returnUrl,
        CancellationToken ct)
    {
        var req = new CreateCorrectiveActionRequest
        {
            AssessmentInstanceId = assessmentInstanceId,
            CriterionId = criterionId,
            Title = title,
            Description = description,
            ExpectedOutcome = expectedOutcome,
            AssignedToUserId = assignedToUserId,
            Priority = priority,
            DueDate = dueDate
        };

        var response = await _apiClient.CreateCorrectiveActionAsync(req, ct);
        if (response != null && response.Success && response.Data != null)
        {
            TempData["SuccessMessage"] = $"Corrective action '{response.Data.Title}' created and assigned to {response.Data.AssignedToName}.";
            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                return Redirect(returnUrl);

            return RedirectToAction(nameof(Details), new { id = response.Data.Id });
        }

        TempData["ErrorMessage"] = response?.Message ?? "Unable to create corrective action.";
        return RedirectToAction(nameof(Index), new { createForInstanceId = assessmentInstanceId, criterionId });
    }

    [HttpPost("{id:guid}/update")]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Principal,VicePrincipal,AcademicHead,SeniorCoordinator,HOD,HeadOfDepartment")]
    public async Task<IActionResult> Update(
        Guid id,
        [FromForm] string title,
        [FromForm] string description,
        [FromForm] string? expectedOutcome,
        [FromForm] ActionPriority priority,
        [FromForm] DateTime dueDate,
        CancellationToken ct)
    {
        var response = await _apiClient.UpdateCorrectiveActionAsync(id, new UpdateCorrectiveActionRequest
        {
            Title = title,
            Description = description,
            ExpectedOutcome = expectedOutcome,
            Priority = priority,
            DueDate = dueDate
        }, ct);

        if (response != null && response.Success)
            TempData["SuccessMessage"] = "Action details updated.";
        else
            TempData["ErrorMessage"] = response?.Message ?? "Unable to update action details.";

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost("{id:guid}/assign")]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Principal,VicePrincipal,AcademicHead,SeniorCoordinator,HOD,HeadOfDepartment")]
    public async Task<IActionResult> Assign(
        Guid id,
        [FromForm] Guid assignedToUserId,
        [FromForm] string? reason,
        CancellationToken ct)
    {
        var response = await _apiClient.AssignCorrectiveActionAsync(id, new AssignCorrectiveActionRequest
        {
            AssignedToUserId = assignedToUserId,
            Reason = reason
        }, ct);

        if (response != null && response.Success)
            TempData["SuccessMessage"] = $"Action reassigned to {response.Data?.AssignedToName}.";
        else
            TempData["ErrorMessage"] = response?.Message ?? "Unable to reassign action.";

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost("{id:guid}/start")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Start(Guid id, CancellationToken ct)
    {
        var response = await _apiClient.StartCorrectiveActionAsync(id, ct);
        if (response != null && response.Success)
            TempData["SuccessMessage"] = "Action marked In Progress.";
        else
            TempData["ErrorMessage"] = response?.Message ?? "Unable to start work on this action.";

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost("{id:guid}/updates")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddUpdate(
        Guid id,
        [FromForm] string? notes,
        [FromForm] IFormFile? evidenceFile,
        CancellationToken ct)
    {
        Guid? uploadedFileId = null;
        if (evidenceFile != null && evidenceFile.Length > 0)
        {
            using var stream = evidenceFile.OpenReadStream();
            var uploadRes = await _apiClient.UploadAttachmentAsync(stream, evidenceFile.FileName, evidenceFile.ContentType, ct);
            if (uploadRes == null || !uploadRes.Success || uploadRes.Data == null)
            {
                TempData["ErrorMessage"] = uploadRes?.Message ?? "Evidence file upload failed.";
                return RedirectToAction(nameof(Details), new { id });
            }
            uploadedFileId = uploadRes.Data.FileId;
        }

        var response = await _apiClient.AddCorrectiveActionUpdateAsync(id, new AddCorrectiveActionUpdateRequest
        {
            Notes = notes ?? string.Empty,
            EvidenceFileId = uploadedFileId
        }, ct);

        if (response != null && response.Success)
            TempData["SuccessMessage"] = "Progress update recorded.";
        else
            TempData["ErrorMessage"] = response?.Message ?? "Unable to record progress update.";

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost("{id:guid}/submit")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Submit(
        Guid id,
        [FromForm] string? notes,
        [FromForm] IFormFile? evidenceFile,
        CancellationToken ct)
    {
        Guid? uploadedFileId = null;
        if (evidenceFile != null && evidenceFile.Length > 0)
        {
            using var stream = evidenceFile.OpenReadStream();
            var uploadRes = await _apiClient.UploadAttachmentAsync(stream, evidenceFile.FileName, evidenceFile.ContentType, ct);
            if (uploadRes == null || !uploadRes.Success || uploadRes.Data == null)
            {
                TempData["ErrorMessage"] = uploadRes?.Message ?? "Evidence file upload failed.";
                return RedirectToAction(nameof(Details), new { id });
            }
            uploadedFileId = uploadRes.Data.FileId;
        }

        var response = await _apiClient.SubmitCorrectiveActionAsync(id, new SubmitCorrectiveActionRequest
        {
            Notes = notes,
            EvidenceFileId = uploadedFileId
        }, ct);

        if (response != null && response.Success)
            TempData["SuccessMessage"] = "Submitted for supervisor verification.";
        else
            TempData["ErrorMessage"] = response?.Message ?? "Unable to submit for verification.";

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost("{id:guid}/verify")]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Principal,VicePrincipal,AcademicHead,SeniorCoordinator,HOD,HeadOfDepartment")]
    public async Task<IActionResult> Verify(Guid id, [FromForm] string? remarks, CancellationToken ct)
    {
        var response = await _apiClient.VerifyCorrectiveActionAsync(id, new VerifyCorrectiveActionRequest
        {
            Remarks = remarks
        }, ct);

        if (response != null && response.Success)
            TempData["SuccessMessage"] = "Corrective action verified and closed.";
        else
            TempData["ErrorMessage"] = response?.Message ?? "Unable to verify and close action.";

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost("{id:guid}/return")]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Principal,VicePrincipal,AcademicHead,SeniorCoordinator,HOD,HeadOfDepartment")]
    public async Task<IActionResult> Return(Guid id, [FromForm] string reason, CancellationToken ct)
    {
        var response = await _apiClient.ReturnCorrectiveActionAsync(id, new ReturnCorrectiveActionRequest
        {
            Reason = reason
        }, ct);

        if (response != null && response.Success)
            TempData["SuccessMessage"] = "Action returned for more work.";
        else
            TempData["ErrorMessage"] = response?.Message ?? "Unable to return action.";

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost("{id:guid}/reopen")]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Principal,VicePrincipal,AcademicHead,SeniorCoordinator,HOD,HeadOfDepartment")]
    public async Task<IActionResult> Reopen(Guid id, [FromForm] string reason, CancellationToken ct)
    {
        var response = await _apiClient.ReopenCorrectiveActionAsync(id, new ReopenCorrectiveActionRequest
        {
            Reason = reason
        }, ct);

        if (response != null && response.Success)
            TempData["SuccessMessage"] = "Corrective action reopened.";
        else
            TempData["ErrorMessage"] = response?.Message ?? "Unable to reopen action.";

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost("{id:guid}/cancel")]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Principal,VicePrincipal,AcademicHead,SeniorCoordinator,HOD,HeadOfDepartment")]
    public async Task<IActionResult> Cancel(Guid id, [FromForm] string reason, CancellationToken ct)
    {
        var response = await _apiClient.CancelCorrectiveActionAsync(id, new CancelCorrectiveActionRequest
        {
            Reason = reason
        }, ct);

        if (response != null && response.Success)
            TempData["SuccessMessage"] = "Corrective action cancelled.";
        else
            TempData["ErrorMessage"] = response?.Message ?? "Unable to cancel action.";

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet("{id:guid}/evidence/{fileId:guid}")]
    public async Task<IActionResult> DownloadEvidence(Guid id, Guid fileId, CancellationToken ct)
    {
        var fileData = await _apiClient.DownloadCorrectiveActionEvidenceAsync(id, fileId, ct);
        if (fileData == null)
        {
            return NotFound();
        }

        AttachmentsController.ApplySecureDownloadHeaders(Response);
        return File(fileData.Value.bytes, fileData.Value.contentType, fileData.Value.fileName);
    }
}
