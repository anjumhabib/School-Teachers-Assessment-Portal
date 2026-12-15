using EduScope.Domain.Common;
using EduScope.Domain.Enums;

namespace EduScope.Domain.Entities.Notifications;

public class Notification : AuditableEntity, IBranchScopedEntity
{
    public Guid TenantId { get; set; }
    public Guid SchoolId { get; set; }
    public Guid BranchId { get; set; }
    public Guid RecipientUserId { get; set; }

    public NotificationType Type { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;

    public string? RelatedEntityType { get; set; }
    public Guid? RelatedEntityId { get; set; }
    public string? DestinationUrl { get; set; }

    public bool IsRead { get; set; }
    public DateTime? ReadAtUtc { get; set; }

    public NotificationDeliveryState DeliveryState { get; set; } = NotificationDeliveryState.Delivered;
    public string EventKey { get; set; } = string.Empty;
}

public class NotificationOutboxMessage : AuditableEntity, ITenantScopedEntity
{
    public Guid TenantId { get; set; }
    public Guid SchoolId { get; set; }
    public Guid BranchId { get; set; }

    public Guid? NotificationId { get; set; }
    public Notification? Notification { get; set; }

    public Guid RecipientUserId { get; set; }
    public NotificationChannel Channel { get; set; } = NotificationChannel.Email;
    public NotificationType Type { get; set; }

    public string Subject { get; set; } = string.Empty;
    public string BodyText { get; set; } = string.Empty;
    public string? DestinationPath { get; set; }
    public string EventKey { get; set; } = string.Empty;

    public NotificationDeliveryState Status { get; set; } = NotificationDeliveryState.Pending;
    public int AttemptCount { get; set; }
    public int MaxAttempts { get; set; } = 5;
    public DateTime NextAttemptAtUtc { get; set; } = DateTime.UtcNow;

    public DateTime? LockedUntilUtc { get; set; }
    public string? LockedByInstance { get; set; }

    public DateTime? SentAtUtc { get; set; }
    public string? ProviderMessageId { get; set; }
    public NotificationFailureCategory FailureCategory { get; set; } = NotificationFailureCategory.None;
    public string? LastErrorSafe { get; set; }

    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}
