using EduScope.Application.Common.Helpers;
using EduScope.Application.Interfaces;
using EduScope.Domain.Entities.Notifications;
using EduScope.Domain.Enums;
using EduScope.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace EduScope.Infrastructure.Services.Notifications;

public sealed class NotificationDispatcher : INotificationDispatcher
{
    private readonly EduScopeDbContext _context;
    private readonly IOptionsMonitor<NotificationEmailOptions> _emailOptions;

    public NotificationDispatcher(
        EduScopeDbContext context,
        IOptionsMonitor<NotificationEmailOptions> emailOptions)
    {
        _context = context;
        _emailOptions = emailOptions;
    }

    public async Task EnqueueAsync(NotificationDispatchRequest request, CancellationToken ct = default)
    {
        if (request.TenantId == Guid.Empty || request.RecipientUserIds.Count == 0)
            return;

        var candidateIds = request.RecipientUserIds
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToList();

        if (candidateIds.Count == 0)
            return;

        // Resolve currently active users in this tenant (both DomainUser, Membership, and Identity IsActive)
        var activeDomainIds = await _context.DomainUsers
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(u => candidateIds.Contains(u.Id) && !u.IsDeleted && u.IsActive)
            .Select(u => u.Id)
            .ToListAsync(ct);

        if (activeDomainIds.Count == 0)
            return;

        var activeMemberIds = await _context.UserTenantMemberships
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(m => m.TenantId == request.TenantId &&
                        activeDomainIds.Contains(m.UserId) &&
                        !m.IsDeleted &&
                        m.IsActive)
            .Select(m => m.UserId)
            .ToListAsync(ct);

        if (activeMemberIds.Count == 0)
            return;

        var activeIdentityIds = await _context.Users
            .AsNoTracking()
            .Where(u => activeMemberIds.Contains(u.Id) && u.IsActive)
            .Select(u => u.Id)
            .ToListAsync(ct);

        if (activeIdentityIds.Count == 0)
            return;

        var safeDestination = NotificationFormattingHelper.SanitizeDestinationPath(request.DestinationUrl);
        var title = Truncate(request.Title.Trim(), 200);
        var message = Truncate(request.Message.Trim(), 1000);
        var now = DateTime.UtcNow;
        var emailOpts = _emailOptions.CurrentValue;

        var candidateKeys = activeIdentityIds
            .Select(uid => new
            {
                UserId = uid,
                EventKey = BuildEventKey(request.EventKeyPrefix, uid)
            })
            .ToList();

        var keyStrings = candidateKeys.Select(x => x.EventKey).ToList();

        var existingInDb = await _context.Notifications
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(n => !n.IsDeleted &&
                        activeIdentityIds.Contains(n.RecipientUserId) &&
                        keyStrings.Contains(n.EventKey))
            .Select(n => new { n.RecipientUserId, n.EventKey })
            .ToListAsync(ct);

        var existingSet = existingInDb
            .Select(x => (x.RecipientUserId, x.EventKey))
            .ToHashSet();

        foreach (var item in candidateKeys)
        {
            bool alreadyTracked = _context.Notifications.Local.Any(n =>
                !n.IsDeleted &&
                n.RecipientUserId == item.UserId &&
                string.Equals(n.EventKey, item.EventKey, StringComparison.Ordinal));

            if (alreadyTracked || existingSet.Contains((item.UserId, item.EventKey)))
                continue;

            var notification = new Notification
            {
                TenantId = request.TenantId,
                SchoolId = request.SchoolId,
                BranchId = request.BranchId,
                RecipientUserId = item.UserId,
                Type = request.Type,
                Title = title,
                Message = message,
                RelatedEntityType = request.RelatedEntityType,
                RelatedEntityId = request.RelatedEntityId,
                DestinationUrl = safeDestination,
                IsRead = false,
                ReadAtUtc = null,
                DeliveryState = NotificationDeliveryState.Delivered,
                EventKey = item.EventKey,
                CreatedAtUtc = now
            };

            _context.Notifications.Add(notification);

            if (request.IncludeEmail)
            {
                bool outboxExists = _context.NotificationOutboxMessages.Local.Any(o =>
                    !o.IsDeleted &&
                    o.Channel == NotificationChannel.Email &&
                    o.RecipientUserId == item.UserId &&
                    string.Equals(o.EventKey, item.EventKey, StringComparison.Ordinal));

                if (!outboxExists)
                {
                    bool emailEnabled = emailOpts.Enabled;
                    var outbox = new NotificationOutboxMessage
                    {
                        TenantId = request.TenantId,
                        SchoolId = request.SchoolId,
                        BranchId = request.BranchId,
                        Notification = notification,
                        RecipientUserId = item.UserId,
                        Channel = NotificationChannel.Email,
                        Type = request.Type,
                        Subject = title,
                        BodyText = BuildSafeEmailBody(title, message),
                        DestinationPath = safeDestination,
                        EventKey = item.EventKey,
                        Status = emailEnabled ? NotificationDeliveryState.Pending : NotificationDeliveryState.Disabled,
                        AttemptCount = 0,
                        MaxAttempts = Math.Max(1, emailOpts.MaxAttempts),
                        NextAttemptAtUtc = now,
                        FailureCategory = NotificationFailureCategory.None,
                        LastErrorSafe = emailEnabled ? null : "External email delivery is disabled."
                    };

                    _context.NotificationOutboxMessages.Add(outbox);
                }
            }
        }
    }

    private static string BuildEventKey(string prefix, Guid recipientUserId)
    {
        var raw = string.IsNullOrWhiteSpace(prefix)
            ? $"evt:{Guid.NewGuid():N}:u:{recipientUserId:N}"
            : $"{prefix.Trim()}:u:{recipientUserId:N}";
        return raw.Length <= 256 ? raw : raw[..256];
    }

    private static string BuildSafeEmailBody(string title, string message)
        => $"{title}\n\n{message}\n\nPlease sign in to EduScope to view details and take action.";

    private static string Truncate(string value, int maxLen)
        => value.Length <= maxLen ? value : value[..maxLen];
}
