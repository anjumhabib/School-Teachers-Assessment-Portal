using System.Collections.Concurrent;
using System.Data.Common;
using System.Diagnostics;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using EduScope.Contracts.Auth;
using EduScope.Contracts.Common;
using EduScope.Contracts.Dashboard;
using EduScope.Domain.Entities.Academic;
using EduScope.Domain.Entities.Assessments;
using EduScope.Domain.Entities.Identity;
using EduScope.Domain.Entities.Quality;
using EduScope.Domain.Entities.Tasks;
using EduScope.Domain.Entities.Templates;
using EduScope.Domain.Entities.Tenancy;
using EduScope.Domain.Enums;
using EduScope.Infrastructure.Identity;
using EduScope.Infrastructure.Persistence;
using EduScope.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using Xunit.Abstractions;

namespace EduScope.IntegrationTests;

public sealed class SqlCommandLogEntry
{
    public string CommandText { get; init; } = string.Empty;
    public double DurationMs { get; init; }
}

public sealed class SqlProfilerInterceptor : DbCommandInterceptor
{
    private volatile bool _active;
    private readonly List<SqlCommandLogEntry> _entries = new();

    public IDisposable BeginScope(out List<SqlCommandLogEntry> entries)
    {
        lock (_entries)
        {
            _entries.Clear();
            _active = true;
            entries = _entries;
        }
        return new ScopeReset(this);
    }

    private sealed class ScopeReset(SqlProfilerInterceptor owner) : IDisposable
    {
        public void Dispose() => owner._active = false;
    }

    public override DbDataReader ReaderExecuted(DbCommand command, CommandExecutedEventData eventData, DbDataReader result)
    {
        Record(command, eventData);
        return base.ReaderExecuted(command, eventData, result);
    }

    public override ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData, DbDataReader result, CancellationToken cancellationToken = default)
    {
        Record(command, eventData);
        return base.ReaderExecutedAsync(command, eventData, result, cancellationToken);
    }

    public override object? ScalarExecuted(DbCommand command, CommandExecutedEventData eventData, object? result)
    {
        Record(command, eventData);
        return base.ScalarExecuted(command, eventData, result);
    }

    public override ValueTask<object?> ScalarExecutedAsync(DbCommand command, CommandExecutedEventData eventData, object? result, CancellationToken cancellationToken = default)
    {
        Record(command, eventData);
        return base.ScalarExecutedAsync(command, eventData, result, cancellationToken);
    }

    public override int NonQueryExecuted(DbCommand command, CommandExecutedEventData eventData, int result)
    {
        Record(command, eventData);
        return base.NonQueryExecuted(command, eventData, result);
    }

    public override ValueTask<int> NonQueryExecutedAsync(DbCommand command, CommandExecutedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        Record(command, eventData);
        return base.NonQueryExecutedAsync(command, eventData, result, cancellationToken);
    }

    private void Record(DbCommand command, CommandExecutedEventData eventData)
    {
        if (!_active) return;
        lock (_entries)
        {
            if (!_active) return;
            _entries.Add(new SqlCommandLogEntry
            {
                CommandText = command.CommandText,
                DurationMs = eventData.Duration.TotalMilliseconds
            });
        }
    }
}

public sealed class ProfilingApiTestFactory : EduScopeApiTestFactory
{
    public SqlProfilerInterceptor Profiler { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureServices(services =>
        {
            var descriptor = services.SingleOrDefault(d => d.ServiceType == typeof(DbContextOptions<EduScopeDbContext>));
            if (descriptor != null)
            {
                services.Remove(descriptor);
            }

            services.AddDbContext<EduScopeDbContext>((sp, options) =>
            {
                var hostConfig = sp.GetRequiredService<IConfiguration>();
                var testConnStr = hostConfig.GetConnectionString("DefaultConnection")!;
                options.UseSqlServer(testConnStr, sql =>
                {
                    sql.MigrationsAssembly(typeof(EduScopeDbContext).Assembly.FullName);
                    sql.EnableRetryOnFailure(maxRetryCount: 3, maxRetryDelay: TimeSpan.FromSeconds(5), errorNumbersToAdd: null);
                    sql.CommandTimeout(60);
                });
                options.AddInterceptors(Profiler);
            });
        });
    }
}

