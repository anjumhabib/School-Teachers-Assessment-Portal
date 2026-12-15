using EduScope.Application.Common.Helpers;
using EduScope.Domain.Enums;

namespace EduScope.Application.Common.Helpers;

public static class NotificationFormattingHelper
{
    private static readonly string[] AllowedDestinationPrefixes =
    [
        "/tasks",
        "/reviews",
        "/observations",
        "/corrective-actions",
        "/assignments",
        "/notifications",
        "/dashboard"
    ];

    public static string SanitizeDestinationPath(string? destination)
    {
        if (string.IsNullOrWhiteSpace(destination))
            return "/notifications";

        var trimmed = destination.Trim();
        if (!trimmed.StartsWith('/') || trimmed.StartsWith("//") || trimmed.StartsWith("/\\"))
            return "/notifications";

        if (trimmed.Contains("://", StringComparison.Ordinal) ||
            trimmed.Contains('\r') ||
            trimmed.Contains('\n'))
        {
            return "/notifications";
        }

        foreach (var prefix in AllowedDestinationPrefixes)
        {
            if (string.Equals(trimmed, prefix, StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith(prefix + "/", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith(prefix + "?", StringComparison.OrdinalIgnoreCase))
            {
                return trimmed;
            }
        }

        return "/notifications";
    }

    public static DateTime ComputeNextAttemptUtc(DateTime utcNow, int attemptCount, int baseBackoffSeconds = 30, int maxBackoffSeconds = 3600)
    {
        int safeAttempt = Math.Max(1, attemptCount);
        int safeBase = Math.Max(5, baseBackoffSeconds);
        int safeMax = Math.Max(safeBase, maxBackoffSeconds);

        double multiplier = Math.Pow(2, Math.Min(safeAttempt - 1, 10));
        double delaySeconds = Math.Min(safeBase * multiplier, safeMax);
        return utcNow.AddSeconds(delaySeconds);
    }

    public static string RedactSafeError(string? rawError, int maxLength = 500)
    {
        if (string.IsNullOrWhiteSpace(rawError))
            return "Delivery failed.";

        var cleaned = rawError
            .Replace("\r", " ", StringComparison.Ordinal)
            .Replace("\n", " ", StringComparison.Ordinal)
            .Trim();

        // Strip common secret-bearing query/header fragments if accidentally present
        int tokenIdx = cleaned.IndexOf("token=", StringComparison.OrdinalIgnoreCase);
        if (tokenIdx >= 0)
            cleaned = cleaned[..tokenIdx] + "token=[REDACTED]";

        int passIdx = cleaned.IndexOf("password", StringComparison.OrdinalIgnoreCase);
        if (passIdx >= 0)
            cleaned = cleaned[..passIdx] + "[REDACTED]";

        if (cleaned.Length > maxLength)
            cleaned = cleaned[..maxLength];

        return cleaned;
    }

    public static string GetCategoryLabel(NotificationType type) => type switch
    {
        NotificationType.AssignmentCreated or
        NotificationType.AssignmentReassigned or
        NotificationType.AssignmentDueSoon or
        NotificationType.AssignmentOverdue => "Task",

        NotificationType.ReviewAwaitingAction or
        NotificationType.AssessmentReturned or
        NotificationType.AssessmentApproved => "Review",

        NotificationType.ObservationReleased or
        NotificationType.ObservationAcknowledgementReminder => "Observation",

        NotificationType.CorrectiveActionAssigned or
        NotificationType.CorrectiveActionReassigned or
        NotificationType.CorrectiveActionSubmitted or
        NotificationType.CorrectiveActionReturned or
        NotificationType.CorrectiveActionVerified or
        NotificationType.CorrectiveActionDueSoon or
        NotificationType.CorrectiveActionOverdue => "Corrective Action",

        _ => "Alert"
    };

    public static string GetIcon(NotificationType type) => type switch
    {
        NotificationType.AssignmentCreated or NotificationType.AssignmentReassigned => "☑",
        NotificationType.AssignmentDueSoon or NotificationType.CorrectiveActionDueSoon => "⏱",
        NotificationType.AssignmentOverdue or NotificationType.CorrectiveActionOverdue => "⚠",
        NotificationType.ReviewAwaitingAction => "✓",
        NotificationType.AssessmentReturned or NotificationType.CorrectiveActionReturned => "↩",
        NotificationType.AssessmentApproved or NotificationType.CorrectiveActionVerified => "★",
        NotificationType.ObservationReleased or NotificationType.ObservationAcknowledgementReminder => "◈",
        NotificationType.CorrectiveActionAssigned or NotificationType.CorrectiveActionReassigned or NotificationType.CorrectiveActionSubmitted => "⚑",
        _ => "🔔"
    };

    public static string FormatLocalTimestamp(DateTime utcTimestamp, string? timeZoneId, DateTime? utcNowOverride = null)
    {
        var tz = SchoolDateTimeHelper.ResolveTimeZone(timeZoneId);
        var localTime = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utcTimestamp, DateTimeKind.Utc), tz);
        var localNow = TimeZoneInfo.ConvertTimeFromUtc(
            DateTime.SpecifyKind(utcNowOverride ?? DateTime.UtcNow, DateTimeKind.Utc),
            tz);

        if (localTime.Date == localNow.Date)
            return $"Today, {localTime:h:mm tt}";
        if (localTime.Date == localNow.Date.AddDays(-1))
            return $"Yesterday, {localTime:h:mm tt}";

        return localTime.ToString("MMM d, yyyy · h:mm tt");
    }

    public static string FormatRelativeTime(DateTime utcTimestamp, DateTime? utcNowOverride = null)
    {
        var now = utcNowOverride ?? DateTime.UtcNow;
        var diff = now - DateTime.SpecifyKind(utcTimestamp, DateTimeKind.Utc);
        if (diff.TotalSeconds < 60)
            return "Just now";
        if (diff.TotalMinutes < 60)
            return $"{(int)diff.TotalMinutes}m ago";
        if (diff.TotalHours < 24)
            return $"{(int)diff.TotalHours}h ago";
        if (diff.TotalDays < 7)
            return $"{(int)diff.TotalDays}d ago";
        return $"{(int)(diff.TotalDays / 7)}w ago";
    }

    public static string BuildReminderEventKey(string kind, string entityType, Guid entityId, DateTime localWindowDate, Guid recipientUserId)
        => $"reminder:{kind}:{entityType}:{entityId:N}:{localWindowDate:yyyyMMdd}:u:{recipientUserId:N}";
}
