using EduScope.Application.Common.Helpers;
using EduScope.Application.Interfaces;
using EduScope.Domain.Enums;
using EduScope.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EduScope.Infrastructure.Services.Notifications;

public sealed class NotificationReminderService : INotificationReminderService
{
    private readonly EduScopeDbContext _context;
    private readonly INotificationDispatcher _dispatcher;
    private readonly ILogger<NotificationReminderService> _logger;
    private readonly TimeProvider _timeProvider;

    public NotificationReminderService(
        EduScopeDbContext context,
        INotificationDispatcher dispatcher,
        ILogger<NotificationReminderService> logger,
        TimeProvider? timeProvider = null)
    {
        _context = context;
        _dispatcher = dispatcher;
        _logger = logger;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public async Task<int> ScanAndEnqueueRemindersAsync(CancellationToken ct = default)
    {
        int enqueuedCount = 0;

        // Load branch timezones (with tenant fallback)
        var branchTimeZones = await _context.Branches
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(b => !b.IsDeleted && b.IsActive)
            .Select(b => new
            {
                b.Id,
                b.TimeZoneId,
                TenantTimeZoneId = b.Tenant != null ? b.Tenant.TimeZoneId : null
            })
            .ToDictionaryAsync(
                b => b.Id,
                b => !string.IsNullOrWhiteSpace(b.TimeZoneId) && !string.Equals(b.TimeZoneId, "UTC", StringComparison.OrdinalIgnoreCase)
                    ? b.TimeZoneId
                    : (!string.IsNullOrWhiteSpace(b.TenantTimeZoneId) ? b.TenantTimeZoneId! : SchoolDateTimeHelper.DefaultTimeZoneId),
                ct);

        // 1. TaskOccurrences: Upcoming due (due tomorrow) & Overdue (dueDate < localToday)
        // Exclude Approved, Cancelled, Submitted, UnderReview (no longer with evaluator)
        var activeTasks = await _context.TaskOccurrences
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(t => !t.IsDeleted &&
                        (t.Status == TaskOccurrenceStatus.Scheduled ||
                         t.Status == TaskOccurrenceStatus.InProgress ||
                         t.Status == TaskOccurrenceStatus.Returned))
            .ToListAsync(ct);

        foreach (var occ in activeTasks)
        {
            var tzId = branchTimeZones.GetValueOrDefault(occ.BranchId, SchoolDateTimeHelper.DefaultTimeZoneId);
            var localToday = SchoolDateTimeHelper.GetLocalToday(tzId, _timeProvider);
            var dueDate = occ.DueDate.Date;

            if (dueDate == localToday.AddDays(1))
            {
                var eventKeyPrefix = NotificationFormattingHelper.BuildReminderEventKey(
                    "due-soon", "task", occ.Id, dueDate, occ.AssigneeUserId);

                await _dispatcher.EnqueueAsync(new NotificationDispatchRequest
                {
                    TenantId = occ.TenantId,
                    SchoolId = occ.SchoolId,
                    BranchId = occ.BranchId,
                    RecipientUserIds = new[] { occ.AssigneeUserId },
                    Type = NotificationType.AssignmentDueSoon,
                    Title = "Assessment due tomorrow",
                    Message = $"{occ.Title} for {occ.TargetName} is due on {dueDate:MMM d, yyyy}.",
                    RelatedEntityType = "TaskOccurrence",
                    RelatedEntityId = occ.Id,
                    DestinationUrl = $"/tasks/{occ.Id}",
                    EventKeyPrefix = $"task-due-soon:{occ.Id:N}:{dueDate:yyyyMMdd}"
                }, ct);
                enqueuedCount++;
            }
            else if (dueDate < localToday)
            {
                await _dispatcher.EnqueueAsync(new NotificationDispatchRequest
                {
                    TenantId = occ.TenantId,
                    SchoolId = occ.SchoolId,
                    BranchId = occ.BranchId,
                    RecipientUserIds = new[] { occ.AssigneeUserId },
                    Type = NotificationType.AssignmentOverdue,
                    Title = "Assessment overdue",
                    Message = $"{occ.Title} for {occ.TargetName} was due on {dueDate:MMM d, yyyy}.",
                    RelatedEntityType = "TaskOccurrence",
                    RelatedEntityId = occ.Id,
                    DestinationUrl = $"/tasks/{occ.Id}",
                    EventKeyPrefix = $"task-overdue:{occ.Id:N}:{dueDate:yyyyMMdd}"
                }, ct);
                enqueuedCount++;
            }
        }

        // 2. CorrectiveActions: Upcoming due (due tomorrow) & Overdue (dueDate < localToday)
        // Exclude Closed, Resolved, Cancelled, UnderReview
        var activeActions = await _context.CorrectiveActions
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(a => !a.IsDeleted &&
                        (a.Status == ActionStatus.Open ||
                         a.Status == ActionStatus.InProgress ||
                         a.Status == ActionStatus.ReturnedForWork))
            .ToListAsync(ct);

        foreach (var action in activeActions)
        {
            var tzId = branchTimeZones.GetValueOrDefault(action.BranchId, SchoolDateTimeHelper.DefaultTimeZoneId);
            var localToday = SchoolDateTimeHelper.GetLocalToday(tzId, _timeProvider);
            var dueDate = action.DueDate.Date;

            if (dueDate == localToday.AddDays(1))
            {
                await _dispatcher.EnqueueAsync(new NotificationDispatchRequest
                {
                    TenantId = action.TenantId,
                    SchoolId = action.SchoolId,
                    BranchId = action.BranchId,
                    RecipientUserIds = new[] { action.AssignedToUserId },
                    Type = NotificationType.CorrectiveActionDueSoon,
                    Title = "Corrective action due tomorrow",
                    Message = $"'{action.Title}' is due on {dueDate:MMM d, yyyy}.",
                    RelatedEntityType = "CorrectiveAction",
                    RelatedEntityId = action.Id,
                    DestinationUrl = $"/corrective-actions/{action.Id}",
                    EventKeyPrefix = $"ca-due-soon:{action.Id:N}:{dueDate:yyyyMMdd}"
                }, ct);
                enqueuedCount++;
            }
            else if (dueDate < localToday)
            {
                await _dispatcher.EnqueueAsync(new NotificationDispatchRequest
                {
                    TenantId = action.TenantId,
                    SchoolId = action.SchoolId,
                    BranchId = action.BranchId,
                    RecipientUserIds = new[] { action.AssignedToUserId },
                    Type = NotificationType.CorrectiveActionOverdue,
                    Title = "Corrective action overdue",
                    Message = $"'{action.Title}' was due on {dueDate:MMM d, yyyy}.",
                    RelatedEntityType = "CorrectiveAction",
                    RelatedEntityId = action.Id,
                    DestinationUrl = $"/corrective-actions/{action.Id}",
                    EventKeyPrefix = $"ca-overdue:{action.Id:N}:{dueDate:yyyyMMdd}"
                }, ct);
                enqueuedCount++;
            }
        }

        // 3. Released Teacher Observations awaiting acknowledgement (released >= 1 school day ago, not yet acknowledged)
        var unacknowledgedObservations = await _context.AssessmentInstances
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Include(a => a.TaskOccurrence)
            .Where(a => !a.IsDeleted &&
                        a.TargetType == AssessmentTargetType.Teacher &&
                        a.Status == AssessmentStatus.Approved &&
                        a.IsReleased &&
                        a.ReleasedAtUtc.HasValue &&
                        !a.AcknowledgedAtUtc.HasValue &&
                        a.TargetId != Guid.Empty)
            .ToListAsync(ct);

        foreach (var obs in unacknowledgedObservations)
        {
            var tzId = branchTimeZones.GetValueOrDefault(obs.BranchId, SchoolDateTimeHelper.DefaultTimeZoneId);
            var tz = SchoolDateTimeHelper.ResolveTimeZone(tzId);
            var localToday = SchoolDateTimeHelper.GetLocalToday(tzId, _timeProvider);
            var releasedLocalDate = TimeZoneInfo.ConvertTimeFromUtc(
                DateTime.SpecifyKind(obs.ReleasedAtUtc!.Value, DateTimeKind.Utc), tz).Date;

            // Conservative single reminder once released for at least 1 school-local day
            if (releasedLocalDate < localToday)
            {
                var titleText = obs.TaskOccurrence?.Title ?? "Classroom Observation";
                await _dispatcher.EnqueueAsync(new NotificationDispatchRequest
                {
                    TenantId = obs.TenantId,
                    SchoolId = obs.SchoolId,
                    BranchId = obs.BranchId,
                    RecipientUserIds = new[] { obs.TargetId },
                    Type = NotificationType.ObservationAcknowledgementReminder,
                    Title = "Observation awaiting your acknowledgement",
                    Message = $"Your {titleText} feedback is waiting for your acknowledgement.",
                    RelatedEntityType = "AssessmentInstance",
                    RelatedEntityId = obs.Id,
                    DestinationUrl = $"/observations/{obs.Id}",
                    EventKeyPrefix = $"obs-ack-rem:{obs.Id:N}:{releasedLocalDate:yyyyMMdd}"
                }, ct);
                enqueuedCount++;
            }
        }

        if (_context.ChangeTracker.HasChanges())
        {
            try
            {
                await _context.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex)
            {
                _logger.LogWarning(ex, "Reminder scan encountered a concurrent duplicate key and skipped already-enqueued reminders.");
                _context.ChangeTracker.Clear();
            }
        }

        return enqueuedCount;
    }
}
