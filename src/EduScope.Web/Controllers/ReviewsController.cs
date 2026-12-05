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

    [HttpGet("{id:guid}/details")]
    public async Task<IActionResult> GetDetails(Guid id, CancellationToken ct)
    {
        var response = await _apiClient.GetReviewDetailAsync(id, ct);
        if (response == null)
            return NotFound(new { success = false, message = "Assessment submission details were not found." });

        if (!response.Success || response.Data == null)
        {
            var msg = response.Message ?? "Unable to load assessment details.";
            var code = msg.Contains("Unauthorized", StringComparison.OrdinalIgnoreCase) || msg.Contains("rejected", StringComparison.OrdinalIgnoreCase)
                ? 403
                : (msg.Contains("not found", StringComparison.OrdinalIgnoreCase) ? 404 : 400);
            return StatusCode(code, new { success = false, message = msg });
        }

        return Ok(new { success = true, data = response.Data });
    }

    [HttpPost("{id}/approve")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(Guid id, [FromForm] string? reviewRemarks, [FromForm] string? returnUrl, CancellationToken ct)
    {
        var req = new ApproveAssessmentRequest { Remarks = reviewRemarks };
        var response = await _apiClient.ApproveAssessmentAsync(id, req, ct);
        bool isAjax = string.Equals(Request.Headers["X-Requested-With"], "XMLHttpRequest", StringComparison.OrdinalIgnoreCase);

        if (response != null && response.Success)
        {
            var okMsg = string.Equals(response.Data?.Status, "UnderReview", StringComparison.OrdinalIgnoreCase)
                ? "Tier 1 review approved. Assessment forwarded to Principal for final approval."
                : "Assessment successfully approved and finalized.";
            if (isAjax)
            {
                return Ok(new { success = true, message = okMsg, data = response.Data });
            }
            TempData["SuccessMessage"] = okMsg;
        }
        else
        {
            var errMsg = response?.Message ?? "Failed to approve assessment.";
            if (isAjax)
            {
                return BadRequest(new { success = false, message = errMsg });
            }
            TempData["ErrorMessage"] = errMsg;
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
        bool isAjax = string.Equals(Request.Headers["X-Requested-With"], "XMLHttpRequest", StringComparison.OrdinalIgnoreCase);

        if (string.IsNullOrWhiteSpace(returnReason))
        {
            const string missingMsg = "A return reason is mandatory when returning an evaluation for revision.";
            if (isAjax)
            {
                return BadRequest(new { success = false, message = missingMsg });
            }
            TempData["ErrorMessage"] = missingMsg;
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
            const string okMsg = "Assessment returned to evaluator for revision.";
            if (isAjax)
            {
                return Ok(new { success = true, message = okMsg, data = response.Data });
            }
            TempData["SuccessMessage"] = okMsg;
        }
        else
        {
            var errMsg = response?.Message ?? "Failed to return assessment.";
            if (isAjax)
            {
                return BadRequest(new { success = false, message = errMsg });
            }
            TempData["ErrorMessage"] = errMsg;
        }

        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return Redirect(returnUrl);
        }

        return RedirectToAction(nameof(Index));
    }
}
