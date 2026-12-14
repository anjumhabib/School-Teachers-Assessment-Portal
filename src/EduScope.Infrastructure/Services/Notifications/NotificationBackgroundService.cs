using EduScope.Application.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EduScope.Infrastructure.Services.Notifications;

public sealed class NotificationBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IOptionsMonitor<NotificationBackgroundOptions> _optionsMonitor;
    private readonly ILogger<NotificationBackgroundService> _logger;
    private DateTime _lastReminderScanUtc = DateTime.MinValue;

    public NotificationBackgroundService(
        IServiceScopeFactory scopeFactory,
        IOptionsMonitor<NotificationBackgroundOptions> optionsMonitor,
        ILogger<NotificationBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _optionsMonitor = optionsMonitor;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var initialOpts = _optionsMonitor.CurrentValue;
        if (!initialOpts.Enabled)
        {
            _logger.LogInformation("NotificationBackgroundService is disabled by configuration.");
            return;
        }

        _logger.LogInformation("NotificationBackgroundService started.");

        // Brief startup delay to allow migrations/seeding to complete cleanly
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            var opts = _optionsMonitor.CurrentValue;
            if (!opts.Enabled)
            {
                await DelaySafelyAsync(TimeSpan.FromSeconds(30), stoppingToken);
                continue;
            }

            try
            {
                using var scope = _scopeFactory.CreateScope();

                var outboxProcessor = scope.ServiceProvider.GetRequiredService<INotificationOutboxProcessor>();
                await outboxProcessor.ProcessPendingBatchAsync(opts.OutboxBatchSize, stoppingToken);

                var now = DateTime.UtcNow;
                var reminderInterval = TimeSpan.FromMinutes(Math.Max(1, opts.ReminderScanIntervalMinutes));
                if (now - _lastReminderScanUtc >= reminderInterval)
                {
                    var reminderService = scope.ServiceProvider.GetRequiredService<INotificationReminderService>();
                    await reminderService.ScanAndEnqueueRemindersAsync(stoppingToken);
                    _lastReminderScanUtc = now;
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "NotificationBackgroundService cycle failed; will retry on next interval.");
            }

            var pollDelay = TimeSpan.FromSeconds(Math.Clamp(opts.OutboxPollIntervalSeconds, 5, 300));
            await DelaySafelyAsync(pollDelay, stoppingToken);
        }

        _logger.LogInformation("NotificationBackgroundService stopped gracefully.");
    }

    private static async Task DelaySafelyAsync(TimeSpan delay, CancellationToken ct)
    {
        try
        {
            await Task.Delay(delay, ct);
        }
        catch (OperationCanceledException)
        {
            // Graceful shutdown
        }
    }
}
