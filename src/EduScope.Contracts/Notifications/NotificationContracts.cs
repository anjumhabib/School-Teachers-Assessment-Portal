using EduScope.Domain.Enums;

namespace EduScope.Contracts.Notifications;

public class NotificationDto
{
    public Guid Id { get; set; }
    public NotificationType Type { get; set; }
    public string CategoryLabel { get; set; } = string.Empty;
    public string Icon { get; set; } = "🔔";
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string? RelatedEntityType { get; set; }
    public Guid? RelatedEntityId { get; set; }
    public string OpenUrl { get; set; } = "/notifications";
    public bool IsRead { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public string CreatedAtLocalDisplay { get; set; } = string.Empty;
    public string RelativeTimeDisplay { get; set; } = string.Empty;
    public DateTime? ReadAtUtc { get; set; }
}

public class NotificationSummaryDto
{
    public int UnreadCount { get; set; }
    public List<NotificationDto> Recent { get; set; } = new();
}

public class NotificationListResponse
{
    public List<NotificationDto> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int UnreadCount { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public int TotalPages { get; set; }
    public string Filter { get; set; } = "all";
}

public class MarkNotificationReadResponse
{
    public Guid NotificationId { get; set; }
    public bool IsRead { get; set; }
    public DateTime? ReadAtUtc { get; set; }
    public int UnreadCount { get; set; }
}

public class MarkAllNotificationsReadResponse
{
    public int MarkedCount { get; set; }
    public int UnreadCount { get; set; }
}

public class NotificationOpenResolutionDto
{
    public bool Found { get; set; }
    public bool Authorized { get; set; }
    public string DestinationUrl { get; set; } = "/notifications";
    public string? DeniedReason { get; set; }
}
