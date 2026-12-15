using System.Net.Mail;
using System.Net.Sockets;
using System.Security.Authentication;
using EduScope.Application.Common.Helpers;
using EduScope.Application.Interfaces;
using EduScope.Domain.Enums;
using EduScope.Infrastructure.Services.Notifications;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace EduScope.UnitTests;

public class Phase81NotificationsUnitTests
{
    [Theory]
    [InlineData("/tasks/1234", "/tasks/1234")]
    [InlineData("/reviews?instanceId=abc", "/reviews?instanceId=abc")]
    [InlineData("/observations/abc", "/observations/abc")]
    [InlineData("/corrective-actions/abc", "/corrective-actions/abc")]
    [InlineData("https://evil.com/phish", "/notifications")]
    [InlineData("//evil.com/phish", "/notifications")]
    [InlineData("/\\evil.com", "/notifications")]
    [InlineData("javascript:alert(1)", "/notifications")]
    [InlineData("/admin/secret", "/notifications")]
    [InlineData("/tasks/abc\r\nLocation: https://evil.com", "/notifications")]
    [InlineData(null, "/notifications")]
    public void SanitizeDestinationPath_EnforcesBoundedSafeRoutes(string? input, string expected)
    {
        var actual = NotificationFormattingHelper.SanitizeDestinationPath(input);
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void ComputeNextAttemptUtc_UsesBoundedExponentialBackoff()
    {
        var now = new DateTime(2026, 12, 15, 10, 0, 0, DateTimeKind.Utc);

        Assert.Equal(now.AddSeconds(30), NotificationFormattingHelper.ComputeNextAttemptUtc(now, 1, 30, 300));
        Assert.Equal(now.AddSeconds(60), NotificationFormattingHelper.ComputeNextAttemptUtc(now, 2, 30, 300));
        Assert.Equal(now.AddSeconds(120), NotificationFormattingHelper.ComputeNextAttemptUtc(now, 3, 30, 300));
        Assert.Equal(now.AddSeconds(240), NotificationFormattingHelper.ComputeNextAttemptUtc(now, 4, 30, 300));
        Assert.Equal(now.AddSeconds(300), NotificationFormattingHelper.ComputeNextAttemptUtc(now, 5, 30, 300));
    }

    [Fact]
    public void RedactSafeError_StripsSensitiveTokensAndPasswords()
    {
        var raw = "SMTP failed at /auth/reset-password?userId=1&token=SECRET123\npassword=hunter2";
        var redacted = NotificationFormattingHelper.RedactSafeError(raw);

        Assert.DoesNotContain("SECRET123", redacted, StringComparison.Ordinal);
        Assert.DoesNotContain("hunter2", redacted, StringComparison.Ordinal);
        Assert.DoesNotContain("\n", redacted, StringComparison.Ordinal);
        Assert.Contains("[REDACTED]", redacted, StringComparison.Ordinal);
    }

    [Fact]
    public void FormatLocalTimestamp_RespectsSchoolLocalTimezoneAcrossMidnight()
    {
        // 2026-12-14 20:30 UTC == 2026-12-15 01:30 PKT (+05:00)
        var utcCreated = new DateTime(2026, 12, 14, 20, 30, 0, DateTimeKind.Utc);
        var utcNow = new DateTime(2026, 12, 15, 5, 0, 0, DateTimeKind.Utc); // 10:00 AM PKT Dec 15

        var formatted = NotificationFormattingHelper.FormatLocalTimestamp(utcCreated, "Pakistan Standard Time", utcNow);
        Assert.Equal("Today, 1:30 AM", formatted);
    }

    [Fact]
    public void BuildReminderEventKey_IsDeterministicPerWindow()
    {
        var entityId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var userId = Guid.Parse("22222222-2222-2222-2222-222222222222");
        var date = new DateTime(2026, 12, 15);

        var k1 = NotificationFormattingHelper.BuildReminderEventKey("overdue", "task", entityId, date, userId);
        var k2 = NotificationFormattingHelper.BuildReminderEventKey("overdue", "task", entityId, date, userId);
        var k3 = NotificationFormattingHelper.BuildReminderEventKey("overdue", "task", entityId, date.AddDays(1), userId);

        Assert.Equal(k1, k2);
        Assert.NotEqual(k1, k3);
    }

    [Fact]
    public async Task NoOpNotificationEmailSender_DoesNotSendWhenDisabled()
    {
        var sender = new NoOpNotificationEmailSender(
            Options.Create(new NotificationEmailOptions { Enabled = false, Provider = "NoOp" }),
            NullLogger<NoOpNotificationEmailSender>.Instance);

        var result = await sender.SendAsync(new NotificationEmailMessage
        {
            RecipientUserId = Guid.NewGuid(),
            ToEmail = "teacher@greenfield.edu.pk",
            Subject = "Test",
            BodyText = "Body",
            IdempotencyKey = "k1"
        });

        Assert.False(result.Succeeded);
        Assert.True(result.IsDisabled);
        Assert.False(result.IsRetryable);
        Assert.Equal(NotificationFailureCategory.None, result.FailureCategory);
    }

    [Theory]
    [InlineData(SmtpStatusCode.ServiceNotAvailable, true, NotificationFailureCategory.TransientNetwork)]
    [InlineData(SmtpStatusCode.MailboxBusy, true, NotificationFailureCategory.TransientNetwork)]
    [InlineData(SmtpStatusCode.LocalErrorInProcessing, true, NotificationFailureCategory.TransientNetwork)]
    [InlineData(SmtpStatusCode.InsufficientStorage, true, NotificationFailureCategory.TransientNetwork)]
    [InlineData(SmtpStatusCode.MailboxUnavailable, false, NotificationFailureCategory.InvalidRecipient)]
    [InlineData(SmtpStatusCode.MailboxNameNotAllowed, false, NotificationFailureCategory.InvalidRecipient)]
    [InlineData(SmtpStatusCode.TransactionFailed, false, NotificationFailureCategory.UnexpectedError)]
    [InlineData(SmtpStatusCode.MustIssueStartTlsFirst, false, NotificationFailureCategory.ConfigurationError)]
    public void SmtpClassifyFailure_Handles4xx5xxAndRedactsRawMessage(
        SmtpStatusCode statusCode,
        bool expectedRetryable,
        NotificationFailureCategory expectedCategory)
    {
        const string secretMarker = "SYNTHETIC_SMTP_SECRET_UNIT_MARKER";
        var ex = new SmtpException(statusCode, $"Remote server said: {secretMarker}");

        var (retryable, category, safeMsg) = SmtpNotificationEmailSender.ClassifySmtpFailure(ex);

        Assert.Equal(expectedRetryable, retryable);
        Assert.Equal(expectedCategory, category);
        Assert.DoesNotContain(secretMarker, safeMsg, StringComparison.Ordinal);
    }

    [Fact]
    public void SmtpClassifyFailure_HandlesNetworkAndAuthInnerExceptions()
    {
        var netEx = new SmtpException("raw host detail", new SocketException((int)SocketError.TimedOut));
        var (netRetry, netCat, _) = SmtpNotificationEmailSender.ClassifySmtpFailure(netEx);
        Assert.True(netRetry);
        Assert.Equal(NotificationFailureCategory.TransientNetwork, netCat);

        var authEx = new SmtpException("raw auth detail", new AuthenticationException("bad secret"));
        var (authRetry, authCat, _) = SmtpNotificationEmailSender.ClassifySmtpFailure(authEx);
        Assert.False(authRetry);
        Assert.Equal(NotificationFailureCategory.ConfigurationError, authCat);
    }
}
