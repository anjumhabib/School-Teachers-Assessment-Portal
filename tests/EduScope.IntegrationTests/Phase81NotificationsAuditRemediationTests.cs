using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text;
using EduScope.Application.Interfaces;
using EduScope.Contracts.Auth;
using EduScope.Contracts.Common;
using EduScope.Contracts.Notifications;
using EduScope.Contracts.Tasks;
using EduScope.Domain.Entities.Identity;
using EduScope.Domain.Entities.Notifications;
using EduScope.Domain.Entities.Tenancy;
using EduScope.Domain.Enums;
using EduScope.Infrastructure.Persistence;
using EduScope.Infrastructure.Services.Notifications;
using EduScope.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Xunit;

namespace EduScope.IntegrationTests;

[Collection(EduScopeTestCollection.Name)]
public class Phase81NotificationsAuditRemediationTests : IClassFixture<EduScopeApiTestFactory>
{
    private readonly EduScopeApiTestFactory _factory;
    private readonly HttpClient _client;

    public Phase81NotificationsAuditRemediationTests(EduScopeApiTestFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    private async Task<string> GetTokenAsync(string email, string password = "Password123!")
    {
        var response = await _client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, password));
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<LoginResponse>>();
        return body!.Data!.Token;
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, string token, object? payload = null, string? branchHeader = null)
    {
        using var req = new HttpRequestMessage(method, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (!string.IsNullOrEmpty(branchHeader))
            req.Headers.Add("X-Branch-Context", branchHeader);
        if (payload != null)
            req.Content = JsonContent.Create(payload);
        return await _client.SendAsync(req);
    }

    [Fact]
    public async Task B1_TransferredCoordinator_CannotAccessOldSchoolNotificationsOrTasks_WhileSameSchoolAndExplicitGrantsWork()
    {
        var principalToken = await GetTokenAsync("nadia@greenfield.edu.pk");
        var sanaOldToken = await GetTokenAsync("sana@greenfield.edu.pk");

        Guid tenantId;
        Guid schoolAId;
        Guid branchA1Id;
        Guid branchA2Id = Guid.NewGuid();
        Guid schoolBId = Guid.NewGuid();
        Guid branchB1Id = Guid.NewGuid();
        Guid sanaId;
        Guid teacherId;
        Guid templateId;
        Guid sessionId;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var sana = await db.DomainUsers.FirstAsync(u => u.Email == "sana@greenfield.edu.pk");
            var teacher = await db.DomainUsers.FirstAsync(u => u.Email == "ayesha@greenfield.edu.pk");
            tenantId = await db.UserTenantMemberships.IgnoreQueryFilters()
                .Where(m => m.UserId == sana.Id && !m.IsDeleted)
                .Select(m => m.TenantId)
                .FirstAsync();

            var schoolA = await db.Schools.IgnoreQueryFilters().FirstAsync(s => s.TenantId == tenantId && !s.IsDeleted);
            var branchA1 = await db.Branches.IgnoreQueryFilters()
                .Where(b => b.SchoolId == schoolA.Id && !b.IsDeleted && b.IsActive)
                .OrderBy(b => b.CreatedAtUtc)
                .FirstAsync();
            var tmpl = await db.AssessmentTemplates.IgnoreQueryFilters()
                .FirstAsync(t => t.TenantId == tenantId && t.TargetType == AssessmentTargetType.Teacher && t.TemplateType == TemplateType.Assessment && !t.IsDeleted);
            var session = await db.AcademicSessions.IgnoreQueryFilters()
                .Where(s => s.BranchId == branchA1.Id && !s.IsDeleted && !s.IsClosed)
                .OrderByDescending(s => s.IsCurrent)
                .ThenBy(s => s.CreatedAtUtc)
                .FirstAsync();

            schoolAId = schoolA.Id;
            branchA1Id = branchA1.Id;
            sanaId = sana.Id;
            teacherId = teacher.Id;
            templateId = tmpl.Id;
            sessionId = session.Id;

            // Create second branch in School A (for cross-branch explicit grant test) + School B / Branch B1 (for transfer test)
            db.Branches.Add(new Branch
            {
                Id = branchA2Id,
                TenantId = tenantId,
                SchoolId = schoolAId,
                Name = "Greenfield Branch A2",
                Code = $"A2-{Guid.NewGuid():N}"[..12],
                TimeZoneId = "Pakistan Standard Time",
                IsActive = true
            });

            var schoolB = new School
            {
                Id = schoolBId,
                TenantId = tenantId,
                Name = "Greenfield School B",
                Code = $"SB-{Guid.NewGuid():N}"[..12],
                IsActive = true
            };
            db.Schools.Add(schoolB);
            db.Branches.Add(new Branch
            {
                Id = branchB1Id,
                TenantId = tenantId,
                SchoolId = schoolBId,
                Name = "School B Main",
                Code = $"B1-{Guid.NewGuid():N}"[..12],
                TimeZoneId = "Pakistan Standard Time",
                IsActive = true
            });

            await db.SaveChangesAsync();
        }

        try
        {
            // 1. Create assignment in School A / Branch A1 for Sana -> Sana receives notification & can access task
            var localToday = DateTime.UtcNow.AddHours(5).Date;
            var createResp = await SendAsync(HttpMethod.Post, "/api/v1/assessment-assignments", principalToken, new CreateAssignmentPlanRequest
            {
                TemplateId = templateId,
                AssigneeUserId = sanaId,
                TargetType = "Teacher",
                TargetTeacherUserId = teacherId,
                AcademicSessionId = sessionId,
                BranchId = branchA1Id,
                Title = "B1 School A Task",
                Frequency = "OneTime",
                StartDate = localToday,
                DueDaysOffset = 2,
                GenerateImmediateOccurrence = true
            });
            createResp.EnsureSuccessStatusCode();
            var planDto = (await createResp.Content.ReadFromJsonAsync<ApiResponse<AssignmentPlanDto>>())!.Data!;

            Guid occId;
            Guid instId;
            Guid notifId;
            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
                var occ = await db.TaskOccurrences.IgnoreQueryFilters().FirstAsync(o => o.AssignmentPlanId == planDto.Id);
                var inst = await db.AssessmentInstances.IgnoreQueryFilters().FirstAsync(a => a.TaskOccurrenceId == occ.Id);
                var notif = await db.Notifications.IgnoreQueryFilters()
                    .FirstAsync(n => n.RecipientUserId == sanaId && n.RelatedEntityId == occ.Id);
                occId = occ.Id;
                instId = inst.Id;
                notifId = notif.Id;
            }

            // Same-school coordinator CAN access assigned task & notification
            var sameSchoolTask = await SendAsync(HttpMethod.Get, $"/api/v1/tasks/{occId}", sanaOldToken);
            Assert.Equal(HttpStatusCode.OK, sameSchoolTask.StatusCode);

            // 2. Test same-school cross-branch explicit grant: move Sana to Branch A2 (still School A) WITH explicit active grant on Branch A1
            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
                var sanaIdentity = await db.Users.FirstAsync(u => u.Id == sanaId);
                sanaIdentity.CurrentBranchId = branchA2Id;
                sanaIdentity.SecurityStamp = Guid.NewGuid().ToString("N");
                await db.SaveChangesAsync();
            }

            var sanaBranchA2Token = await GetTokenAsync("sana@greenfield.edu.pk");
            // Sana still has her active School A / Branch A1 UserScopeGrant, so cross-branch access within School A works
            var crossBranchSameSchoolTask = await SendAsync(HttpMethod.Get, $"/api/v1/tasks/{occId}", sanaBranchA2Token);
            Assert.Equal(HttpStatusCode.OK, crossBranchSameSchoolTask.StatusCode);

            // 3. Now transfer Sana to School B / Branch B1 and rotate SecurityStamp (old School A UserScopeGrant remains in DB!)
            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
                var sanaIdentity = await db.Users.FirstAsync(u => u.Id == sanaId);
                sanaIdentity.CurrentSchoolId = schoolBId;
                sanaIdentity.CurrentBranchId = branchB1Id;
                sanaIdentity.SecurityStamp = Guid.NewGuid().ToString("N");
                await db.SaveChangesAsync();
            }

            // Old JWT must be rejected with 401
            var oldJwtResp = await SendAsync(HttpMethod.Get, "/api/v1/notifications", sanaBranchA2Token);
            Assert.Equal(HttpStatusCode.Unauthorized, oldJwtResp.StatusCode);

            // Fresh JWT has School B / Branch B1 context
            var sanaSchoolBToken = await GetTokenAsync("sana@greenfield.edu.pk");

            // Transferred coordinator CANNOT see School A notification in list or summary
            var listResp = await SendAsync(HttpMethod.Get, "/api/v1/notifications?filter=all&pageSize=50", sanaSchoolBToken);
            Assert.Equal(HttpStatusCode.OK, listResp.StatusCode);
            var listBody = await listResp.Content.ReadFromJsonAsync<ApiResponse<NotificationListResponse>>();
            Assert.DoesNotContain(listBody!.Data!.Items, n => n.Id == notifId);

            var summaryResp = await SendAsync(HttpMethod.Get, "/api/v1/notifications/summary", sanaSchoolBToken);
            Assert.Equal(HttpStatusCode.OK, summaryResp.StatusCode);
            var summaryBody = await summaryResp.Content.ReadFromJsonAsync<ApiResponse<NotificationSummaryDto>>();
            Assert.DoesNotContain(summaryBody!.Data!.Recent, n => n.Id == notifId);

            // Transferred coordinator CANNOT mark School A notification read (404) and DB remains unread!
            var markReadResp = await SendAsync(HttpMethod.Post, $"/api/v1/notifications/{notifId}/read", sanaSchoolBToken);
            Assert.Equal(HttpStatusCode.NotFound, markReadResp.StatusCode);

            // Transferred coordinator CANNOT open School A notification (404)
            var openResp = await SendAsync(HttpMethod.Get, $"/api/v1/notifications/{notifId}/open", sanaSchoolBToken);
            Assert.Equal(HttpStatusCode.NotFound, openResp.StatusCode);

            // Transferred coordinator CANNOT access School A task details or assessment instance
            var taskDetailResp = await SendAsync(HttpMethod.Get, $"/api/v1/tasks/{occId}", sanaSchoolBToken);
            Assert.NotEqual(HttpStatusCode.OK, taskDetailResp.StatusCode);

            var instGetResp = await SendAsync(HttpMethod.Get, $"/api/v1/assessments/{instId}", sanaSchoolBToken);
            Assert.NotEqual(HttpStatusCode.OK, instGetResp.StatusCode);

            // Transferred coordinator CANNOT mutate School A assessment (draft or submit)
            var draftResp = await SendAsync(HttpMethod.Post, $"/api/v1/assessments/{instId}/draft", sanaSchoolBToken, new SaveAssessmentDraftRequest
            {
                EvaluatorRemarks = "Unauthorized cross-school edit",
                Responses = new List<SaveResponseInput>()
            });
            Assert.Equal(HttpStatusCode.Forbidden, draftResp.StatusCode);

            var submitResp = await SendAsync(HttpMethod.Post, $"/api/v1/assessments/{instId}/submit", sanaSchoolBToken, new SubmitAssessmentRequest
            {
                EvaluatorRemarks = "Unauthorized cross-school submit",
                Responses = new List<SaveResponseInput>()
            });
            Assert.Equal(HttpStatusCode.Forbidden, submitResp.StatusCode);

            // Verify SQL state was NOT mutated
            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
                var notif = await db.Notifications.IgnoreQueryFilters().AsNoTracking().FirstAsync(n => n.Id == notifId);
                Assert.False(notif.IsRead);
                Assert.Null(notif.ReadAtUtc);

                var inst = await db.AssessmentInstances.IgnoreQueryFilters().AsNoTracking().FirstAsync(a => a.Id == instId);
                Assert.Equal(AssessmentStatus.Draft, inst.Status);
                Assert.NotEqual("Unauthorized cross-school edit", inst.EvaluatorRemarks);
            }
        }
        finally
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var sanaIdentity = await db.Users.FirstAsync(u => u.Id == sanaId);
            sanaIdentity.CurrentSchoolId = schoolAId;
            sanaIdentity.CurrentBranchId = branchA1Id;
            sanaIdentity.SecurityStamp = Guid.NewGuid().ToString("N");
            await db.SaveChangesAsync();

            // Remove temporary branches & school so subsequent tests in the shared IT fixture are unaffected
            await db.Branches.IgnoreQueryFilters()
                .Where(b => b.Id == branchA2Id || b.Id == branchB1Id)
                .ExecuteDeleteAsync();
            await db.Schools.IgnoreQueryFilters()
                .Where(s => s.Id == schoolBId)
                .ExecuteDeleteAsync();
        }
    }

    [Fact]
    public async Task B2_And_B3_LoopbackSmtp_451Retryable_550PermanentAndRedactedLogs_250Success()
    {
        Guid tenantId;
        Guid schoolId;
        Guid branchId;
        Guid sanaId;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var sana = await db.DomainUsers.FirstAsync(u => u.Email == "sana@greenfield.edu.pk");
            tenantId = await db.UserTenantMemberships.IgnoreQueryFilters()
                .Where(m => m.UserId == sana.Id && !m.IsDeleted)
                .Select(m => m.TenantId)
                .FirstAsync();
            var branch = await db.Branches.IgnoreQueryFilters()
                .Where(b => b.TenantId == tenantId && !b.IsDeleted && b.IsActive)
                .OrderBy(b => b.CreatedAtUtc)
                .FirstAsync();
            schoolId = branch.SchoolId;
            branchId = branch.Id;
            sanaId = sana.Id;
        }

        // 1. SMTP 451 temporary failure after DATA -> must be retryable (FailedRetryable)
        await using (var smtp451 = new LoopbackFakeSmtpServer("451 4.3.0 Temporary server error"))
        {
            var logger = new CapturingLogger<SmtpNotificationEmailSender>();
            var outboxId = await CreateOutboxAsync(tenantId, schoolId, branchId, sanaId, "B2 451 Test");
            await RunOutboxWithSmtpAsync(smtp451.Port, outboxId, logger);

            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var msg = await db.NotificationOutboxMessages.IgnoreQueryFilters().AsNoTracking().FirstAsync(m => m.Id == outboxId);
            Assert.Equal(NotificationDeliveryState.FailedRetryable, msg.Status);
            Assert.Equal(NotificationFailureCategory.TransientNetwork, msg.FailureCategory);
            Assert.Equal(1, msg.AttemptCount);
            Assert.True(msg.NextAttemptAtUtc > DateTime.UtcNow.AddSeconds(5));
        }

        // 2. SMTP 550 with synthetic secret marker -> must be FailedPermanent AND marker must NOT appear in logs or LastErrorSafe
        const string secretMarker = "SYNTHETIC_BEARER_SECRET_B3_DO_NOT_LOG";
        await using (var smtp550 = new LoopbackFakeSmtpServer($"550 5.1.1 User unknown token={secretMarker} raw_text"))
        {
            var logger = new CapturingLogger<SmtpNotificationEmailSender>();
            var outboxId = await CreateOutboxAsync(tenantId, schoolId, branchId, sanaId, "B3 550 Redaction Test");
            await RunOutboxWithSmtpAsync(smtp550.Port, outboxId, logger);

            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var msg = await db.NotificationOutboxMessages.IgnoreQueryFilters().AsNoTracking().FirstAsync(m => m.Id == outboxId);
            Assert.Equal(NotificationDeliveryState.FailedPermanent, msg.Status);
            Assert.Equal(NotificationFailureCategory.InvalidRecipient, msg.FailureCategory);
            Assert.DoesNotContain(secretMarker, msg.LastErrorSafe ?? string.Empty, StringComparison.Ordinal);
            Assert.DoesNotContain("raw_text", msg.LastErrorSafe ?? string.Empty, StringComparison.Ordinal);

            foreach (var logEntry in logger.Messages)
            {
                Assert.DoesNotContain(secretMarker, logEntry, StringComparison.Ordinal);
                Assert.DoesNotContain("raw_text", logEntry, StringComparison.Ordinal);
            }
        }

        // 3. SMTP 250 success -> Delivered
        await using (var smtp250 = new LoopbackFakeSmtpServer("250 2.0.0 Ok: queued"))
        {
            var logger = new CapturingLogger<SmtpNotificationEmailSender>();
            var outboxId = await CreateOutboxAsync(tenantId, schoolId, branchId, sanaId, "B2 250 Success Test");
            await RunOutboxWithSmtpAsync(smtp250.Port, outboxId, logger);

            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var msg = await db.NotificationOutboxMessages.IgnoreQueryFilters().AsNoTracking().FirstAsync(m => m.Id == outboxId);
            Assert.Equal(NotificationDeliveryState.Delivered, msg.Status);
            Assert.NotNull(msg.SentAtUtc);
            Assert.Null(msg.LastErrorSafe);
        }
    }

    private async Task<Guid> CreateOutboxAsync(Guid tenantId, Guid schoolId, Guid branchId, Guid userId, string subject)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
        var msg = new NotificationOutboxMessage
        {
            TenantId = tenantId,
            SchoolId = schoolId,
            BranchId = branchId,
            RecipientUserId = userId,
            Channel = NotificationChannel.Email,
            Type = NotificationType.AssignmentCreated,
            Subject = subject,
            BodyText = "Notification body",
            EventKey = $"loopback:{Guid.NewGuid():N}",
            Status = NotificationDeliveryState.Pending,
            AttemptCount = 0,
            MaxAttempts = 5,
            NextAttemptAtUtc = DateTime.UtcNow.AddMinutes(-1)
        };
        db.NotificationOutboxMessages.Add(msg);
        await db.SaveChangesAsync();
        return msg.Id;
    }

    private async Task RunOutboxWithSmtpAsync(int port, Guid outboxId, CapturingLogger<SmtpNotificationEmailSender> logger)
    {
        var emailOpts = new StaticMonitor<NotificationEmailOptions>(new NotificationEmailOptions
        {
            Enabled = true,
            Provider = "Smtp",
            FromAddress = "noreply@eduscope.test",
            FromName = "EduScope Test",
            SmtpHost = "127.0.0.1",
            SmtpPort = port,
            UseSsl = false,
            MaxAttempts = 5,
            BaseBackoffSeconds = 30,
            MaxBackoffSeconds = 300
        });
        var bgOpts = new StaticMonitor<NotificationBackgroundOptions>(new NotificationBackgroundOptions
        {
            Enabled = true,
            LeaseDurationSeconds = 60
        });

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
        // Ensure only our target outbox item is immediately due
        var sender = new SmtpNotificationEmailSender(emailOpts, logger);
        var processor = new NotificationOutboxProcessor(
            db,
            sender,
            emailOpts,
            bgOpts,
            Microsoft.Extensions.Logging.Abstractions.NullLogger<NotificationOutboxProcessor>.Instance);

        await processor.ProcessPendingBatchAsync(50);
    }

    private sealed class LoopbackFakeSmtpServer : IAsyncDisposable
    {
        private readonly TcpListener _listener;
        private readonly string _dataResponse;
        private readonly CancellationTokenSource _cts = new();
        private readonly Task _acceptLoop;

        public int Port { get; }

        public LoopbackFakeSmtpServer(string dataResponse)
        {
            _dataResponse = dataResponse;
            _listener = new TcpListener(IPAddress.Loopback, 0);
            _listener.Start();
            Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
            _acceptLoop = Task.Run(AcceptAsync);
        }

        private async Task AcceptAsync()
        {
            while (!_cts.IsCancellationRequested)
            {
                try
                {
                    using var client = await _listener.AcceptTcpClientAsync(_cts.Token);
                    using var stream = client.GetStream();
                    using var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);
                    using var writer = new StreamWriter(stream, Encoding.ASCII, leaveOpen: true) { AutoFlush = true, NewLine = "\r\n" };

                    await writer.WriteLineAsync("220 loopback.eduscope.test ESMTP");
                    bool inData = false;
                    while (true)
                    {
                        var line = await reader.ReadLineAsync(_cts.Token);
                        if (line == null) break;

                        if (inData)
                        {
                            if (line == ".")
                            {
                                inData = false;
                                await writer.WriteLineAsync(_dataResponse);
                            }
                            continue;
                        }

                        if (line.StartsWith("EHLO", StringComparison.OrdinalIgnoreCase) ||
                            line.StartsWith("HELO", StringComparison.OrdinalIgnoreCase))
                        {
                            await writer.WriteLineAsync("250-loopback.eduscope.test");
                            await writer.WriteLineAsync("250 OK");
                        }
                        else if (line.StartsWith("MAIL FROM:", StringComparison.OrdinalIgnoreCase) ||
                                 line.StartsWith("RCPT TO:", StringComparison.OrdinalIgnoreCase))
                        {
                            await writer.WriteLineAsync("250 OK");
                        }
                        else if (line.Equals("DATA", StringComparison.OrdinalIgnoreCase))
                        {
                            inData = true;
                            await writer.WriteLineAsync("354 End data with <CR><LF>.<CR><LF>");
                        }
                        else if (line.Equals("QUIT", StringComparison.OrdinalIgnoreCase))
                        {
                            await writer.WriteLineAsync("221 Bye");
                            break;
                        }
                        else
                        {
                            await writer.WriteLineAsync("250 OK");
                        }
                    }
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch
                {
                    // Ignore client disconnect
                }
            }
        }

        public async ValueTask DisposeAsync()
        {
            _cts.Cancel();
            _listener.Stop();
            try { await _acceptLoop; } catch { }
            _cts.Dispose();
        }
    }

    private sealed class CapturingLogger<T> : ILogger<T>
    {
        public ConcurrentQueue<string> Messages { get; } = new();
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            Messages.Enqueue(formatter(state, exception));
        }
    }

    private sealed class StaticMonitor<T> : IOptionsMonitor<T>
    {
        public StaticMonitor(T value) => CurrentValue = value;
        public T CurrentValue { get; }
        public T Get(string? name) => CurrentValue;
        public IDisposable? OnChange(Action<T, string?> listener) => null;
    }
}
