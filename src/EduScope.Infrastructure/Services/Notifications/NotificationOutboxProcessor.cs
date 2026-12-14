using EduScope.Application.Common.Helpers;
using EduScope.Application.Interfaces;
using EduScope.Domain.Enums;
using EduScope.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EduScope.Infrastructure.Services.Notifications;

public sealed class NotificationOutboxProcessor : INotificationOutboxProcessor
{
    private readonly EduScopeDbContext _context;
    private readonly INotificationEmailSender _emailSender;
    private readonly IOptionsMonitor<NotificationEmailOptions> _emailOptions;
    private readonly IOptionsMonitor<NotificationBackgroundOptions> _backgroundOptions;
    private readonly ILogger<NotificationOutboxProcessor> _logger;
    private readonly string _instanceId;

    public NotificationOutboxProcessor(
        EduScopeDbContext context,
        INotificationEmailSender emailSender,
        IOptionsMonitor<NotificationEmailOptions> emailOptions,
        IOptionsMonitor<NotificationBackgroundOptions> backgroundOptions,
        ILogger<NotificationOutboxProcessor> logger)
    {
        _context = context;
        _emailSender = emailSender;
        _emailOptions = emailOptions;
        _backgroundOptions = backgroundOptions;
        _logger = logger;
        _instanceId = $"{Environment.MachineName}:{Environment.ProcessId}:{Guid.NewGuid():N}"[..Math.Min(64, $"{Environment.MachineName}:{Environment.ProcessId}:{Guid.NewGuid():N}".Length)];
    }

    public async Task<int> ProcessPendingBatchAsync(int batchSize = 25, CancellationToken ct = default)
    {
        int boundedBatch = Math.Clamp(batchSize, 1, 100);
        var now = DateTime.UtcNow;
        var bgOpts = _backgroundOptions.CurrentValue;
        var leaseUntil = now.AddSeconds(Math.Clamp(bgOpts.LeaseDurationSeconds, 30, 600));

        var candidateIds = await _context.NotificationOutboxMessages
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(m => !m.IsDeleted &&
                        ((m.Status == NotificationDeliveryState.Pending || m.Status == NotificationDeliveryState.FailedRetryable) &&
                         m.NextAttemptAtUtc <= now &&
                         (!m.LockedUntilUtc.HasValue || m.LockedUntilUtc.Value < now)
                         ||
                         (m.Status == NotificationDeliveryState.Processing &&
                          m.LockedUntilUtc.HasValue &&
                          m.LockedUntilUtc.Value < now)))
            .OrderBy(m => m.NextAttemptAtUtc)
            .ThenBy(m => m.CreatedAtUtc)
            .Select(m => m.Id)
            .Take(boundedBatch)
            .ToListAsync(ct);

        if (candidateIds.Count == 0)
            return 0;

        int processed = 0;
        var emailOpts = _emailOptions.CurrentValue;

        foreach (var id in candidateIds)
        {
            if (ct.IsCancellationRequested)
                break;

            // Atomic SQL claim: only one worker/instance can win this row
            int claimed = await _context.NotificationOutboxMessages
                .IgnoreQueryFilters()
                .Where(m => m.Id == id &&
                            !m.IsDeleted &&
                            (((m.Status == NotificationDeliveryState.Pending || m.Status == NotificationDeliveryState.FailedRetryable) &&
                              m.NextAttemptAtUtc <= now &&
                              (!m.LockedUntilUtc.HasValue || m.LockedUntilUtc.Value < now))
                             ||
                             (m.Status == NotificationDeliveryState.Processing &&
                              m.LockedUntilUtc.HasValue &&
                              m.LockedUntilUtc.Value < now)))
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(m => m.Status, NotificationDeliveryState.Processing)
                    .SetProperty(m => m.LockedUntilUtc, leaseUntil)
                    .SetProperty(m => m.LockedByInstance, _instanceId), ct);

            if (claimed == 0)
                continue;

            var msg = await _context.NotificationOutboxMessages
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(m => m.Id == id && !m.IsDeleted, ct);

            if (msg == null)
                continue;

            // Ensure RowVersion and lease fields reflect the atomic ExecuteUpdateAsync claim
            await _context.Entry(msg).ReloadAsync(ct);

            processed++;

            if (!emailOpts.Enabled)
            {
                msg.Status = NotificationDeliveryState.Disabled;
                msg.LockedUntilUtc = null;
                msg.LockedByInstance = null;
                msg.FailureCategory = NotificationFailureCategory.None;
                msg.LastErrorSafe = "External email delivery is disabled.";
                await _context.SaveChangesAsync(ct);
                continue;
            }

            var recipient = await _context.Users
                .AsNoTracking()
                .Where(u => u.Id == msg.RecipientUserId)
                .Select(u => new { u.Email, u.FullName, u.IsActive })
                .FirstOrDefaultAsync(ct);

            if (recipient == null || !recipient.IsActive || string.IsNullOrWhiteSpace(recipient.Email))
            {
                msg.AttemptCount++;
                msg.Status = NotificationDeliveryState.FailedPermanent;
                msg.FailureCategory = NotificationFailureCategory.InvalidRecipient;
                msg.LastErrorSafe = "Recipient account is inactive or has no email address.";
                msg.LockedUntilUtc = null;
                msg.LockedByInstance = null;
                await _context.SaveChangesAsync(ct);
                continue;
            }

            var result = await _emailSender.SendAsync(new NotificationEmailMessage
            {
                RecipientUserId = msg.RecipientUserId,
                ToEmail = recipient.Email,
                ToName = recipient.FullName,
                Subject = msg.Subject,
                BodyText = msg.BodyText,
                IdempotencyKey = msg.EventKey
            }, ct);

            var completedAt = DateTime.UtcNow;
            msg.LockedUntilUtc = null;
            msg.LockedByInstance = null;

            if (result.Succeeded)
            {
                msg.AttemptCount++;
                msg.Status = NotificationDeliveryState.Delivered;
                msg.SentAtUtc = completedAt;
                msg.ProviderMessageId = result.ProviderMessageId;
                msg.FailureCategory = NotificationFailureCategory.None;
                msg.LastErrorSafe = null;
            }
            else if (result.IsDisabled)
            {
                msg.Status = NotificationDeliveryState.Disabled;
                msg.FailureCategory = NotificationFailureCategory.None;
                msg.LastErrorSafe = "External email delivery is disabled.";
            }
            else
            {
                msg.AttemptCount++;
                msg.FailureCategory = result.FailureCategory;
                msg.LastErrorSafe = NotificationFormattingHelper.RedactSafeError(result.SafeErrorMessage);

                if (result.IsRetryable && msg.AttemptCount < msg.MaxAttempts)
                {
                    msg.Status = NotificationDeliveryState.FailedRetryable;
                    msg.NextAttemptAtUtc = NotificationFormattingHelper.ComputeNextAttemptUtc(
                        completedAt,
                        msg.AttemptCount,
                        emailOpts.BaseBackoffSeconds,
                        emailOpts.MaxBackoffSeconds);
                }
                else
                {
                    msg.Status = NotificationDeliveryState.FailedPermanent;
                }
            }

            await _context.SaveChangesAsync(ct);
        }

        if (processed > 0)
        {
            _logger.LogInformation("Notification outbox processed {Count} message(s) on instance {InstanceId}.", processed, _instanceId);
        }

        return processed;
    }
}
