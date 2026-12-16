using System.Net.Http.Headers;
using System.Net.Http.Json;
using EduScope.Contracts.Auth;
using EduScope.Contracts.Common;
using EduScope.Contracts.Dashboard;
using EduScope.Contracts.Reports;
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
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EduScope.IntegrationTests;

[Collection(EduScopeTestCollection.Name)]
public class Phase92ParityAndPerformanceTests : IClassFixture<ProfilingApiTestFactory>
{
    private readonly ProfilingApiTestFactory _factory;
    private readonly HttpClient _client;

    public Phase92ParityAndPerformanceTests(ProfilingApiTestFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    private async Task<(Guid UserId, string Token)> CreateUserAsync(
        string email, string fullName, Guid tenantId, Guid? schoolId, Guid? branchId, SystemRole role)
    {
        using var scope = _factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();

        var domainUser = new User { Email = email, FullName = fullName, IsActive = true };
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
        Assert.True(res.Succeeded, string.Join(", ", res.Errors.Select(e => e.Description)));
        await userManager.AddToRoleAsync(appUser, role.ToString());

        var resp = await _client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, "Password123!"));
        resp.EnsureSuccessStatusCode();
        var body = await resp.Content.ReadFromJsonAsync<ApiResponse<LoginResponse>>();
        return (domainUser.Id, body!.Data!.Token);
    }

    private async Task<(T Data, int SqlCount)> GetWithSqlCountAsync<T>(string url, string token)
    {
        List<SqlCommandLogEntry> captured;
        using (_factory.Profiler.BeginScope(out var sqlLog))
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            var resp = await _client.SendAsync(req);
            resp.EnsureSuccessStatusCode();
            var body = await resp.Content.ReadFromJsonAsync<ApiResponse<T>>();
            lock (sqlLog)
            {
                captured = sqlLog.ToList();
            }
            return (body!.Data!, captured.Count);
        }
    }

    [Fact]
    public async Task DashboardAndReports_ExactMetricParity_And_SqlCommandReduction()
    {
        string tag = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
        Guid tId, s1Id, s2Id, b1Id, b2Id;
        Guid teacherId;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();

            var pendingMigrations = await db.Database.GetPendingMigrationsAsync();
            Assert.Empty(pendingMigrations);

            var tenant = new Tenant { Name = $"Parity92 {tag}", Code = $"PR92_{tag}", Status = TenantStatus.Active, TimeZoneId = "Pakistan Standard Time" };
            db.Tenants.Add(tenant);
            await db.SaveChangesAsync();

            var s1 = new School { TenantId = tenant.Id, Name = $"School 1 {tag}", Code = $"S1_{tag}" };
            var s2 = new School { TenantId = tenant.Id, Name = $"School 2 {tag}", Code = $"S2_{tag}" };
            db.Schools.AddRange(s1, s2);
            await db.SaveChangesAsync();

            var b1 = new Branch { TenantId = tenant.Id, SchoolId = s1.Id, Name = "Branch 1", Code = $"B1_{tag}", TimeZoneId = "Pakistan Standard Time" };
            var b2 = new Branch { TenantId = tenant.Id, SchoolId = s2.Id, Name = "Branch 2", Code = $"B2_{tag}", TimeZoneId = "Pakistan Standard Time" };
            db.Branches.AddRange(b1, b2);
            await db.SaveChangesAsync();

            var tpl = new AssessmentTemplate { TenantId = tenant.Id, SchoolId = s1.Id, BranchId = b1.Id, Code = $"TPL_{tag}", Name = "Parity Rubric", TargetType = AssessmentTargetType.Student, TemplateType = TemplateType.Assessment, IsActive = true };
            var ver = new TemplateVersion { TenantId = tenant.Id, Template = tpl, VersionNumber = 1, Status = TemplateStatus.Published, PublishedAtUtc = DateTime.UtcNow };
            db.AssessmentTemplates.Add(tpl);
            db.TemplateVersions.Add(ver);
            await db.SaveChangesAsync();

            var coordId = Guid.NewGuid();
            teacherId = Guid.NewGuid();
            var student1Id = Guid.NewGuid();
            var student2Id = Guid.NewGuid();
            var pastDue = DateTime.UtcNow.AddDays(-5).Date;

            // 1. Student batch task: 1 occurrence, 3 instances (0.00% approved, 100.00% approved, All-N/A approved) -> avg = 50.00%
            var occ1 = new TaskOccurrence
            {
                TenantId = tenant.Id, SchoolId = s1.Id, BranchId = b1.Id, TemplateVersionId = ver.Id,
                IdempotencyKey = $"PR92-1-{tag}", Title = "Batch Task", TargetType = AssessmentTargetType.Student,
                TargetId = Guid.NewGuid(), TargetName = "Grade 8", GradeName = "Grade 8", SubjectName = "Math",
                AssigneeUserId = coordId, AssigneeName = "Coord", ScheduledDate = pastDue, DueDate = pastDue.AddDays(1),
                Status = TaskOccurrenceStatus.InProgress
            };
            db.TaskOccurrences.Add(occ1);

            db.AssessmentInstances.AddRange(
                new AssessmentInstance { TenantId = tenant.Id, SchoolId = s1.Id, BranchId = b1.Id, TaskOccurrence = occ1, TemplateVersionId = ver.Id, TargetType = AssessmentTargetType.Student, TargetId = student1Id, TargetDisplayName = "Student A", EvaluatorUserId = coordId, Status = AssessmentStatus.Approved, NormalizedPercentage = 0m, ApprovedAtUtc = DateTime.UtcNow },
                new AssessmentInstance { TenantId = tenant.Id, SchoolId = s1.Id, BranchId = b1.Id, TaskOccurrence = occ1, TemplateVersionId = ver.Id, TargetType = AssessmentTargetType.Student, TargetId = student2Id, TargetDisplayName = "Student B", EvaluatorUserId = coordId, Status = AssessmentStatus.Approved, NormalizedPercentage = 100m, ApprovedAtUtc = DateTime.UtcNow },
                new AssessmentInstance { TenantId = tenant.Id, SchoolId = s1.Id, BranchId = b1.Id, TaskOccurrence = occ1, TemplateVersionId = ver.Id, TargetType = AssessmentTargetType.Student, TargetId = student1Id, TargetDisplayName = "Student A", EvaluatorUserId = coordId, Status = AssessmentStatus.Approved, NormalizedPercentage = null, ApprovedAtUtc = DateTime.UtcNow }
            );

            // 2. Teacher observation: 1 released (80%), 1 unreleased (20%), 1 UnderReview (excluded from Approved), 1 overdue Draft
            var occ2 = new TaskOccurrence
            {
                TenantId = tenant.Id, SchoolId = s1.Id, BranchId = b1.Id, TemplateVersionId = ver.Id,
                IdempotencyKey = $"PR92-2-{tag}", Title = "Teacher Obs", TargetType = AssessmentTargetType.Teacher,
                TargetId = teacherId, TargetName = "Teacher T", GradeName = "Grade 8", SubjectName = "Math",
                AssigneeUserId = coordId, AssigneeName = "Coord", ScheduledDate = pastDue, DueDate = pastDue.AddDays(1),
                Status = TaskOccurrenceStatus.InProgress
            };
            db.TaskOccurrences.Add(occ2);

            db.AssessmentInstances.AddRange(
                new AssessmentInstance { TenantId = tenant.Id, SchoolId = s1.Id, BranchId = b1.Id, TaskOccurrence = occ2, TemplateVersionId = ver.Id, TargetType = AssessmentTargetType.Teacher, TargetId = teacherId, TargetDisplayName = "Teacher T", EvaluatorUserId = coordId, Status = AssessmentStatus.Approved, NormalizedPercentage = 80m, IsReleased = true, ApprovedAtUtc = DateTime.UtcNow, ReleasedAtUtc = DateTime.UtcNow },
                new AssessmentInstance { TenantId = tenant.Id, SchoolId = s1.Id, BranchId = b1.Id, TaskOccurrence = occ2, TemplateVersionId = ver.Id, TargetType = AssessmentTargetType.Teacher, TargetId = teacherId, TargetDisplayName = "Teacher T", EvaluatorUserId = coordId, Status = AssessmentStatus.Approved, NormalizedPercentage = 20m, IsReleased = false, ApprovedAtUtc = DateTime.UtcNow },
                new AssessmentInstance { TenantId = tenant.Id, SchoolId = s1.Id, BranchId = b1.Id, TaskOccurrence = occ2, TemplateVersionId = ver.Id, TargetType = AssessmentTargetType.Teacher, TargetId = teacherId, TargetDisplayName = "Teacher T", EvaluatorUserId = coordId, Status = AssessmentStatus.UnderReview, NormalizedPercentage = 90m, RequiredApprovalTiers = 2, CurrentApprovalTier = 2 },
                new AssessmentInstance { TenantId = tenant.Id, SchoolId = s1.Id, BranchId = b1.Id, TaskOccurrence = occ2, TemplateVersionId = ver.Id, TargetType = AssessmentTargetType.Teacher, TargetId = teacherId, TargetDisplayName = "Teacher T", EvaluatorUserId = coordId, Status = AssessmentStatus.Draft }
            );

            // 3. Corrective actions: 1 overdue Open, 1 Closed
            db.CorrectiveActions.AddRange(
                new CorrectiveAction { TenantId = tenant.Id, SchoolId = s1.Id, BranchId = b1.Id, Title = "CA Open", Description = "Desc", Priority = ActionPriority.High, Status = ActionStatus.Open, DueDate = pastDue, AssignedToUserId = coordId, AssignedToName = "Coord", CreatedByName = "Principal" },
                new CorrectiveAction { TenantId = tenant.Id, SchoolId = s1.Id, BranchId = b1.Id, Title = "CA Closed", Description = "Desc", Priority = ActionPriority.Low, Status = ActionStatus.Closed, DueDate = pastDue, WasClosedLate = true, AssignedToUserId = coordId, AssignedToName = "Coord", CreatedByName = "Principal" }
            );

            await db.SaveChangesAsync();
            tId = tenant.Id; s1Id = s1.Id; s2Id = s2.Id; b1Id = b1.Id; b2Id = b2.Id;
        }

        var (_, principalToken) = await CreateUserAsync($"pr92.principal.{tag}@test.pk", "Principal", tId, s1Id, b1Id, SystemRole.Principal);
        var (_, ownerToken) = await CreateUserAsync($"pr92.owner.{tag}@test.pk", "Owner", tId, s1Id, b1Id, SystemRole.Owner);

        var (analytics, analyticsSqlCount) = await GetWithSqlCountAsync<DashboardAnalyticsDto>("/api/v1/dashboard/analytics", principalToken);
        var (rptSummary, _) = await GetWithSqlCountAsync<SchoolAssessmentSummaryReportDto>("/api/v1/reports/assessment-summary", principalToken);
        var (rptStudent, _) = await GetWithSqlCountAsync<StudentAssessmentReportDto>("/api/v1/reports/student-assessments", principalToken);
        var (rptObs, _) = await GetWithSqlCountAsync<TeacherObservationReportDto>("/api/v1/reports/teacher-observations", principalToken);
        var (rptCa, _) = await GetWithSqlCountAsync<CorrectiveActionReportDto>("/api/v1/reports/corrective-actions", principalToken);
        var (rptCoord, _) = await GetWithSqlCountAsync<CoordinatorWorkloadReportDto>("/api/v1/reports/coordinator-workload", principalToken);
        var (rptCmp, _) = await GetWithSqlCountAsync<SchoolComparisonReportDto>("/api/v1/reports/school-comparison", ownerToken);

        // SQL command reduction assertion: <= 35 (down from 62 baseline, >43% reduction)
        Assert.True(analyticsSqlCount <= 35, $"Expected <= 35 SQL commands for Principal Analytics, got {analyticsSqlCount}");

        // Exact parity between Analytics and Reporting
        Assert.Equal(rptSummary.Summary.ScheduledTasksCount, analytics.AssessmentStatusDistribution!.ScheduledTasksCount);
        Assert.Equal(rptSummary.Summary.AssessmentCount, analytics.AssessmentStatusDistribution.TotalAssessmentsCount);
        Assert.Equal(rptSummary.Summary.ApprovedCount, analytics.AssessmentStatusDistribution.ApprovedCount);
        Assert.Equal(rptSummary.Summary.OverdueCount, analytics.AssessmentStatusDistribution.OverdueCount);
        Assert.Equal(rptSummary.Summary.CompletionRate, analytics.AssessmentStatusDistribution.CompletionRate);
        Assert.Equal(rptSummary.Summary.AverageApprovedScore, analytics.AssessmentStatusDistribution.AverageApprovedScore);

        // Student batch parity: 3 instances across 2 distinct students, 100% approved, 50.00% avg (0% + 100%, All-N/A excluded)
        Assert.Equal(2, rptStudent.Summary.DistinctStudentsAssessed);
        Assert.Equal(3, rptStudent.Summary.AssessmentCount);
        Assert.Equal(50.00m, rptStudent.Summary.AverageApprovedScore);
        Assert.Equal(rptStudent.Summary.DistinctStudentsAssessed, analytics.StudentProgress!.DistinctStudentsAssessed);
        Assert.Equal(rptStudent.Summary.AverageApprovedScore, analytics.StudentProgress.AverageApprovedScore);

        // Teacher observation parity: 4 total, 2 approved, 1 released, 1 awaiting release
        Assert.Equal(rptObs.Summary.TotalObservationsCount, analytics.TeacherObservations!.TotalObservationsCount);
        Assert.Equal(rptObs.Summary.ApprovedCount, analytics.TeacherObservations.ApprovedCount);
        Assert.Equal(rptObs.Summary.ReleasedCount, analytics.TeacherObservations.ReleasedCount);
        Assert.Equal(rptObs.Summary.AwaitingReleaseCount, analytics.TeacherObservations.AwaitingReleaseCount);
        Assert.Equal(50.00m, analytics.TeacherObservations.AverageApprovedScore); // (80+20)/2

        // Corrective actions parity: 2 total, 1 open overdue, 1 closed late
        Assert.Equal(rptCa.Summary.TotalActionsCount, analytics.CorrectiveActions!.TotalActionsCount);
        Assert.Equal(rptCa.Summary.OverdueOpenCount, analytics.CorrectiveActions.OverdueOpenCount);
        Assert.Equal(rptCa.Summary.ClosedLateCount, analytics.CorrectiveActions.ClosedLateCount);

        // Coordinator workload & School comparison parity
        Assert.Equal(rptCoord.Summary.AssignedAssessmentCount, analytics.CoordinatorComparison!.TotalAssessmentsCount);
        Assert.Equal(2, rptCmp.Summary.TotalSchoolsCount);
    }
}