[Collection(EduScopeTestCollection.Name)]
public class Phase92PerformanceBaselineTests : IClassFixture<ProfilingApiTestFactory>
{
    private readonly ProfilingApiTestFactory _factory;
    private readonly HttpClient _client;
    private readonly ITestOutputHelper _output;

    public Phase92PerformanceBaselineTests(ProfilingApiTestFactory factory, ITestOutputHelper output)
    {
        _factory = factory;
        _client = factory.CreateClient();
        _output = output;
    }

    private async Task<(Guid UserId, string Token)> CreateTestUserAsync(
        string email, string fullName, Guid tenantId, Guid? schoolId, Guid? branchId, SystemRole role)
    {
        using (var scope = _factory.Services.CreateScope())
        {
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();

            var domainUser = new User
            {
                Email = email,
                FullName = fullName,
                IsActive = true
            };
            db.DomainUsers.Add(domainUser);
            await db.SaveChangesAsync();

            db.UserTenantMemberships.Add(new UserTenantMembership
            {
                TenantId = tenantId,
                UserId = domainUser.Id,
                PrimaryRole = role,
                IsActive = true
            });
            if (schoolId.HasValue && branchId.HasValue)
            {
                db.UserScopeGrants.Add(new UserScopeGrant
                {
                    TenantId = tenantId,
                    UserId = domainUser.Id,
                    SchoolId = schoolId.Value,
                    BranchId = branchId.Value,
                    Role = role,
                    IsActive = true
                });
            }
            await db.SaveChangesAsync();

            var appUser = new ApplicationUser
            {
                Id = domainUser.Id,
                UserName = email,
                Email = email,
                FullName = fullName,
                CurrentTenantId = tenantId,
                CurrentSchoolId = schoolId,
                CurrentBranchId = branchId,
                EmailConfirmed = true,
                IsActive = true
            };
            var res = await userManager.CreateAsync(appUser, "Password123!");
            if (!res.Succeeded) throw new InvalidOperationException(string.Join(", ", res.Errors.Select(e => e.Description)));
            await userManager.AddToRoleAsync(appUser, role.ToString());

            var resp = await _client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, "Password123!"));
            resp.EnsureSuccessStatusCode();
            var body = await resp.Content.ReadFromJsonAsync<ApiResponse<LoginResponse>>();
            return (domainUser.Id, body!.Data!.Token);
        }
    }

    private async Task<(double ElapsedMs, int SqlCount, double DbMs, long AllocatedBytes, List<SqlCommandLogEntry> SqlLog)> MeasureGetAsync(
        string url, string token)
    {
        long allocBefore = GC.GetTotalAllocatedBytes(precise: true);
        List<SqlCommandLogEntry> captured;
        var sw = Stopwatch.StartNew();
        using (_factory.Profiler.BeginScope(out var sqlLog))
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            var resp = await _client.SendAsync(req);
            if (!resp.IsSuccessStatusCode)
            {
                var err = await resp.Content.ReadAsStringAsync();
                throw new InvalidOperationException($"GET {url} returned {(int)resp.StatusCode}: {err}");
            }
            await resp.Content.ReadAsStringAsync();
            sw.Stop();
            lock (sqlLog)
            {
                captured = sqlLog.ToList();
            }
        }
        long allocAfter = GC.GetTotalAllocatedBytes(precise: true);

        return (
            sw.Elapsed.TotalMilliseconds,
            captured.Count,
            captured.Sum(x => x.DurationMs),
            allocAfter - allocBefore,
            captured
        );
    }

    private static double Median(IReadOnlyList<double> values)
    {
        var sorted = values.OrderBy(x => x).ToArray();
        int mid = sorted.Length / 2;
        return sorted.Length % 2 == 0 ? (sorted[mid - 1] + sorted[mid]) / 2.0 : sorted[mid];
    }

    private static double P95(IReadOnlyList<double> values)
    {
        var sorted = values.OrderBy(x => x).ToArray();
        int idx = (int)Math.Ceiling(0.95 * sorted.Length) - 1;
        return sorted[Math.Clamp(idx, 0, sorted.Length - 1)];
    }

    [Fact]
    public async Task CaptureBaselineProfile_1500Occurrences_3000Instances()
    {
        string tag = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
        Guid tId, s1Id, s2Id, b1Id, b2Id, tplVerId;
        Guid firstTaskId = Guid.Empty;
        Guid firstReviewInstId = Guid.Empty;

        var coord1Id = Guid.NewGuid();
        var coord2Id = Guid.NewGuid();
        var teacher1Id = Guid.NewGuid();

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var tenant = new Tenant { Name = $"Perf92 {tag}", Code = $"P92_{tag}", Status = TenantStatus.Active, TimeZoneId = "Pakistan Standard Time" };
            db.Tenants.Add(tenant);
            await db.SaveChangesAsync();

            var s1 = new School { TenantId = tenant.Id, Name = $"Perf S1 {tag}", Code = $"PS1_{tag}" };
            var s2 = new School { TenantId = tenant.Id, Name = $"Perf S2 {tag}", Code = $"PS2_{tag}" };
            db.Schools.AddRange(s1, s2);
            await db.SaveChangesAsync();

            var b1 = new Branch { TenantId = tenant.Id, SchoolId = s1.Id, Name = "Main Campus", Code = $"B1_{tag}", TimeZoneId = "Pakistan Standard Time" };
            var b2 = new Branch { TenantId = tenant.Id, SchoolId = s2.Id, Name = "North Campus", Code = $"B2_{tag}", TimeZoneId = "Pakistan Standard Time" };
            db.Branches.AddRange(b1, b2);
            await db.SaveChangesAsync();

            var sess = new AcademicSession
            {
                TenantId = tenant.Id, SchoolId = s1.Id, BranchId = b1.Id,
                Name = "2026-2027", StartDate = new DateTime(2026, 4, 1), EndDate = new DateTime(2027, 3, 31), IsCurrent = true
            };
            db.AcademicSessions.Add(sess);

            var grade = new GradeClass { TenantId = tenant.Id, SchoolId = s1.Id, BranchId = b1.Id, Name = "Grade 8", DisplayOrder = 8 };
            db.GradeClasses.Add(grade);
            await db.SaveChangesAsync();

            var sec = new ClassSection { TenantId = tenant.Id, SchoolId = s1.Id, BranchId = b1.Id, GradeClassId = grade.Id, SectionName = "A", Capacity = 40 };
            var subj = new SubjectMaster { TenantId = tenant.Id, SchoolId = s1.Id, BranchId = b1.Id, Name = "Mathematics", Code = $"MATH_{tag}" };
            db.ClassSections.Add(sec);
            db.SubjectMasters.Add(subj);

            var tpl = new AssessmentTemplate { TenantId = tenant.Id, SchoolId = s1.Id, BranchId = b1.Id, Code = $"PTPL_{tag}", Name = "Perf Rubric", TargetType = AssessmentTargetType.Student, TemplateType = TemplateType.Assessment, IsActive = true };
            var ver = new TemplateVersion { TenantId = tenant.Id, Template = tpl, VersionNumber = 1, Status = TemplateStatus.Published, PublishedAtUtc = DateTime.UtcNow };
            db.AssessmentTemplates.Add(tpl);
            db.TemplateVersions.Add(ver);
            await db.SaveChangesAsync();

            var occs = new List<TaskOccurrence>(1500);
            var insts = new List<AssessmentInstance>(3000);
            var histories = new List<AssessmentApprovalHistory>(1000);
            var actions = new List<CorrectiveAction>(100);
            var baseDate = new DateTime(2026, 7, 1);

            for (int i = 0; i < 1500; i++)
            {
                bool isS1 = i < 750;
                var occ = new TaskOccurrence
                {
                    TenantId = tenant.Id,
                    SchoolId = isS1 ? s1.Id : s2.Id,
                    BranchId = isS1 ? b1.Id : b2.Id,
                    AcademicSessionId = isS1 ? sess.Id : null,
                    TemplateVersionId = ver.Id,
                    IdempotencyKey = $"P92-{tag}-{i}",
                    Title = $"Perf Task {i}",
                    TargetType = i % 10 == 0 ? AssessmentTargetType.Teacher : AssessmentTargetType.Student,
                    TargetId = i % 10 == 0 ? teacher1Id : Guid.NewGuid(),
                    TargetName = $"Target {i % 10}",
                    GradeClassId = isS1 ? grade.Id : null,
                    GradeName = "Grade 8",
                    SubjectId = isS1 ? subj.Id : null,
                    SubjectName = "Mathematics",
                    AssigneeUserId = i % 2 == 0 ? coord1Id : coord2Id,
                    AssigneeName = i % 2 == 0 ? "Coord One" : "Coord Two",
                    ScheduledDate = baseDate.AddDays(i % 150),
                    DueDate = baseDate.AddDays((i % 150) + 3),
                    Status = i % 3 == 0 ? TaskOccurrenceStatus.Approved : TaskOccurrenceStatus.Submitted
                };
                occs.Add(occ);
                if (i == 0) firstTaskId = occ.Id;

                for (int j = 0; j < 2; j++)
                {
                    bool approved = ((i + j) % 3) == 0;
                    bool isTeacher = occ.TargetType == AssessmentTargetType.Teacher;
                    var inst = new AssessmentInstance
                    {
                        TenantId = tenant.Id,
                        SchoolId = occ.SchoolId,
                        BranchId = occ.BranchId,
                        AcademicSessionId = occ.AcademicSessionId,
                        TaskOccurrence = occ,
                        TemplateVersionId = ver.Id,
                        TargetType = occ.TargetType,
                        TargetId = isTeacher ? teacher1Id : Guid.NewGuid(),
                        TargetDisplayName = isTeacher ? "Teacher One" : $"Perf Student {i}-{j}",
                        EvaluatorUserId = occ.AssigneeUserId,
                        Status = approved ? AssessmentStatus.Approved : AssessmentStatus.Submitted,
                        NormalizedPercentage = approved ? 82m : null,
                        SubmittedAtUtc = DateTime.UtcNow.AddDays(-2),
                        ApprovedAtUtc = approved ? DateTime.UtcNow.AddDays(-1) : null,
                        IsReleased = approved && isTeacher
                    };
                    insts.Add(inst);
                    if (!approved && firstReviewInstId == Guid.Empty) firstReviewInstId = inst.Id;

                    if (approved)
                    {
                        histories.Add(new AssessmentApprovalHistory
                        {
                            TenantId = tenant.Id,
                            AssessmentInstance = inst,
                            Decision = ApprovalDecision.Approved,
                            PreviousStatus = AssessmentStatus.Submitted,
                            NextStatus = AssessmentStatus.Approved,
                            ApprovalTier = 1,
                            DecidedAtUtc = DateTime.UtcNow.AddDays(-1),
                            ReviewerName = "Principal",
                            ReviewerRole = "Principal"
                        });
                    }
                }

                if (i < 100)
                {
                    actions.Add(new CorrectiveAction
                    {
                        TenantId = tenant.Id,
                        SchoolId = occ.SchoolId,
                        BranchId = occ.BranchId,
                        Title = $"Action {i}",
                        Description = "Follow up",
                        Priority = (ActionPriority)((i % 4) + 1),
                        Status = i % 3 == 0 ? ActionStatus.Closed : ActionStatus.Open,
                        DueDate = baseDate.AddDays(i + 5),
                        AssignedToUserId = coord1Id,
                        AssignedToName = "Coord One",
                        CreatedByName = "Principal"
                    });
                }
            }

            db.TaskOccurrences.AddRange(occs);
            db.AssessmentInstances.AddRange(insts);
            db.AssessmentApprovalHistories.AddRange(histories);
            db.CorrectiveActions.AddRange(actions);
            await db.SaveChangesAsync();

            tId = tenant.Id; s1Id = s1.Id; s2Id = s2.Id; b1Id = b1.Id; b2Id = b2.Id; tplVerId = ver.Id;
        }

        var (_, ownerToken) = await CreateTestUserAsync($"p92.owner.{tag}@test.pk", "Perf Owner", tId, s1Id, b1Id, SystemRole.Owner);
        var (_, principalToken) = await CreateTestUserAsync($"p92.principal.{tag}@test.pk", "Perf Principal", tId, s1Id, b1Id, SystemRole.Principal);
        var (_, coordToken) = await CreateTestUserAsync($"p92.coord.{tag}@test.pk", "Perf Coord", tId, s1Id, b1Id, SystemRole.Coordinator);

        var endpoints = new (string Name, string Url, string Token)[]
        {
            ("Analytics (Owner)", "/api/v1/dashboard/analytics", ownerToken),
            ("Analytics (Principal)", "/api/v1/dashboard/analytics", principalToken),
            ("Analytics (Coordinator)", "/api/v1/dashboard/analytics", coordToken),
            ("Summary (Principal)", "/api/v1/dashboard/summary", principalToken),
            ("Summary (Coordinator)", "/api/v1/dashboard/summary", coordToken),
            ("Reports Metadata", "/api/v1/reports/metadata", principalToken),
            ("RPT-01 Assessment Summary", "/api/v1/reports/assessment-summary?pageNumber=1&pageSize=25", principalToken),
            ("RPT-02 Coordinator Workload", "/api/v1/reports/coordinator-workload?pageNumber=1&pageSize=25", principalToken),
            ("RPT-03 Teacher Observations", "/api/v1/reports/teacher-observations?pageNumber=1&pageSize=25", principalToken),
            ("RPT-04 Student Assessments", "/api/v1/reports/student-assessments?pageNumber=1&pageSize=25", principalToken),
            ("RPT-05 Corrective Actions", "/api/v1/reports/corrective-actions?pageNumber=1&pageSize=25", principalToken),
            ("RPT-06 School Comparison", "/api/v1/reports/school-comparison", ownerToken),
            ("Ops: Tasks List", "/api/v1/tasks?pageNumber=1&pageSize=25", coordToken),
            ("Ops: Task Details", $"/api/v1/tasks/{firstTaskId}", principalToken),
            ("Ops: Review Queue", "/api/v1/assessment-reviews?pageNumber=1&pageSize=25", principalToken),
            ("Ops: Review Drawer", $"/api/v1/assessment-reviews/{firstReviewInstId}", principalToken),
            ("Ops: Observations", "/api/v1/observations?pageNumber=1&pageSize=25", principalToken),
            ("Ops: Corrective Actions", "/api/v1/corrective-actions?pageNumber=1&pageSize=25", principalToken),
            ("Ops: Teacher Forms", "/api/v1/teacher-forms", principalToken),
            ("Ops: Notifications", "/api/v1/notifications", principalToken),
            ("Ops: Audit Logs", "/api/v1/audit?pageNumber=1&pageSize=25", principalToken)
        };

        var sb = new StringBuilder();
        sb.AppendLine("| Operation | Cold (ms) | Warm Median (ms) | Warm P95 (ms) | SQL Cmds | DB Time (ms) | Alloc (KB) |");
        sb.AppendLine("|---|---:|---:|---:|---:|---:|---:|");

        List<SqlCommandLogEntry>? principalAnalyticsSql = null;

        foreach (var ep in endpoints)
        {
            var cold = await MeasureGetAsync(ep.Url, ep.Token);
            if (ep.Name == "Analytics (Principal)")
                principalAnalyticsSql = cold.SqlLog;

            var warmTimes = new List<double>();
            var warmDbTimes = new List<double>();
            var warmAllocs = new List<long>();
            int sqlCount = cold.SqlCount;

            for (int r = 0; r < 5; r++)
            {
                var w = await MeasureGetAsync(ep.Url, ep.Token);
                warmTimes.Add(w.ElapsedMs);
                warmDbTimes.Add(w.DbMs);
                warmAllocs.Add(w.AllocatedBytes);
                sqlCount = w.SqlCount;
            }

            sb.AppendLine($"| {ep.Name} | {cold.ElapsedMs:F1} | {Median(warmTimes):F1} | {P95(warmTimes):F1} | {sqlCount} | {Median(warmDbTimes):F1} | {Median(warmAllocs.Select(a => (double)a).ToList()) / 1024.0:F1} |");
        }

        _output.WriteLine(sb.ToString());

        var scratchDir = @"C:\Users\hybri\.gemini\antigravity\brain\35ce12eb-0be6-4c1a-9334-207de954582b\scratch";
        Directory.CreateDirectory(scratchDir);
        await File.WriteAllTextAsync(Path.Combine(scratchDir, "baseline_metrics.md"), sb.ToString());

        if (principalAnalyticsSql != null)
        {
            var sqlSb = new StringBuilder();
            for (int i = 0; i < principalAnalyticsSql.Count; i++)
            {
                sqlSb.AppendLine($"--- SQL #{i + 1} ({principalAnalyticsSql[i].DurationMs:F2} ms) ---");
                sqlSb.AppendLine(principalAnalyticsSql[i].CommandText);
                sqlSb.AppendLine();
            }
            await File.WriteAllTextAsync(Path.Combine(scratchDir, "baseline_dashboard_sql.txt"), sqlSb.ToString());
        }
    }
}
