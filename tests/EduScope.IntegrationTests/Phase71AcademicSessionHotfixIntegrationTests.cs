using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using EduScope.Application.Common.Helpers;
using EduScope.Contracts.Auth;
using EduScope.Contracts.Common;
using EduScope.Contracts.Reports;
using EduScope.Contracts.Tasks;
using EduScope.Domain.Entities.Academic;
using EduScope.Domain.Entities.Assessments;
using EduScope.Domain.Entities.Identity;
using EduScope.Domain.Entities.Subscriptions;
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
public class Phase71AcademicSessionHotfixIntegrationTests : IClassFixture<EduScopeApiTestFactory>
{
    private readonly EduScopeApiTestFactory _factory;
    private readonly HttpClient _client;

    public Phase71AcademicSessionHotfixIntegrationTests(EduScopeApiTestFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    private async Task<string> GetTokenAsync(string email, string password = "Password123!")
    {
        var resp = await _client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, password));
        resp.EnsureSuccessStatusCode();
        var body = await resp.Content.ReadFromJsonAsync<ApiResponse<LoginResponse>>();
        return body!.Data!.Token;
    }

    private async Task<HttpResponseMessage> PostJsonAsync<T>(string url, T payload, string token)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = JsonContent.Create(payload)
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await _client.SendAsync(req);
    }

    private async Task<T> GetAsync<T>(string url, string token)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var resp = await _client.SendAsync(req);
        resp.EnsureSuccessStatusCode();
        var body = await resp.Content.ReadFromJsonAsync<ApiResponse<T>>();
        return body!.Data!;
    }

    private async Task<(Guid UserId, string Token)> CreateUserAsync(
        string email,
        string fullName,
        Guid tenantId,
        Guid schoolId,
        Guid branchId,
        params SystemRole[] roles)
    {
        using var scope = _factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();

        var appUser = await userManager.FindByEmailAsync(email);
        if (appUser == null)
        {
            var domainUser = new User { Email = email, FullName = fullName, IsActive = true };
            db.DomainUsers.Add(domainUser);
            foreach (var r in roles)
            {
                db.UserTenantMemberships.Add(new UserTenantMembership
                {
                    UserId = domainUser.Id,
                    TenantId = tenantId,
                    PrimaryRole = r,
                    IsActive = true
                });
                break;
            }
            await db.SaveChangesAsync();

            appUser = new ApplicationUser
            {
                Id = domainUser.Id,
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                FullName = fullName,
                CurrentTenantId = tenantId,
                CurrentSchoolId = schoolId,
                CurrentBranchId = branchId,
                IsActive = true
            };
            var res = await userManager.CreateAsync(appUser, "Password123!");
            if (!res.Succeeded)
                throw new InvalidOperationException(string.Join("; ", res.Errors.Select(e => e.Description)));

            foreach (var r in roles)
            {
                await userManager.AddToRoleAsync(appUser, r.ToString());
                db.UserScopeGrants.Add(new UserScopeGrant
                {
                    TenantId = tenantId,
                    UserId = domainUser.Id,
                    SchoolId = schoolId,
                    BranchId = branchId,
                    Role = r,
                    IsActive = true
                });
            }
            await db.SaveChangesAsync();
        }

        var token = await GetTokenAsync(email);
        return (appUser.Id, token);
    }

    [Fact]
    public async Task AssignmentCreation_ResolvesCurrentSession_PropagatesToOccurrencesAndStudents_AndReconcilesReports()
    {
        var tag = Guid.NewGuid().ToString("N")[..8];
        Guid tenantId, schoolId, branchId, currentSessionId, futureSessionId, templateId, gradeId, sectionId;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var org = new Tenant { Name = $"Session Org {tag}", Code = $"SO{tag[..4]}" };
            db.Tenants.Add(org);
            var pkgVer = await db.PackageVersions.IgnoreQueryFilters().FirstAsync();
            db.Subscriptions.Add(new OrganizationSubscription
            {
                TenantId = org.Id,
                PackageVersionId = pkgVer.Id,
                Status = SubscriptionStatus.Active,
                StartDateUtc = DateTime.UtcNow.AddDays(-1),
                EndDateUtc = DateTime.UtcNow.AddYears(1)
            });
            var school = new School { TenantId = org.Id, Name = $"Session School {tag}", Code = $"SS{tag[..4]}", IsActive = true };
            db.Schools.Add(school);
            var branch = new Branch { TenantId = org.Id, SchoolId = school.Id, Name = $"Campus {tag}", Code = $"C{tag[..4]}", TimeZoneId = "Pakistan Standard Time", IsActive = true };
            db.Branches.Add(branch);

            var currentSession = new AcademicSession
            {
                TenantId = org.Id,
                SchoolId = school.Id,
                BranchId = branch.Id,
                Name = $"2026–2027-{tag}",
                Code = $"AY26-{tag[..4]}",
                StartDate = new DateTime(2026, 8, 1),
                EndDate = new DateTime(2027, 6, 30),
                IsCurrent = true,
                IsClosed = false
            };
            var futureSession = new AcademicSession
            {
                TenantId = org.Id,
                SchoolId = school.Id,
                BranchId = branch.Id,
                Name = $"2027–2028-{tag}",
                Code = $"AY27-{tag[..4]}",
                StartDate = new DateTime(2027, 8, 1),
                EndDate = new DateTime(2028, 6, 30),
                IsCurrent = false,
                IsClosed = false
            };
            db.AcademicSessions.AddRange(currentSession, futureSession);

            var grade = new GradeClass { TenantId = org.Id, SchoolId = school.Id, BranchId = branch.Id, Name = "Grade 6", DisplayOrder = 6 };
            db.GradeClasses.Add(grade);
            var section = new ClassSection { TenantId = org.Id, SchoolId = school.Id, BranchId = branch.Id, GradeClassId = grade.Id, SectionName = "A" };
            db.ClassSections.Add(section);

            var s1 = new Student { TenantId = org.Id, SchoolId = school.Id, BranchId = branch.Id, FullName = $"Adan {tag}", RollNumber = $"R1-{tag}", IsActive = true };
            var s2 = new Student { TenantId = org.Id, SchoolId = school.Id, BranchId = branch.Id, FullName = $"Hamza {tag}", RollNumber = $"R2-{tag}", IsActive = true };
            db.Students.AddRange(s1, s2);
            db.StudentEnrollments.AddRange(
                new StudentEnrollment { TenantId = org.Id, SchoolId = school.Id, BranchId = branch.Id, StudentId = s1.Id, ClassSectionId = section.Id, AcademicSessionId = currentSession.Id, Status = EnrollmentStatus.Active },
                new StudentEnrollment { TenantId = org.Id, SchoolId = school.Id, BranchId = branch.Id, StudentId = s2.Id, ClassSectionId = section.Id, AcademicSessionId = currentSession.Id, Status = EnrollmentStatus.Active },
                new StudentEnrollment { TenantId = org.Id, SchoolId = school.Id, BranchId = branch.Id, StudentId = s1.Id, ClassSectionId = section.Id, AcademicSessionId = futureSession.Id, Status = EnrollmentStatus.Active },
                new StudentEnrollment { TenantId = org.Id, SchoolId = school.Id, BranchId = branch.Id, StudentId = s2.Id, ClassSectionId = section.Id, AcademicSessionId = futureSession.Id, Status = EnrollmentStatus.Active }
            );

            var tpl = new AssessmentTemplate { TenantId = org.Id, SchoolId = school.Id, Name = $"Batch Form {tag}", Code = $"BF{tag[..4]}", Category = "Student", TargetType = AssessmentTargetType.Student, IsActive = true };
            var ver = new TemplateVersion { TenantId = org.Id, TemplateId = tpl.Id, VersionNumber = 1, Status = TemplateStatus.Published, PublishedAtUtc = DateTime.UtcNow };
            ver.Criteria.Add(new TemplateCriterion { TenantId = org.Id, TemplateVersionId = ver.Id, Code = "C1", Title = "Quality", ResponseType = CriterionResponseType.Rating1To5, MaxScore = 5, Weight = 100, ScoringMode = CriterionScoringMode.Direct, DisplayOrder = 1 });
            tpl.Versions.Add(ver);
            tpl.CurrentPublishedVersionId = ver.Id;
            db.AssessmentTemplates.Add(tpl);
            db.TemplateVersions.Add(ver);

            // Seed 1 historical unassigned record (AcademicSessionId = null) to ensure it stays Unassigned & excluded from 2026-2027 filter
            var histOcc = new TaskOccurrence
            {
                TenantId = org.Id,
                SchoolId = school.Id,
                BranchId = branch.Id,
                AcademicSessionId = null,
                TemplateVersionId = ver.Id,
                AssigneeUserId = Guid.NewGuid(),
                AssigneeName = "Historical Coord",
                Title = $"Historical Unassigned {tag}",
                TargetName = "Grade 6-A",
                TargetType = AssessmentTargetType.Student,
                ScheduledDate = SchoolDateTimeHelper.GetLocalToday(branch.TimeZoneId),
                DueDate = SchoolDateTimeHelper.GetLocalToday(branch.TimeZoneId).AddDays(2),
                Status = TaskOccurrenceStatus.Scheduled,
                IdempotencyKey = $"HIST_{tag}"
            };
            var histInst = new AssessmentInstance
            {
                TenantId = org.Id,
                SchoolId = school.Id,
                BranchId = branch.Id,
                AcademicSessionId = null,
                TaskOccurrenceId = histOcc.Id,
                TemplateVersionId = ver.Id,
                TargetId = s1.Id,
                TargetType = AssessmentTargetType.Student,
                TargetDisplayName = $"{s1.FullName} (Roll: {s1.RollNumber})",
                EvaluatorUserId = histOcc.AssigneeUserId,
                Status = AssessmentStatus.Draft
            };
            db.TaskOccurrences.Add(histOcc);
            db.AssessmentInstances.Add(histInst);

            await db.SaveChangesAsync();

            tenantId = org.Id;
            schoolId = school.Id;
            branchId = branch.Id;
            currentSessionId = currentSession.Id;
            futureSessionId = futureSession.Id;
            templateId = tpl.Id;
            gradeId = grade.Id;
            sectionId = section.Id;
        }

        var (_, principalToken) = await CreateUserAsync($"prin.{tag}@test.pk", "Principal", tenantId, schoolId, branchId, SystemRole.Principal);
        var (coord1Id, _) = await CreateUserAsync($"coord1.{tag}@test.pk", "Coord One", tenantId, schoolId, branchId, SystemRole.Coordinator);
        var (coord2Id, _) = await CreateUserAsync($"coord2.{tag}@test.pk", "Coord Two", tenantId, schoolId, branchId, SystemRole.Coordinator);
        var localToday = SchoolDateTimeHelper.GetLocalToday("Pakistan Standard Time");

        // 1-5: Create Student Batch Weekly assignment WITHOUT AcademicSessionId
        var createResp = await PostJsonAsync("/api/v1/assessment-assignments", new CreateAssignmentPlanRequest
        {
            Title = $"Weekly Notebook {tag}",
            TemplateId = templateId,
            AssigneeUserId = coord1Id,
            TargetType = "Student",
            GradeClassId = gradeId,
            ClassSectionId = sectionId,
            ExecutionMode = "PerStudent",
            Frequency = "Weekly",
            StartDate = localToday,
            DueDaysOffset = 2,
            GenerateImmediateOccurrence = true,
            AcademicSessionId = null
        }, principalToken);
        var createBody = await createResp.Content.ReadAsStringAsync();
        Assert.True(createResp.StatusCode == HttpStatusCode.OK, $"Expected OK, got {createResp.StatusCode}: {createBody}");
        var createdPlan = (await createResp.Content.ReadFromJsonAsync<ApiResponse<AssignmentPlanDto>>())!.Data!;
        Assert.Equal(currentSessionId, createdPlan.AcademicSessionId);

        // Verify persisted AssignmentPlan, TaskOccurrence, and both student AssessmentInstances
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var planDb = await db.AssignmentPlans.IgnoreQueryFilters().FirstAsync(p => p.Id == createdPlan.Id);
            Assert.Equal(currentSessionId, planDb.AcademicSessionId);

            var occs = await db.TaskOccurrences.IgnoreQueryFilters().Where(o => o.AssignmentPlanId == planDb.Id).ToListAsync();
            Assert.Single(occs);
            Assert.Equal(currentSessionId, occs[0].AcademicSessionId);

            var insts = await db.AssessmentInstances.IgnoreQueryFilters().Where(i => i.TaskOccurrenceId == occs[0].Id).ToListAsync();
            Assert.Equal(2, insts.Count);
            Assert.All(insts, i => Assert.Equal(currentSessionId, i.AcademicSessionId));
        }

        // 6 & 7: Switch current session on branch, then run generate-due -> existing plan keeps original session!
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var cur = await db.AcademicSessions.IgnoreQueryFilters().FirstAsync(s => s.Id == currentSessionId);
            var fut = await db.AcademicSessions.IgnoreQueryFilters().FirstAsync(s => s.Id == futureSessionId);
            cur.IsCurrent = false;
            fut.IsCurrent = true;
            await db.SaveChangesAsync();
        }

        var genResp = await PostJsonAsync("/api/v1/assessment-assignments/generate-due", new GenerateDueOccurrencesRequest
        {
            AssignmentPlanId = createdPlan.Id,
            UpToDate = localToday.AddDays(8)
        }, principalToken);
        Assert.Equal(HttpStatusCode.OK, genResp.StatusCode);

        // 17: Coordinator reassignment preserves AcademicSessionId
        var reassignResp = await PostJsonAsync($"/api/v1/assessment-assignments/{createdPlan.Id}/reassign", new ReassignCoordinatorRequest
        {
            NewAssigneeUserId = coord2Id,
            Reason = "Coverage",
            UpdateScheduledOccurrences = true
        }, principalToken);
        Assert.Equal(HttpStatusCode.OK, reassignResp.StatusCode);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var planDb = await db.AssignmentPlans.IgnoreQueryFilters().FirstAsync(p => p.Id == createdPlan.Id);
            Assert.Equal(currentSessionId, planDb.AcademicSessionId);
            Assert.Equal(coord2Id, planDb.AssigneeUserId);

            var occs = await db.TaskOccurrences.IgnoreQueryFilters().Where(o => o.AssignmentPlanId == planDb.Id).ToListAsync();
            Assert.Equal(2, occs.Count);
            Assert.All(occs, o => Assert.Equal(currentSessionId, o.AcademicSessionId));

            var insts = await db.AssessmentInstances.IgnoreQueryFilters()
                .Where(i => occs.Select(o => o.Id).Contains(i.TaskOccurrenceId))
                .ToListAsync();
            Assert.Equal(4, insts.Count);
            Assert.All(insts, i => Assert.Equal(currentSessionId, i.AcademicSessionId));
        }

        // 8: Explicit authorized session ID (now futureSessionId) is accepted
        var explicitResp = await PostJsonAsync("/api/v1/assessment-assignments", new CreateAssignmentPlanRequest
        {
            Title = $"Explicit Session {tag}",
            TemplateId = templateId,
            AssigneeUserId = coord1Id,
            TargetType = "Student",
            GradeClassId = gradeId,
            ClassSectionId = sectionId,
            ExecutionMode = "PerStudent",
            Frequency = "OneTime",
            StartDate = localToday,
            DueDaysOffset = 2,
            GenerateImmediateOccurrence = true,
            AcademicSessionId = futureSessionId
        }, principalToken);
        Assert.Equal(HttpStatusCode.OK, explicitResp.StatusCode);
        var explicitPlan = (await explicitResp.Content.ReadFromJsonAsync<ApiResponse<AssignmentPlanDto>>())!.Data!;
        Assert.Equal(futureSessionId, explicitPlan.AcademicSessionId);

        // 12-16: Reports reconcile session filter, All Sessions, Session column, and zero duplicate counts
        var from = localToday.ToString("yyyy-MM-dd");
        var to = localToday.AddDays(14).ToString("yyyy-MM-dd");

        var filteredSummary = await GetAsync<SchoolAssessmentSummaryReportDto>(
            $"/api/v1/reports/assessment-summary?fromDate={from}&toDate={to}&academicSessionId={currentSessionId}",
            principalToken);
        // Only the 2 occurrences (4 student instances) linked to currentSessionId should appear; historical null & futureSessionId excluded
        Assert.Equal(2, filteredSummary.Summary.ScheduledTasksCount);
        Assert.Equal(4, filteredSummary.Summary.AssessmentCount);
        Assert.All(filteredSummary.Rows.Items, r => Assert.Equal($"2026–2027-{tag}", r.AcademicSessionName));

        var filteredStudent = await GetAsync<StudentAssessmentReportDto>(
            $"/api/v1/reports/student-assessments?fromDate={from}&toDate={to}&academicSessionId={currentSessionId}",
            principalToken);
        Assert.Equal(2, filteredStudent.Summary.ScheduledTasksCount);
        Assert.Equal(4, filteredStudent.Summary.AssessmentCount);
        Assert.Equal(2, filteredStudent.Summary.DistinctStudentsAssessed);
        Assert.All(filteredStudent.Rows.Items, r => Assert.Equal($"2026–2027-{tag}", r.AcademicSessionName));

        var allSessionsSummary = await GetAsync<SchoolAssessmentSummaryReportDto>(
            $"/api/v1/reports/assessment-summary?fromDate={from}&toDate={to}",
            principalToken);
        // 2 (currentSession) + 1 (futureSession, 2 instances) + 1 (historical unassigned, 1 instance) = 4 tasks, 7 instances
        Assert.Equal(4, allSessionsSummary.Summary.ScheduledTasksCount);
        Assert.Equal(7, allSessionsSummary.Summary.AssessmentCount);
        Assert.Contains(allSessionsSummary.Rows.Items, r => r.AcademicSessionName == "Unassigned");
        Assert.Contains(allSessionsSummary.Rows.Items, r => r.AcademicSessionName == $"2026–2027-{tag}");
        Assert.Contains(allSessionsSummary.Rows.Items, r => r.AcademicSessionName == $"2027–2028-{tag}");

        // Verify historical null record in DB stayed null
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var hist = await db.TaskOccurrences.IgnoreQueryFilters().FirstAsync(o => o.IdempotencyKey == $"HIST_{tag}");
            Assert.Null(hist.AcademicSessionId);
        }
    }

    [Fact]
    public async Task AssignmentCreation_RejectsNoCurrentSession_MultipleCurrentSessions_AndForgedSessionId()
    {
        var tag = Guid.NewGuid().ToString("N")[..8];
        Guid tenantAId, schoolAId, branchAId, templateAId, foreignSessionId;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var orgA = new Tenant { Name = $"Val Org A {tag}", Code = $"VA{tag[..4]}" };
            var orgB = new Tenant { Name = $"Val Org B {tag}", Code = $"VB{tag[..4]}" };
            db.Tenants.AddRange(orgA, orgB);

            var schoolA = new School { TenantId = orgA.Id, Name = $"School A {tag}", Code = $"SA{tag[..4]}", IsActive = true };
            var schoolB = new School { TenantId = orgB.Id, Name = $"School B {tag}", Code = $"SB{tag[..4]}", IsActive = true };
            db.Schools.AddRange(schoolA, schoolB);

            var branchA = new Branch { TenantId = orgA.Id, SchoolId = schoolA.Id, Name = $"Branch A {tag}", Code = $"BA{tag[..4]}", TimeZoneId = "Pakistan Standard Time", IsActive = true };
            var branchB = new Branch { TenantId = orgB.Id, SchoolId = schoolB.Id, Name = $"Branch B {tag}", Code = $"BB{tag[..4]}", TimeZoneId = "Pakistan Standard Time", IsActive = true };
            db.Branches.AddRange(branchA, branchB);

            var foreignSession = new AcademicSession
            {
                TenantId = orgB.Id,
                SchoolId = schoolB.Id,
                BranchId = branchB.Id,
                Name = $"Foreign {tag}",
                Code = $"FR{tag[..4]}",
                StartDate = new DateTime(2026, 8, 1),
                EndDate = new DateTime(2027, 6, 30),
                IsCurrent = true,
                IsClosed = false
            };
            db.AcademicSessions.Add(foreignSession);

            var tpl = new AssessmentTemplate { TenantId = orgA.Id, SchoolId = schoolA.Id, Name = $"Val Form {tag}", Code = $"VF{tag[..4]}", Category = "Teacher", TargetType = AssessmentTargetType.Teacher, IsActive = true };
            var ver = new TemplateVersion { TenantId = orgA.Id, TemplateId = tpl.Id, VersionNumber = 1, Status = TemplateStatus.Published, PublishedAtUtc = DateTime.UtcNow };
            ver.Criteria.Add(new TemplateCriterion { TenantId = orgA.Id, TemplateVersionId = ver.Id, Code = "C1", Title = "Clarity", ResponseType = CriterionResponseType.Rating1To5, MaxScore = 5, Weight = 100, ScoringMode = CriterionScoringMode.Direct, DisplayOrder = 1 });
            tpl.Versions.Add(ver);
            tpl.CurrentPublishedVersionId = ver.Id;
            db.AssessmentTemplates.Add(tpl);
            db.TemplateVersions.Add(ver);

            await db.SaveChangesAsync();

            tenantAId = orgA.Id;
            schoolAId = schoolA.Id;
            branchAId = branchA.Id;
            templateAId = tpl.Id;
            foreignSessionId = foreignSession.Id;
        }

        var (_, principalToken) = await CreateUserAsync($"val.prin.{tag}@test.pk", "Val Principal", tenantAId, schoolAId, branchAId, SystemRole.Principal);
        var (coordId, _) = await CreateUserAsync($"val.coord.{tag}@test.pk", "Val Coord", tenantAId, schoolAId, branchAId, SystemRole.Coordinator);
        var localToday = SchoolDateTimeHelper.GetLocalToday("Pakistan Standard Time");

        // 10: No current session configured -> 400 BadRequest with Academic Setup guidance
        var noSessionResp = await PostJsonAsync("/api/v1/assessment-assignments", new CreateAssignmentPlanRequest
        {
            Title = $"No Session {tag}",
            TemplateId = templateAId,
            AssigneeUserId = coordId,
            TargetType = "Teacher",
            Frequency = "OneTime",
            StartDate = localToday
        }, principalToken);
        Assert.Equal(HttpStatusCode.BadRequest, noSessionResp.StatusCode);
        var noSessionBody = await noSessionResp.Content.ReadAsStringAsync();
        Assert.Contains("Academic Setup", noSessionBody);

        // 9: Forged cross-tenant AcademicSessionId -> 403 Forbidden
        var forgedResp = await PostJsonAsync("/api/v1/assessment-assignments", new CreateAssignmentPlanRequest
        {
            Title = $"Forged Session {tag}",
            TemplateId = templateAId,
            AssigneeUserId = coordId,
            TargetType = "Teacher",
            Frequency = "OneTime",
            StartDate = localToday,
            AcademicSessionId = foreignSessionId
        }, principalToken);
        Assert.Equal(HttpStatusCode.Forbidden, forgedResp.StatusCode);

        // 11: Multiple current sessions on same branch -> 400 BadRequest
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            db.AcademicSessions.AddRange(
                new AcademicSession { TenantId = tenantAId, SchoolId = schoolAId, BranchId = branchAId, Name = $"Dup1 {tag}", StartDate = new DateTime(2026, 8, 1), EndDate = new DateTime(2027, 6, 30), IsCurrent = true },
                new AcademicSession { TenantId = tenantAId, SchoolId = schoolAId, BranchId = branchAId, Name = $"Dup2 {tag}", StartDate = new DateTime(2026, 8, 1), EndDate = new DateTime(2027, 6, 30), IsCurrent = true }
            );
            await db.SaveChangesAsync();
        }

        var multiSessionResp = await PostJsonAsync("/api/v1/assessment-assignments", new CreateAssignmentPlanRequest
        {
            Title = $"Multi Session {tag}",
            TemplateId = templateAId,
            AssigneeUserId = coordId,
            TargetType = "Teacher",
            Frequency = "OneTime",
            StartDate = localToday
        }, principalToken);
        Assert.Equal(HttpStatusCode.BadRequest, multiSessionResp.StatusCode);
        var multiBody = await multiSessionResp.Content.ReadAsStringAsync();
        Assert.Contains("Multiple current academic sessions", multiBody);
    }
}
