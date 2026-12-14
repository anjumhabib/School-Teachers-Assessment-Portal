using EduScope.Contracts.Notifications;
using EduScope.Domain.Enums;

namespace EduScope.Application.Interfaces;

public interface INotificationService
{
    Task<NotificationSummaryDto> GetMySummaryAsync(int take = 8, CancellationToken ct = default);
    Task<int> GetMyUnreadCountAsync(CancellationToken ct = default);
    Task<NotificationListResponse> GetMyNotificationsAsync(string filter = "all", int page = 1, int pageSize = 20, CancellationToken ct = default);
    Task<MarkNotificationReadResponse?> MarkAsReadAsync(Guid notificationId, CancellationToken ct = default);
    Task<MarkAllNotificationsReadResponse> MarkAllAsReadAsync(CancellationToken ct = default);
    Task<NotificationOpenResolutionDto> ResolveAuthorizedDestinationAsync(Guid notificationId, CancellationToken ct = default);
}

public interface INotificationDispatcher
{
    /// <summary>
    /// Enqueues in-app notification(s) and optional email outbox item(s) onto the current DbContext
    /// so they commit atomically with the caller's SaveChangesAsync().
    /// </summary>
    Task EnqueueAsync(NotificationDispatchRequest request, CancellationToken ct = default);
}

public sealed class NotificationDispatchRequest
{
    public Guid TenantId { get; set; }
    public Guid SchoolId { get; set; }
    public Guid BranchId { get; set; }
    public IReadOnlyCollection<Guid> RecipientUserIds { get; set; } = Array.Empty<Guid>();
    public NotificationType Type { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string? RelatedEntityType { get; set; }
    public Guid? RelatedEntityId { get; set; }
    public string? DestinationUrl { get; set; }
    public string EventKeyPrefix { get; set; } = string.Empty;
    public bool IncludeEmail { get; set; } = true;
}

public interface INotificationEmailSender
{
    Task<EmailSendResult> SendAsync(NotificationEmailMessage message, CancellationToken ct = default);
}

public sealed class NotificationEmailOptions
{
    public const string SectionName = "Notifications:Email";

    public bool Enabled { get; set; } = false;
    public string Provider { get; set; } = "NoOp";
    public string FromAddress { get; set; } = "noreply@eduscope.local";
    public string FromName { get; set; } = "EduScope";
    public string? SmtpHost { get; set; }
    public int SmtpPort { get; set; } = 587;
    public bool UseSsl { get; set; } = true;
    public string? SmtpUsername { get; set; }
    public string? SmtpPassword { get; set; }
    public int MaxAttempts { get; set; } = 5;
    public int BaseBackoffSeconds { get; set; } = 30;
    public int MaxBackoffSeconds { get; set; } = 3600;
}

public sealed class NotificationBackgroundOptions
{
    public const string SectionName = "Notifications:BackgroundWorker";

    public bool Enabled { get; set; } = true;
    public int OutboxPollIntervalSeconds { get; set; } = 30;
    public int OutboxBatchSize { get; set; } = 25;
    public int ReminderScanIntervalMinutes { get; set; } = 15;
    public int LeaseDurationSeconds { get; set; } = 120;
}

public sealed class NotificationEmailMessage
{
    public Guid RecipientUserId { get; set; }
    public string ToEmail { get; set; } = string.Empty;
    public string? ToName { get; set; }
    public string Subject { get; set; } = string.Empty;
    public string BodyText { get; set; } = string.Empty;
    public string IdempotencyKey { get; set; } = string.Empty;
}

public sealed class EmailSendResult
{
    public bool Succeeded { get; set; }
    public bool IsDisabled { get; set; }
    public bool IsRetryable { get; set; }
    public string? ProviderMessageId { get; set; }
    public NotificationFailureCategory FailureCategory { get; set; } = NotificationFailureCategory.None;
    public string? SafeErrorMessage { get; set; }
}

public interface INotificationOutboxProcessor
{
    Task<int> ProcessPendingBatchAsync(int batchSize = 25, CancellationToken ct = default);
}

public interface INotificationReminderService
{
    Task<int> ScanAndEnqueueRemindersAsync(CancellationToken ct = default);
}
