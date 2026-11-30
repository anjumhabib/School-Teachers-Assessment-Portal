using EduScope.Contracts.Tasks;
using EduScope.Web.Models;
using EduScope.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduScope.Web.Controllers;

[Route("reviews")]
[Authorize(Roles = "Principal,VicePrincipal,AcademicHead,SeniorCoordinator,HOD,HeadOfDepartment,SchoolAdmin,Owner,PlatformAdmin")]
public class ReviewsController : Controller
{
    private readonly IEduScopeApiClient _apiClient;

    public ReviewsController(IEduScopeApiClient apiClient)
    {
        _apiClient = apiClient;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(
        [FromQuery] string? targetType,
        [FromQuery] Guid? branchId,
        CancellationToken ct)
    {
        ViewBag.ActiveModule = "reviews";
        ViewBag.Title = "Review & Approval Queue — EduScope";

        var filter = new ReviewFilter
        {
            TargetType = targetType,
            BranchId = branchId
        };

        var reviews = await _apiClient.GetPendingReviewsAsync(filter, ct);

        var vm = new ReviewsIndexViewModel
        {
            PendingReviews = reviews,
            FilterTargetType = targetType,
            SuccessMessage = TempData["SuccessMessage"]?.ToString(),
            ErrorMessage = TempData["ErrorMessage"]?.ToString()
        };

        return View(vm);
    }

    [HttpPost("{id}/approve")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(Guid id, [FromForm] string? reviewRemarks, [FromForm] string? returnUrl, CancellationToken ct)
    {
        var req = new ApproveAssessmentRequest { Remarks = reviewRemarks };
        var response = await _apiClient.ApproveAssessmentAsync(id, req, ct);
        if (response != null && response.Success)
        {
            TempData["SuccessMessage"] = "Assessment successfully approved and finalized.";
        }
        else
        {
            TempData["ErrorMessage"] = response?.Message ?? "Failed to approve assessment.";
        }

        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return Redirect(returnUrl);
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost("{id}/return")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Return(Guid id, [FromForm] string returnReason, [FromForm] string? returnUrl, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(returnReason))
        {
            TempData["ErrorMessage"] = "A return reason is mandatory when returning an evaluation for revision.";
            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return Redirect(returnUrl);
            }
            return RedirectToAction(nameof(Index));
        }

        var req = new ReturnAssessmentRequest { ReturnReason = returnReason };
        var response = await _apiClient.ReturnAssessmentAsync(id, req, ct);
        if (response != null && response.Success)
        {
            TempData["SuccessMessage"] = "Assessment returned to evaluator for revision.";
        }
        else
        {
            TempData["ErrorMessage"] = response?.Message ?? "Failed to return assessment.";
        }

        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return Redirect(returnUrl);
        }

        return RedirectToAction(nameof(Index));
    }
}
