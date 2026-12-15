using EduScope.Application.Interfaces;
using EduScope.Contracts.Common;
using EduScope.Contracts.Notifications;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduScope.Api.Controllers.v1;

[Authorize]
[ApiController]
[Route("api/v1/[controller]")]
public class NotificationsController : ControllerBase
{
    private readonly INotificationService _notificationService;

    public NotificationsController(INotificationService notificationService)
    {
        _notificationService = notificationService;
    }

    [HttpGet]
    public async Task<IActionResult> GetNotifications(
        [FromQuery] string filter = "all",
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var result = await _notificationService.GetMyNotificationsAsync(filter, page, pageSize, ct);
        return Ok(ApiResponse<NotificationListResponse>.Ok(result));
    }

    [HttpGet("summary")]
    public async Task<IActionResult> GetSummary([FromQuery] int take = 8, CancellationToken ct = default)
    {
        var result = await _notificationService.GetMySummaryAsync(take, ct);
        return Ok(ApiResponse<NotificationSummaryDto>.Ok(result));
    }

    [HttpGet("unread-count")]
    public async Task<IActionResult> GetUnreadCount(CancellationToken ct = default)
    {
        var count = await _notificationService.GetMyUnreadCountAsync(ct);
        return Ok(ApiResponse<int>.Ok(count));
    }

    [HttpPost("{id:guid}/read")]
    public async Task<IActionResult> MarkAsRead(Guid id, CancellationToken ct = default)
    {
        var result = await _notificationService.MarkAsReadAsync(id, ct);
        if (result == null)
            return NotFound(ApiResponse<MarkNotificationReadResponse>.Fail("Notification not found."));

        return Ok(ApiResponse<MarkNotificationReadResponse>.Ok(result));
    }

    [HttpPost("read-all")]
    public async Task<IActionResult> MarkAllAsRead(CancellationToken ct = default)
    {
        var result = await _notificationService.MarkAllAsReadAsync(ct);
        return Ok(ApiResponse<MarkAllNotificationsReadResponse>.Ok(result));
    }

    [HttpGet("{id:guid}/open")]
    public async Task<IActionResult> ResolveOpen(Guid id, CancellationToken ct = default)
    {
        var resolution = await _notificationService.ResolveAuthorizedDestinationAsync(id, ct);
        if (!resolution.Found)
            return NotFound(ApiResponse<NotificationOpenResolutionDto>.Fail("Notification not found."));

        if (!resolution.Authorized)
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<NotificationOpenResolutionDto>.Fail(resolution.DeniedReason ?? "Access denied."));

        return Ok(ApiResponse<NotificationOpenResolutionDto>.Ok(resolution));
    }
}
