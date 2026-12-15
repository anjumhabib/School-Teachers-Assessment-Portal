using System.Net;
using System.Net.Mail;
using System.Net.Sockets;
using System.Security.Authentication;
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
            _logger.LogWarning(
                "Notification email skipped due to invalid recipient address format (RecipientUserId={RecipientUserId}, IdempotencyKey={IdempotencyKey}).",
                message.RecipientUserId,
                message.IdempotencyKey);

            return new EmailSendResult
            {
                Succeeded = false,
                IsRetryable = false,
                FailureCategory = NotificationFailureCategory.InvalidRecipient,
                SafeErrorMessage = "Recipient email address format is invalid."
            };
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (SmtpException ex)
        {
            var (retryable, category, safeMsg) = ClassifySmtpFailure(ex);
            int statusCode = (int)ex.StatusCode;

            _logger.LogWarning(
                "SMTP notification delivery failed (SmtpStatusCode={SmtpStatusCode}, Retryable={Retryable}, Category={Category}, RecipientUserId={RecipientUserId}, IdempotencyKey={IdempotencyKey}).",
                statusCode,
                retryable,
                category,
                message.RecipientUserId,
                message.IdempotencyKey);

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
            var (retryable, category, safeMsg) = ClassifyNonSmtpException(ex);

            _logger.LogWarning(
                "Notification email delivery failed (ExceptionType={ExceptionType}, Retryable={Retryable}, Category={Category}, RecipientUserId={RecipientUserId}, IdempotencyKey={IdempotencyKey}).",
                ex.GetType().Name,
                retryable,
                category,
                message.RecipientUserId,
                message.IdempotencyKey);

            return new EmailSendResult
            {
                Succeeded = false,
                IsRetryable = retryable,
                FailureCategory = category,
                SafeErrorMessage = safeMsg
            };
        }
    }

    internal static (bool IsRetryable, NotificationFailureCategory Category, string SafeMessage) ClassifySmtpFailure(SmtpException ex)
    {
        int code = (int)ex.StatusCode;

        // Check inner exceptions for authentication or network transport issues first
        if (HasInnerException<AuthenticationException>(ex))
        {
            return (false, NotificationFailureCategory.ConfigurationError, "SMTP authentication failed.");
        }

        // SMTP 530 / 535 (authentication / STARTTLS required)
        if (code == 530 || code == 535 || ex.StatusCode == SmtpStatusCode.MustIssueStartTlsFirst)
        {
            return (false, NotificationFailureCategory.ConfigurationError, $"SMTP authentication or TLS configuration failure (status {code}).");
        }

        // All SMTP 4xx replies (421, 450, 451, 452, 454, etc.) are temporary and retryable per RFC 5321
        if (code >= 400 && code <= 499)
        {
            var cat = code == 421 ? NotificationFailureCategory.TransientNetwork : NotificationFailureCategory.TransientNetwork;
            return (true, cat, $"Temporary SMTP delivery failure (status {code}); scheduled for retry.");
        }

        // Permanent SMTP 5xx recipient rejections
        if (ex.StatusCode is SmtpStatusCode.MailboxUnavailable or SmtpStatusCode.UserNotLocalWillForward or SmtpStatusCode.MailboxNameNotAllowed ||
            code is 550 or 551 or 553)
        {
            return (false, NotificationFailureCategory.InvalidRecipient, $"Permanent SMTP recipient rejection (status {code}).");
        }

        // Other permanent SMTP 5xx replies (500-504 syntax/command, 552 storage, 554 transaction failed)
        if (code >= 500 && code <= 599)
        {
            return (false, NotificationFailureCategory.UnexpectedError, $"Permanent SMTP delivery failure (status {code}).");
        }

        // Transport/network failure without a 4xx/5xx SMTP reply code (e.g. GeneralFailure / SocketException / Timeout)
        if (HasInnerException<SocketException>(ex) || HasInnerException<IOException>(ex) || HasInnerException<TimeoutException>(ex) ||
            ex.StatusCode == SmtpStatusCode.GeneralFailure)
        {
            return (true, NotificationFailureCategory.TransientNetwork, "Transient SMTP network or connection failure; scheduled for retry.");
        }

        return (false, NotificationFailureCategory.UnexpectedError, "SMTP delivery failed with an unclassified status.");
    }

    private static (bool IsRetryable, NotificationFailureCategory Category, string SafeMessage) ClassifyNonSmtpException(Exception ex)
    {
        if (HasInnerException<AuthenticationException>(ex))
            return (false, NotificationFailureCategory.ConfigurationError, "SMTP authentication failed.");

        if (HasInnerException<SocketException>(ex) || HasInnerException<IOException>(ex) || HasInnerException<TimeoutException>(ex))
            return (true, NotificationFailureCategory.TransientNetwork, "Transient network or timeout failure; scheduled for retry.");

        return (false, NotificationFailureCategory.UnexpectedError, $"Email delivery failed ({ex.GetType().Name}).");
    }

    private static bool HasInnerException<TException>(Exception ex) where TException : Exception
    {
        for (var cur = ex; cur != null; cur = cur.InnerException)
        {
            if (cur is TException)
                return true;
        }
        return false;
    }
}
