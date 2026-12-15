using EduScope.Application.Common.Helpers;
using EduScope.Contracts.Notifications;
using EduScope.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduScope.Web.Controllers;

[Route("notifications")]
[Authorize]
public class NotificationsController : Controller
{
    private readonly IEduScopeApiClient _apiClient;

    public NotificationsController(IEduScopeApiClient apiClient)
    {
        _apiClient = apiClient;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(
        [FromQuery] string filter = "all",
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        ViewBag.ActiveModule = "notifications";
        ViewBag.Title = "Notifications & Alerts — EduScope";

        var response = await _apiClient.GetNotificationsAsync(filter, page, pageSize, ct);
        var model = response?.Success == true && response.Data != null
            ? response.Data
            : new NotificationListResponse
            {
                Filter = string.IsNullOrWhiteSpace(filter) ? "all" : filter.ToLowerInvariant(),
                Page = Math.Max(1, page),
                PageSize = Math.Clamp(pageSize, 1, 50),
                TotalPages = 1
            };

        return View(model);
    }

    [HttpGet("summary")]
    public async Task<IActionResult> Summary([FromQuery] int take = 8, CancellationToken ct = default)
    {
        var response = await _apiClient.GetNotificationSummaryAsync(take, ct);
        if (response?.Success == true && response.Data != null)
            return Json(response.Data);

        return Json(new NotificationSummaryDto());
    }

    [HttpPost("{id:guid}/read")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAsRead(Guid id, [FromForm] string? returnUrl = null, CancellationToken ct = default)
    {
        var response = await _apiClient.MarkNotificationAsReadAsync(id, ct);

        if (Request.Headers.Accept.ToString().Contains("application/json", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(Request.Headers["X-Requested-With"], "XMLHttpRequest", StringComparison.OrdinalIgnoreCase))
        {
            if (response == null || !response.Success || response.Data == null)
                return NotFound(new { success = false, message = response?.Message ?? "Notification not found." });

            return Json(new { success = true, data = response.Data });
        }

        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
            return LocalRedirect(returnUrl);

        return RedirectToAction(nameof(Index));
    }

    [HttpPost("read-all")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAllAsRead([FromForm] string? returnUrl = null, CancellationToken ct = default)
    {
        var response = await _apiClient.MarkAllNotificationsAsReadAsync(ct);

        if (Request.Headers.Accept.ToString().Contains("application/json", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(Request.Headers["X-Requested-With"], "XMLHttpRequest", StringComparison.OrdinalIgnoreCase))
        {
            if (response == null || !response.Success || response.Data == null)
                return BadRequest(new { success = false, message = response?.Message ?? "Unable to update notifications." });

            return Json(new { success = true, data = response.Data });
        }

        TempData["SuccessMessage"] = "All notifications marked as read.";
        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
            return LocalRedirect(returnUrl);

        return RedirectToAction(nameof(Index));
    }

    [HttpGet("{id:guid}/open")]
    public async Task<IActionResult> Open(Guid id, CancellationToken ct = default)
    {
        var result = await _apiClient.ResolveNotificationOpenAsync(id, ct);
        if (result.StatusCode == 404)
            return View("NotFound");

        if (result.StatusCode == 403 || result.Data == null || !result.Data.Authorized)
            return Redirect("/auth/access-denied");

        var safeDestination = NotificationFormattingHelper.SanitizeDestinationPath(result.Data.DestinationUrl);
        return LocalRedirect(safeDestination);
    }
}
