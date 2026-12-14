using System.Net;
using System.Net.Mail;
using EduScope.Application.Common.Helpers;
using EduScope.Application.Interfaces;
using EduScope.Domain.Enums;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EduScope.Infrastructure.Services.Notifications;

public sealed class NoOpNotificationEmailSender : INotificationEmailSender
{
    private readonly ILogger<NoOpNotificationEmailSender> _logger;
    private readonly NotificationEmailOptions _options;

    public NoOpNotificationEmailSender(
        IOptions<NotificationEmailOptions> options,
        ILogger<NoOpNotificationEmailSender> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public Task<EmailSendResult> SendAsync(NotificationEmailMessage message, CancellationToken ct = default)
    {
        _logger.LogInformation(
            "Email delivery skipped by NoOp adapter (Enabled={Enabled}, Provider={Provider}, RecipientUserId={RecipientUserId}, IdempotencyKey={IdempotencyKey}).",
            _options.Enabled,
            _options.Provider,
            message.RecipientUserId,
            message.IdempotencyKey);

        return Task.FromResult(new EmailSendResult
        {
            Succeeded = false,
            IsDisabled = true,
            IsRetryable = false,
            FailureCategory = NotificationFailureCategory.None,
            SafeErrorMessage = "External email delivery is disabled."
        });
    }
}

public sealed class SmtpNotificationEmailSender : INotificationEmailSender
{
    private readonly IOptionsMonitor<NotificationEmailOptions> _optionsMonitor;
    private readonly ILogger<SmtpNotificationEmailSender> _logger;

    public SmtpNotificationEmailSender(
        IOptionsMonitor<NotificationEmailOptions> optionsMonitor,
        ILogger<SmtpNotificationEmailSender> logger)
    {
        _optionsMonitor = optionsMonitor;
        _logger = logger;
    }

    public async Task<EmailSendResult> SendAsync(NotificationEmailMessage message, CancellationToken ct = default)
    {
        var opts = _optionsMonitor.CurrentValue;
        if (!opts.Enabled || !string.Equals(opts.Provider, "Smtp", StringComparison.OrdinalIgnoreCase))
        {
            return new EmailSendResult
            {
                Succeeded = false,
                IsDisabled = true,
                IsRetryable = false,
                FailureCategory = NotificationFailureCategory.None,
                SafeErrorMessage = "External email delivery is disabled."
            };
        }

        if (string.IsNullOrWhiteSpace(opts.SmtpHost) || string.IsNullOrWhiteSpace(opts.FromAddress))
        {
            return new EmailSendResult
            {
                Succeeded = false,
                IsDisabled = false,
                IsRetryable = false,
                FailureCategory = NotificationFailureCategory.ConfigurationError,
                SafeErrorMessage = "SMTP host or sender address is not configured."
            };
        }

        if (string.IsNullOrWhiteSpace(message.ToEmail))
        {
            return new EmailSendResult
            {
                Succeeded = false,
                IsDisabled = false,
                IsRetryable = false,
                FailureCategory = NotificationFailureCategory.InvalidRecipient,
                SafeErrorMessage = "Recipient email address is missing."
            };
        }

        try
        {
            using var mail = new MailMessage
            {
                From = new MailAddress(opts.FromAddress, opts.FromName),
                Subject = message.Subject,
                Body = message.BodyText,
                IsBodyHtml = false
            };
            mail.To.Add(new MailAddress(message.ToEmail, message.ToName ?? string.Empty));
            if (!string.IsNullOrWhiteSpace(message.IdempotencyKey))
            {
                mail.Headers.Add("X-EduScope-Idempotency-Key", message.IdempotencyKey);
            }

            using var smtp = new SmtpClient(opts.SmtpHost, opts.SmtpPort)
            {
                EnableSsl = opts.UseSsl,
                DeliveryMethod = SmtpDeliveryMethod.Network,
                Timeout = 15000
            };

            if (!string.IsNullOrWhiteSpace(opts.SmtpUsername) && !string.IsNullOrWhiteSpace(opts.SmtpPassword))
            {
                smtp.Credentials = new NetworkCredential(opts.SmtpUsername, opts.SmtpPassword);
            }

            await smtp.SendMailAsync(mail, ct);

            var providerId = $"smtp:{Guid.NewGuid():N}";
            _logger.LogInformation(
                "Notification email dispatched via SMTP to RecipientUserId={RecipientUserId}, IdempotencyKey={IdempotencyKey}, ProviderMessageId={ProviderMessageId}.",
                message.RecipientUserId,
                message.IdempotencyKey,
                providerId);

            return new EmailSendResult
            {
                Succeeded = true,
                IsDisabled = false,
                IsRetryable = false,
                ProviderMessageId = providerId,
                FailureCategory = NotificationFailureCategory.None
            };
        }
        catch (FormatException)
        {
            return new EmailSendResult
            {
                Succeeded = false,
                IsRetryable = false,
                FailureCategory = NotificationFailureCategory.InvalidRecipient,
                SafeErrorMessage = "Recipient email address format is invalid."
            };
        }
        catch (SmtpException ex)
        {
            bool retryable = ex.StatusCode is SmtpStatusCode.ServiceNotAvailable
                or SmtpStatusCode.MailboxBusy
                or SmtpStatusCode.TransactionFailed
                or SmtpStatusCode.GeneralFailure;

            var category = ex.StatusCode == SmtpStatusCode.MailboxUnavailable
                ? NotificationFailureCategory.InvalidRecipient
                : NotificationFailureCategory.TransientNetwork;

            var safeMsg = NotificationFormattingHelper.RedactSafeError($"SMTP {ex.StatusCode}: {ex.Message}");
            _logger.LogWarning(
                "SMTP notification delivery failed (Retryable={Retryable}, Category={Category}, RecipientUserId={RecipientUserId}): {SafeError}",
                retryable,
                category,
                message.RecipientUserId,
                safeMsg);

            return new EmailSendResult
            {
                Succeeded = false,
                IsRetryable = retryable,
                FailureCategory = category,
                SafeErrorMessage = safeMsg
            };
        }
        catch (Exception ex)
        {
            var safeMsg = NotificationFormattingHelper.RedactSafeError(ex.Message);
            _logger.LogWarning(
                "Unexpected notification email failure (RecipientUserId={RecipientUserId}): {SafeError}",
                message.RecipientUserId,
                safeMsg);

            return new EmailSendResult
            {
                Succeeded = false,
                IsRetryable = true,
                FailureCategory = NotificationFailureCategory.UnexpectedError,
                SafeErrorMessage = safeMsg
            };
        }
    }
}
