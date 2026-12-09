using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using EduScope.Application.Common.Helpers;
using EduScope.Contracts.Auth;
using EduScope.Contracts.Common;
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
using Xunit.Abstractions;

namespace EduScope.IntegrationTests;

[Collection(EduScopeTestCollection.Name)]
public class Phase71ReportingIntegrationTests : IClassFixture<EduScopeApiTestFactory>
{
    private readonly EduScopeApiTestFactory _factory;
    private readonly HttpClient _client;
    private readonly ITestOutputHelper _output;

    public Phase71ReportingIntegrationTests(EduScopeApiTestFactory factory, ITestOutputHelper output)
    {
        _factory = factory;
        _client = factory.CreateClient();
        _output = output;
    }

    private async Task<string> GetTokenAsync(string email, string password = "Password123!")
    {
        var resp = await _client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, password));
        resp.EnsureSuccessStatusCode();
        var body = await resp.Content.ReadFromJsonAsync<ApiResponse<LoginResponse>>();
        return body!.Data!.Token;
    }

    private async Task<T> SendGetAsync<T>(string url, string token)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var resp = await _client.SendAsync(req);
        if (!resp.IsSuccessStatusCode)
        {
            var err = await resp.Content.ReadAsStringAsync();
            throw new InvalidOperationException($"GET {url} returned {(int)resp.StatusCode}: {err}");
        }
        var body = await resp.Content.ReadFromJsonAsync<ApiResponse<T>>();
        return body!.Data!;
    }

    private async Task<HttpResponseMessage> SendGetRawAsync(string url, string token)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await _client.SendAsync(req);
    }

    private async Task<(Guid UserId, string Token)> CreateTestUserAsync(
        string email,
        string fullName,
        Guid? tenantId,
        Guid? schoolId,
        Guid? branchId,
        bool isPlatformAdmin = false,
        bool addScopeGrant = true,
        string? scopedGrade = null,
        string? scopedSubject = null,
        bool isActive = true,
        params SystemRole[] roles)
    {
        using var scope = _factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();

        var appUser = await userManager.FindByEmailAsync(email);
        if (appUser == null)
        {
            var domainUser = new User
            {
                Email = email,
                FullName = fullName,
                IsActive = isActive
            };
            db.DomainUsers.Add(domainUser);
            if (tenantId.HasValue && tenantId.Value != Guid.Empty && roles.Length > 0)
            {
                db.UserTenantMemberships.Add(new UserTenantMembership
                {
                    UserId = domainUser.Id,
                    TenantId = tenantId.Value,
                    PrimaryRole = roles[0],
                    IsActive = isActive
                });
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
                IsPlatformAdmin = isPlatformAdmin,
                IsActive = true
            };
            var res = await userManager.CreateAsync(appUser, "Password123!");
            Assert.True(res.Succeeded, string.Join("; ", res.Errors.Select(e => e.Description)));

            foreach (var role in roles)
            {
                await userManager.AddToRoleAsync(appUser, role.ToString());
                if (addScopeGrant && tenantId.HasValue && schoolId.HasValue && branchId.HasValue)
                {
                    db.UserScopeGrants.Add(new UserScopeGrant
                    {
                        TenantId = tenantId.Value,
                        UserId = domainUser.Id,
                        SchoolId = schoolId.Value,
                        BranchId = branchId.Value,
                        Role = role,
                        ScopedGrade = scopedGrade,
                        ScopedSubject = scopedSubject,
                        IsActive = true
                    });
                }
            }
            await db.SaveChangesAsync();
        }

        var token = await GetTokenAsync(email);
        return (appUser.Id, token);
    }

    private sealed class ReportingTestFixtureData
    {
        public Guid Tenant1Id { get; init; }
        public Guid Tenant2Id { get; init; }
        public Guid SchoolAId { get; init; }
        public Guid SchoolBId { get; init; }
        public Guid SchoolCId { get; init; }
        public Guid BranchA1Id { get; init; }
        public Guid BranchA2Id { get; init; }
        public Guid BranchB1Id { get; init; }
        public Guid BranchC1Id { get; init; }
        public Guid SessionA1Id { get; init; }
        public Guid SessionC1Id { get; init; }
        public Guid Grade8Id { get; init; }
        public Guid Section8AId { get; init; }
        public Guid SubjectEngId { get; init; }
        public Guid SubjectMathId { get; init; }
        public Guid AdanStudentId { get; init; }
        public Guid HamzaStudentId { get; init; }

        public Guid Owner1Id { get; init; }
        public string Owner1Token { get; init; } = string.Empty;
        public string PrincipalAToken { get; init; } = string.Empty;
        public string SeniorCoordA1Token { get; init; } = string.Empty;
        public string HodEngA1Token { get; init; } = string.Empty;
        public Guid Coord1Id { get; init; }
        public string Coord1Token { get; init; } = string.Empty;
        public Guid Coord2Id { get; init; }
        public string Coord2Token { get; init; } = string.Empty;
        public Guid Teacher1Id { get; init; }
        public string Teacher1Token { get; init; } = string.Empty;
        public Guid Teacher2Id { get; init; }
        public string Teacher2Token { get; init; } = string.Empty;
        public string SchoolAdminA1Token { get; init; } = string.Empty;
        public string ViewerRestrictedToken { get; init; } = string.Empty;
        public string ViewerSchoolAToken { get; init; } = string.Empty;
        public string SupportPlatformAdminToken { get; init; } = string.Empty;
        public string OtherTenantOwnerToken { get; init; } = string.Empty;
    }

    private async Task<ReportingTestFixtureData> SeedReportingFixtureAsync()
    {
        string tag = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
        Guid t1Id, t2Id, sAId, sBId, sCId, bA1Id, bA2Id, bB1Id, bC1Id;
        Guid sesA1Id, sesC1Id, g8Id, sec8AId, engId, mathId, adanId, hamzaId;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();

            var t1 = new Tenant { Name = $"Org1 {tag}", Code = $"ORG1_{tag}", Status = TenantStatus.Active, TimeZoneId = "Pakistan Standard Time" };
            var t2 = new Tenant { Name = $"Org2 {tag}", Code = $"ORG2_{tag}", Status = TenantStatus.Active, TimeZoneId = "Pakistan Standard Time" };
            db.Tenants.AddRange(t1, t2);
            await db.SaveChangesAsync();

            var sA = new School { TenantId = t1.Id, Name = $"School Alpha {tag}", Code = $"SA_{tag}" };
            var sB = new School { TenantId = t1.Id, Name = $"School Beta {tag}", Code = $"SB_{tag}" };
            var sC = new School { TenantId = t2.Id, Name = $"School Gamma {tag}", Code = $"SC_{tag}" };
            db.Schools.AddRange(sA, sB, sC);
            await db.SaveChangesAsync();

            var bA1 = new Branch { TenantId = t1.Id, SchoolId = sA.Id, Name = "Alpha Campus 1", Code = $"BA1_{tag}", TimeZoneId = "Pakistan Standard Time" };
            var bA2 = new Branch { TenantId = t1.Id, SchoolId = sA.Id, Name = "Alpha Campus 2", Code = $"BA2_{tag}", TimeZoneId = "Pakistan Standard Time" };
            var bB1 = new Branch { TenantId = t1.Id, SchoolId = sB.Id, Name = "Beta Main", Code = $"BB1_{tag}", TimeZoneId = "Pakistan Standard Time" };
            var bC1 = new Branch { TenantId = t2.Id, SchoolId = sC.Id, Name = "Gamma Main", Code = $"BC1_{tag}", TimeZoneId = "Pakistan Standard Time" };
            db.Branches.AddRange(bA1, bA2, bB1, bC1);
            await db.SaveChangesAsync();

            var sesA1 = new AcademicSession { TenantId = t1.Id, SchoolId = sA.Id, BranchId = bA1.Id, Name = "2026-2027", StartDate = new DateTime(2026, 8, 1), EndDate = new DateTime(2027, 6, 30), IsCurrent = true };
            var sesC1 = new AcademicSession { TenantId = t2.Id, SchoolId = sC.Id, BranchId = bC1.Id, Name = "2026-2027", StartDate = new DateTime(2026, 8, 1), EndDate = new DateTime(2027, 6, 30), IsCurrent = true };
            db.AcademicSessions.AddRange(sesA1, sesC1);

            var g8 = new GradeClass { TenantId = t1.Id, SchoolId = sA.Id, BranchId = bA1.Id, Name = "Grade 8", DisplayOrder = 1 };
            var sec8A = new ClassSection { TenantId = t1.Id, SchoolId = sA.Id, BranchId = bA1.Id, GradeClass = g8, SectionName = "A" };
            db.GradeClasses.Add(g8);
            db.ClassSections.Add(sec8A);

            var eng = new SubjectMaster { TenantId = t1.Id, SchoolId = sA.Id, BranchId = bA1.Id, Code = "ENG", Name = "English" };
            var math = new SubjectMaster { TenantId = t1.Id, SchoolId = sA.Id, BranchId = bA1.Id, Code = "MATH", Name = "Mathematics" };
            db.SubjectMasters.AddRange(eng, math);

            var adan = new Student { TenantId = t1.Id, SchoolId = sA.Id, BranchId = bA1.Id, FullName = "Adan Saeed", RollNumber = $"8-{tag}-1" };
            var hamza = new Student { TenantId = t1.Id, SchoolId = sA.Id, BranchId = bA1.Id, FullName = "Hamza Ali", RollNumber = $"8-{tag}-2" };
            db.Students.AddRange(adan, hamza);
            await db.SaveChangesAsync();

            t1Id = t1.Id; t2Id = t2.Id;
            sAId = sA.Id; sBId = sB.Id; sCId = sC.Id;
            bA1Id = bA1.Id; bA2Id = bA2.Id; bB1Id = bB1.Id; bC1Id = bC1.Id;
            sesA1Id = sesA1.Id; sesC1Id = sesC1.Id;
            g8Id = g8.Id; sec8AId = sec8A.Id;
            engId = eng.Id; mathId = math.Id;
            adanId = adan.Id; hamzaId = hamza.Id;
        }

        var (owner1Id, owner1Token) = await CreateTestUserAsync($"owner1.{tag}@test.pk", "Owner One", t1Id, sAId, bA1Id, false, false, null, null, true, SystemRole.Owner);
        var (_, principalAToken) = await CreateTestUserAsync($"principalA.{tag}@test.pk", "Principal Alpha", t1Id, sAId, bA1Id, false, true, null, null, true, SystemRole.Principal);
        var (_, seniorA1Token) = await CreateTestUserAsync($"seniorA1.{tag}@test.pk", "Senior Coord A1", t1Id, sAId, bA1Id, false, true, null, null, true, SystemRole.SeniorCoordinator);
        var (_, hodEngA1Token) = await CreateTestUserAsync($"hodEng.{tag}@test.pk", "HOD English", t1Id, sAId, bA1Id, false, true, null, "English", true, SystemRole.HOD);
        var (coord1Id, coord1Token) = await CreateTestUserAsync($"coord1.{tag}@test.pk", "Coordinator One", t1Id, sAId, bA1Id, false, true, null, null, true, SystemRole.Coordinator);
        var (coord2Id, coord2Token) = await CreateTestUserAsync($"coord2.{tag}@test.pk", "Coordinator Two (Inactive)", t1Id, sAId, bA2Id, false, true, null, null, false, SystemRole.Coordinator);
        var (teacher1Id, teacher1Token) = await CreateTestUserAsync($"teacher1.{tag}@test.pk", "Teacher One", t1Id, sAId, bA1Id, false, true, null, null, true, SystemRole.Teacher);
        var (teacher2Id, teacher2Token) = await CreateTestUserAsync($"teacher2.{tag}@test.pk", "Teacher Two", t1Id, sAId, bA1Id, false, true, null, null, true, SystemRole.Teacher);
        var (_, schoolAdminA1Token) = await CreateTestUserAsync($"adminA1.{tag}@test.pk", "SchoolAdmin A1", t1Id, sAId, bA1Id, false, true, null, null, true, SystemRole.SchoolAdmin);
        var (_, viewerRestrictedToken) = await CreateTestUserAsync($"viewerNoScope.{tag}@test.pk", "Viewer Unscoped", t1Id, null, null, false, false, null, null, true, SystemRole.ManagementViewer);
        var (_, viewerSchoolAToken) = await CreateTestUserAsync($"viewerSchoolA.{tag}@test.pk", "Viewer SchoolA", t1Id, sAId, null, false, false, null, null, true, SystemRole.ManagementViewer);
        var (_, supportAdminToken) = await CreateTestUserAsync($"supportPA.{tag}@test.pk", "Support PA", t1Id, sAId, bA1Id, true, false, null, null, true, SystemRole.PlatformAdmin);
        var (_, otherOwnerToken) = await CreateTestUserAsync($"owner2.{tag}@test.pk", "Owner Two", t2Id, sCId, bC1Id, false, false, null, null, true, SystemRole.Owner);

        // Add duplicate UserScopeGrant for HOD English to verify Edge Case #13 (no double-counting!)
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var hodUser = await db.DomainUsers.IgnoreQueryFilters().FirstAsync(u => u.Email == $"hodEng.{tag}@test.pk");
            db.UserScopeGrants.Add(new UserScopeGrant
            {
                TenantId = t1Id,
                UserId = hodUser.Id,
                SchoolId = sAId,
                BranchId = bA1Id,
                Role = SystemRole.HOD,
                ScopedSubject = "English",
                IsActive = true
            });

            var localToday = SchoolDateTimeHelper.GetLocalToday("Pakistan Standard Time");
            var tplTeacher = new AssessmentTemplate { TenantId = t1Id, SchoolId = sAId, Code = $"TPL_T_{tag}", Name = "Teacher Rubric", TargetType = AssessmentTargetType.Teacher };
            var tplStudent = new AssessmentTemplate { TenantId = t1Id, SchoolId = sAId, Code = $"TPL_S_{tag}", Name = "Student Notebook", TargetType = AssessmentTargetType.Student };
            db.AssessmentTemplates.AddRange(tplTeacher, tplStudent);
            await db.SaveChangesAsync();

            var verTeacher = new TemplateVersion { TenantId = t1Id, TemplateId = tplTeacher.Id, VersionNumber = 1, Status = TemplateStatus.Published, PublishedAtUtc = DateTime.UtcNow };
            var verStudent = new TemplateVersion { TenantId = t1Id, TemplateId = tplStudent.Id, VersionNumber = 1, Status = TemplateStatus.Published, PublishedAtUtc = DateTime.UtcNow };
            db.TemplateVersions.AddRange(verTeacher, verStudent);
            await db.SaveChangesAsync();

            var critT = new TemplateCriterion { TenantId = t1Id, TemplateVersionId = verTeacher.Id, Code = "C1", Title = "Clarity", ResponseType = CriterionResponseType.Rating1To5, ScoringMode = CriterionScoringMode.Direct, MaxScore = 5, Weight = 1 };
            var critS = new TemplateCriterion { TenantId = t1Id, TemplateVersionId = verStudent.Id, Code = "S1", Title = "Neatness", ResponseType = CriterionResponseType.NumericMarks, ScoringMode = CriterionScoringMode.Direct, MaxScore = 10, Weight = 1 };
            db.TemplateCriteria.AddRange(critT, critS);
            await db.SaveChangesAsync();

            // 1. Student Batch Task (1 TaskOccurrence -> 2 real Students: Adan Approved @ 100%, Hamza Returned, + 1 invalid Roster placeholder)
            var occBatch = new TaskOccurrence
            {
                TenantId = t1Id, SchoolId = sAId, BranchId = bA1Id, TemplateVersionId = verStudent.Id,
                AssigneeUserId = coord1Id, AssigneeName = "Coordinator One",
                AcademicSessionId = sesA1Id, GradeClassId = g8Id, ClassSectionId = sec8AId, SubjectId = engId,
                Title = "Notebook Check 8-A English", TargetName = "Grade 8-A Roster", TargetType = AssessmentTargetType.Student,
                GradeName = "Grade 8-A", SubjectName = "English", ExecutionMode = "PerStudent",
                ScheduledDate = localToday, DueDate = localToday.AddDays(2), Status = TaskOccurrenceStatus.Returned,
                IdempotencyKey = $"RPT_BATCH_{tag}", CreatedAtUtc = DateTime.UtcNow.AddHours(-10)
            };
            db.TaskOccurrences.Add(occBatch);
            await db.SaveChangesAsync();

            var instAdan1 = new AssessmentInstance
            {
                TenantId = t1Id, SchoolId = sAId, BranchId = bA1Id, TaskOccurrenceId = occBatch.Id, TemplateVersionId = verStudent.Id,
                TargetId = adanId, TargetType = AssessmentTargetType.Student, TargetDisplayName = $"Adan Saeed (Roll: 8-{tag}-1)",
                EvaluatorUserId = coord1Id, AcademicSessionId = sesA1Id, ClassSectionId = sec8AId, SubjectId = engId,
                Status = AssessmentStatus.Approved, RawScoreEarned = 100, MaxScorePossible = 100, NormalizedPercentage = 100.00m,
                SubmittedAtUtc = DateTime.UtcNow.AddHours(-6), ApprovedAtUtc = DateTime.UtcNow.AddHours(-4)
            };
            var instHamza = new AssessmentInstance
            {
                TenantId = t1Id, SchoolId = sAId, BranchId = bA1Id, TaskOccurrenceId = occBatch.Id, TemplateVersionId = verStudent.Id,
                TargetId = hamzaId, TargetType = AssessmentTargetType.Student, TargetDisplayName = $"Hamza Ali (Roll: 8-{tag}-2)",
                EvaluatorUserId = coord1Id, AcademicSessionId = sesA1Id, ClassSectionId = sec8AId, SubjectId = engId,
                Status = AssessmentStatus.Returned, ReturnReason = "Re-check index page",
                SubmittedAtUtc = DateTime.UtcNow.AddHours(-5)
            };
            var instPlaceholder = new AssessmentInstance
            {
                TenantId = t1Id, SchoolId = sAId, BranchId = bA1Id, TaskOccurrenceId = occBatch.Id, TemplateVersionId = verStudent.Id,
                TargetId = g8Id, TargetType = AssessmentTargetType.Student, TargetDisplayName = "Grade 8-A Roster",
                EvaluatorUserId = coord1Id, AcademicSessionId = sesA1Id, ClassSectionId = sec8AId, SubjectId = engId,
                Status = AssessmentStatus.Draft
            };
            db.AssessmentInstances.AddRange(instAdan1, instHamza, instPlaceholder);

            // 2. Same student (Adan) assessed a SECOND time in Mathematics (Approved @ 0.00m numeric zero score!)
            var occAdan2 = new TaskOccurrence
            {
                TenantId = t1Id, SchoolId = sAId, BranchId = bA1Id, TemplateVersionId = verStudent.Id,
                AssigneeUserId = coord1Id, AssigneeName = "Coordinator One",
                AcademicSessionId = sesA1Id, GradeClassId = g8Id, ClassSectionId = sec8AId, SubjectId = mathId,
                Title = "Math Notebook Check", TargetName = "Adan Saeed", TargetType = AssessmentTargetType.Student,
                GradeName = "Grade 8-A", SubjectName = "Mathematics", ExecutionMode = "SingleTarget",
                ScheduledDate = localToday, DueDate = localToday.AddDays(1), Status = TaskOccurrenceStatus.Approved,
                IdempotencyKey = $"RPT_ADAN_MATH_{tag}", CreatedAtUtc = DateTime.UtcNow.AddHours(-8)
            };
            db.TaskOccurrences.Add(occAdan2);
            await db.SaveChangesAsync();

            var instAdan2 = new AssessmentInstance
            {
                TenantId = t1Id, SchoolId = sAId, BranchId = bA1Id, TaskOccurrenceId = occAdan2.Id, TemplateVersionId = verStudent.Id,
                TargetId = adanId, TargetType = AssessmentTargetType.Student, TargetDisplayName = $"Adan Saeed (Roll: 8-{tag}-1)",
                EvaluatorUserId = coord1Id, AcademicSessionId = sesA1Id, ClassSectionId = sec8AId, SubjectId = mathId,
                Status = AssessmentStatus.Approved, RawScoreEarned = 0m, MaxScorePossible = 100m, NormalizedPercentage = 0.00m,
                SubmittedAtUtc = DateTime.UtcNow.AddHours(-4), ApprovedAtUtc = DateTime.UtcNow.AddHours(-2)
            };
            db.AssessmentInstances.Add(instAdan2);

            // 3. Two-Tier Teacher Observation (Tier 1 approved -> UnderReview, NOT final Approved; has 2 approval history entries including prior Return)
            var occT1 = new TaskOccurrence
            {
                TenantId = t1Id, SchoolId = sAId, BranchId = bA1Id, TemplateVersionId = verTeacher.Id,
                AssigneeUserId = coord1Id, AssigneeName = "Coordinator One",
                AcademicSessionId = sesA1Id, GradeClassId = g8Id, ClassSectionId = sec8AId, SubjectId = engId,
                Title = "Teacher Obs Tier2 Pending", TargetId = teacher1Id, TargetName = "Teacher One", TargetType = AssessmentTargetType.Teacher,
                GradeName = "Grade 8-A", SubjectName = "English",
                ScheduledDate = localToday, DueDate = localToday.AddDays(-1), Status = TaskOccurrenceStatus.UnderReview,
                IdempotencyKey = $"RPT_OBS_T1_{tag}", CreatedAtUtc = DateTime.UtcNow.AddHours(-12)
            };
            db.TaskOccurrences.Add(occT1);
            await db.SaveChangesAsync();

            var instT1 = new AssessmentInstance
            {
                TenantId = t1Id, SchoolId = sAId, BranchId = bA1Id, TaskOccurrenceId = occT1.Id, TemplateVersionId = verTeacher.Id,
                TargetId = teacher1Id, TargetType = AssessmentTargetType.Teacher, TargetDisplayName = "Teacher One",
                EvaluatorUserId = coord1Id, AcademicSessionId = sesA1Id, ClassSectionId = sec8AId, SubjectId = engId,
                Status = AssessmentStatus.UnderReview, ApprovalPolicySnapshot = ApprovalMode.TwoTier, RequiredApprovalTiers = 2, CurrentApprovalTier = 2,
                NormalizedPercentage = 95m, SubmittedAtUtc = DateTime.UtcNow.AddHours(-8)
            };
            db.AssessmentInstances.Add(instT1);
            await db.SaveChangesAsync();

            // Prior return events + Tier 1 approval on instT1 (must NOT inflate AssessmentCount or ApprovedCount!)
            db.AssessmentApprovalHistories.AddRange(
                new AssessmentApprovalHistory { TenantId = t1Id, AssessmentInstanceId = instT1.Id, ApprovalTier = 1, ReviewerUserId = owner1Id, ReviewerName = "Supervisor", ReviewerRole = "Principal", Decision = ApprovalDecision.Returned, Remarks = "Fix 1", PreviousStatus = AssessmentStatus.Submitted, NextStatus = AssessmentStatus.Returned, DecidedAtUtc = DateTime.UtcNow.AddHours(-10) },
                new AssessmentApprovalHistory { TenantId = t1Id, AssessmentInstanceId = instT1.Id, ApprovalTier = 1, ReviewerUserId = owner1Id, ReviewerName = "Supervisor", ReviewerRole = "Principal", Decision = ApprovalDecision.Returned, Remarks = "Fix 2", PreviousStatus = AssessmentStatus.Submitted, NextStatus = AssessmentStatus.Returned, DecidedAtUtc = DateTime.UtcNow.AddHours(-9) },
                new AssessmentApprovalHistory { TenantId = t1Id, AssessmentInstanceId = instT1.Id, ApprovalTier = 1, ReviewerUserId = owner1Id, ReviewerName = "Senior", ReviewerRole = "SeniorCoordinator", Decision = ApprovalDecision.Approved, PreviousStatus = AssessmentStatus.Submitted, NextStatus = AssessmentStatus.UnderReview, PreviousTier = 1, NextTier = 2, DecidedAtUtc = DateTime.UtcNow.AddHours(-7) }
            );

            // 4. Teacher 1 Approved & Released (Historical null ReleasedAtUtc) + All-N/A (NormalizedPercentage = null)
            var occT2 = new TaskOccurrence
            {
                TenantId = t1Id, SchoolId = sAId, BranchId = bA1Id, TemplateVersionId = verTeacher.Id,
                AssigneeUserId = coord1Id, AssigneeName = "Coordinator One",
                AcademicSessionId = sesA1Id, GradeClassId = g8Id, ClassSectionId = sec8AId, SubjectId = engId,
                Title = "Teacher Obs Released Historical", TargetId = teacher1Id, TargetName = "Teacher One", TargetType = AssessmentTargetType.Teacher,
                GradeName = "Grade 8-A", SubjectName = "English",
                ScheduledDate = localToday, DueDate = localToday, Status = TaskOccurrenceStatus.Approved,
                IdempotencyKey = $"RPT_OBS_REL_{tag}"
            };
            // 5. Teacher 1 Approved & UNRELEASED (ManualRelease)
            var occT3 = new TaskOccurrence
            {
                TenantId = t1Id, SchoolId = sAId, BranchId = bA1Id, TemplateVersionId = verTeacher.Id,
                AssigneeUserId = coord1Id, AssigneeName = "Coordinator One",
                AcademicSessionId = sesA1Id, GradeClassId = g8Id, ClassSectionId = sec8AId, SubjectId = engId,
                Title = "Teacher Obs Unreleased", TargetId = teacher1Id, TargetName = "Teacher One", TargetType = AssessmentTargetType.Teacher,
                GradeName = "Grade 8-A", SubjectName = "English",
                ScheduledDate = localToday, DueDate = localToday, Status = TaskOccurrenceStatus.Approved,
                IdempotencyKey = $"RPT_OBS_UNREL_{tag}"
            };
            // 6. Teacher 2 Approved & Released & Acknowledged (80%)
            var occT4 = new TaskOccurrence
            {
                TenantId = t1Id, SchoolId = sAId, BranchId = bA1Id, TemplateVersionId = verTeacher.Id,
                AssigneeUserId = coord1Id, AssigneeName = "Coordinator One",
                AcademicSessionId = sesA1Id, GradeClassId = g8Id, ClassSectionId = sec8AId, SubjectId = engId,
                Title = "Teacher 2 Obs Acknowledged", TargetId = teacher2Id, TargetName = "Teacher Two", TargetType = AssessmentTargetType.Teacher,
                GradeName = "Grade 8-A", SubjectName = "English",
                ScheduledDate = localToday, DueDate = localToday, Status = TaskOccurrenceStatus.Approved,
                IdempotencyKey = $"RPT_OBS_T2_{tag}"
            };
            // 7. Overdue Draft in Branch A2 by inactive Coord 2 (plus Cancelled task that must be excluded)
            var occA2 = new TaskOccurrence
            {
                TenantId = t1Id, SchoolId = sAId, BranchId = bA2Id, TemplateVersionId = verTeacher.Id,
                AssigneeUserId = coord2Id, AssigneeName = "Coordinator Two (Inactive)",
                Title = "Campus 2 Overdue Obs", TargetId = teacher1Id, TargetName = "Teacher One", TargetType = AssessmentTargetType.Teacher,
                GradeName = "Grade 8", SubjectName = "English",
                ScheduledDate = localToday.AddDays(-3), DueDate = localToday.AddDays(-1), Status = TaskOccurrenceStatus.Scheduled,
                IdempotencyKey = $"RPT_OBS_A2_{tag}"
            };
            var occCancelled = new TaskOccurrence
            {
                TenantId = t1Id, SchoolId = sAId, BranchId = bA1Id, TemplateVersionId = verTeacher.Id,
                AssigneeUserId = coord1Id, AssigneeName = "Coordinator One",
                Title = "Cancelled Obs", TargetId = teacher1Id, TargetName = "Teacher One", TargetType = AssessmentTargetType.Teacher,
                ScheduledDate = localToday, DueDate = localToday.AddDays(-2), Status = TaskOccurrenceStatus.Cancelled,
                IdempotencyKey = $"RPT_OBS_CANCEL_{tag}"
            };
            // 8. School Beta (same Org) Approved @ 60%
            var occB1 = new TaskOccurrence
            {
                TenantId = t1Id, SchoolId = sBId, BranchId = bB1Id, TemplateVersionId = verTeacher.Id,
                AssigneeUserId = coord1Id, AssigneeName = "Coordinator One",
                Title = "School Beta Obs", TargetId = teacher1Id, TargetName = "Teacher One", TargetType = AssessmentTargetType.Teacher,
                ScheduledDate = localToday, DueDate = localToday, Status = TaskOccurrenceStatus.Approved,
                IdempotencyKey = $"RPT_OBS_B1_{tag}"
            };
            // 9. School Gamma (Tenant 2) Approved @ 90%
            var occC1 = new TaskOccurrence
            {
                TenantId = t2Id, SchoolId = sCId, BranchId = bC1Id, TemplateVersionId = verTeacher.Id,
                AssigneeUserId = coord1Id, AssigneeName = "Other Coord",
                Title = "Other Tenant Obs", TargetId = teacher1Id, TargetName = "Other Teacher", TargetType = AssessmentTargetType.Teacher,
                ScheduledDate = localToday, DueDate = localToday, Status = TaskOccurrenceStatus.Approved,
                IdempotencyKey = $"RPT_OBS_C1_{tag}"
            };

            db.TaskOccurrences.AddRange(occT2, occT3, occT4, occA2, occCancelled, occB1, occC1);
            await db.SaveChangesAsync();

            var instT2 = new AssessmentInstance
            {
                TenantId = t1Id, SchoolId = sAId, BranchId = bA1Id, TaskOccurrenceId = occT2.Id, TemplateVersionId = verTeacher.Id,
                TargetId = teacher1Id, TargetType = AssessmentTargetType.Teacher, TargetDisplayName = "Teacher One",
                EvaluatorUserId = coord1Id, AcademicSessionId = sesA1Id, ClassSectionId = sec8AId, SubjectId = engId,
                Status = AssessmentStatus.Approved, NormalizedPercentage = null, // All N/A
                IsReleased = true, ReleasedAtUtc = null, ApprovedAtUtc = DateTime.UtcNow.AddDays(-1)
            };
            var instT3 = new AssessmentInstance
            {
                TenantId = t1Id, SchoolId = sAId, BranchId = bA1Id, TaskOccurrenceId = occT3.Id, TemplateVersionId = verTeacher.Id,
                TargetId = teacher1Id, TargetType = AssessmentTargetType.Teacher, TargetDisplayName = "Teacher One",
                EvaluatorUserId = coord1Id, AcademicSessionId = sesA1Id, ClassSectionId = sec8AId, SubjectId = engId,
                Status = AssessmentStatus.Approved, NormalizedPercentage = 70m,
                IsReleased = false, ApprovedAtUtc = DateTime.UtcNow.AddHours(-2)
            };
            var instT4 = new AssessmentInstance
            {
                TenantId = t1Id, SchoolId = sAId, BranchId = bA1Id, TaskOccurrenceId = occT4.Id, TemplateVersionId = verTeacher.Id,
                TargetId = teacher2Id, TargetType = AssessmentTargetType.Teacher, TargetDisplayName = "Teacher Two",
                EvaluatorUserId = coord1Id, AcademicSessionId = sesA1Id, ClassSectionId = sec8AId, SubjectId = engId,
                Status = AssessmentStatus.Approved, NormalizedPercentage = 80m,
                IsReleased = true, ReleasedAtUtc = DateTime.UtcNow.AddHours(-3),
                AcknowledgedAtUtc = DateTime.UtcNow.AddHours(-1), AcknowledgedByUserId = teacher2Id
            };
            var instA2 = new AssessmentInstance
            {
                TenantId = t1Id, SchoolId = sAId, BranchId = bA2Id, TaskOccurrenceId = occA2.Id, TemplateVersionId = verTeacher.Id,
                TargetId = teacher1Id, TargetType = AssessmentTargetType.Teacher, TargetDisplayName = "Teacher One",
                EvaluatorUserId = coord2Id, Status = AssessmentStatus.Draft
            };
            var instCancelled = new AssessmentInstance
            {
                TenantId = t1Id, SchoolId = sAId, BranchId = bA1Id, TaskOccurrenceId = occCancelled.Id, TemplateVersionId = verTeacher.Id,
                TargetId = teacher1Id, TargetType = AssessmentTargetType.Teacher, TargetDisplayName = "Teacher One",
                EvaluatorUserId = coord1Id, Status = AssessmentStatus.Draft
            };
            var instB1 = new AssessmentInstance
            {
                TenantId = t1Id, SchoolId = sBId, BranchId = bB1Id, TaskOccurrenceId = occB1.Id, TemplateVersionId = verTeacher.Id,
                TargetId = teacher1Id, TargetType = AssessmentTargetType.Teacher, TargetDisplayName = "Teacher One",
                EvaluatorUserId = coord1Id, Status = AssessmentStatus.Approved, NormalizedPercentage = 60m,
                IsReleased = true, ReleasedAtUtc = DateTime.UtcNow.AddHours(-1), ApprovedAtUtc = DateTime.UtcNow.AddHours(-1)
            };
            var instC1 = new AssessmentInstance
            {
                TenantId = t2Id, SchoolId = sCId, BranchId = bC1Id, TaskOccurrenceId = occC1.Id, TemplateVersionId = verTeacher.Id,
                TargetId = teacher1Id, TargetType = AssessmentTargetType.Teacher, TargetDisplayName = "Other Teacher",
                EvaluatorUserId = coord1Id, Status = AssessmentStatus.Approved, NormalizedPercentage = 90m,
                IsReleased = true, ReleasedAtUtc = DateTime.UtcNow.AddHours(-1), ApprovedAtUtc = DateTime.UtcNow.AddHours(-1)
            };
            db.AssessmentInstances.AddRange(instT2, instT3, instT4, instA2, instCancelled, instB1, instC1);
            await db.SaveChangesAsync();

            // Corrective Actions (1 closed-late with multiple updates/history, 1 overdue open, 1 linked to UNRELEASED teacher obs, 1 cancelled)
            var caClosedLate = new CorrectiveAction
            {
                TenantId = t1Id, SchoolId = sAId, BranchId = bA1Id, AssessmentInstanceId = instT2.Id,
                Title = "Closed Late Action", AssignedToUserId = teacher1Id, AssignedToName = "Teacher One",
                CreatedByUserId = owner1Id, CreatedByName = "Principal Alpha", Priority = ActionPriority.High,
                Status = ActionStatus.Closed, DueDate = localToday.AddDays(-2), ClosedAtUtc = DateTime.UtcNow, WasClosedLate = true
            };
            caClosedLate.Updates.Add(new CorrectiveActionUpdate { TenantId = t1Id, AuthorUserId = teacher1Id, AuthorName = "Teacher One", AuthorRole = "Teacher", Notes = "Update 1" });
            caClosedLate.Updates.Add(new CorrectiveActionUpdate { TenantId = t1Id, AuthorUserId = teacher1Id, AuthorName = "Teacher One", AuthorRole = "Teacher", Notes = "Update 2" });
            caClosedLate.History.Add(new CorrectiveActionHistory { TenantId = t1Id, ActorUserId = owner1Id, ActorName = "Principal Alpha", ActorRole = "Principal", EventType = "Created", NewStatus = ActionStatus.Open });
            caClosedLate.History.Add(new CorrectiveActionHistory { TenantId = t1Id, ActorUserId = owner1Id, ActorName = "Principal Alpha", ActorRole = "Principal", EventType = "Reopened", PreviousStatus = ActionStatus.Closed, NewStatus = ActionStatus.InProgress });

            var caOverdueUnreleased = new CorrectiveAction
            {
                TenantId = t1Id, SchoolId = sAId, BranchId = bA1Id, AssessmentInstanceId = instT3.Id,
                Title = "Hidden Until Released Action", AssignedToUserId = teacher1Id, AssignedToName = "Teacher One",
                CreatedByUserId = owner1Id, CreatedByName = "Principal Alpha", Priority = ActionPriority.Critical,
                Status = ActionStatus.Open, DueDate = localToday.AddDays(-1)
            };
            var caCancelled = new CorrectiveAction
            {
                TenantId = t1Id, SchoolId = sAId, BranchId = bA1Id,
                Title = "Cancelled Action", AssignedToUserId = teacher1Id, AssignedToName = "Teacher One",
                CreatedByUserId = owner1Id, CreatedByName = "Principal Alpha", Priority = ActionPriority.Low,
                Status = ActionStatus.Cancelled, DueDate = localToday.AddDays(-5)
            };
            var caSchoolB = new CorrectiveAction
            {
                TenantId = t1Id, SchoolId = sBId, BranchId = bB1Id,
                Title = "School Beta Open Action", AssignedToUserId = teacher1Id, AssignedToName = "Teacher One",
                CreatedByUserId = owner1Id, CreatedByName = "Owner One", Priority = ActionPriority.Medium,
                Status = ActionStatus.InProgress, DueDate = localToday.AddDays(-1)
            };
            db.CorrectiveActions.AddRange(caClosedLate, caOverdueUnreleased, caCancelled, caSchoolB);
            await db.SaveChangesAsync();

            // Backdate CreatedAtUtc on occBatch/occAdan2/occT1 directly in SQL (bypassing SaveChangesAsync CreatedAtUtc stamp) for turnaround test
            var backdatedOccIds = new[] { occBatch.Id, occAdan2.Id, occT1.Id };
            await db.TaskOccurrences.IgnoreQueryFilters()
                .Where(t => backdatedOccIds.Contains(t.Id))
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.CreatedAtUtc, DateTime.UtcNow.AddHours(-12)));
        }

        return new ReportingTestFixtureData
        {
            Tenant1Id = t1Id,
            Tenant2Id = t2Id,
            SchoolAId = sAId,
            SchoolBId = sBId,
            SchoolCId = sCId,
            BranchA1Id = bA1Id,
            BranchA2Id = bA2Id,
            BranchB1Id = bB1Id,
            BranchC1Id = bC1Id,
            SessionA1Id = sesA1Id,
            SessionC1Id = sesC1Id,
            Grade8Id = g8Id,
            Section8AId = sec8AId,
            SubjectEngId = engId,
            SubjectMathId = mathId,
            AdanStudentId = adanId,
            HamzaStudentId = hamzaId,
            Owner1Id = owner1Id,
            Owner1Token = owner1Token,
            PrincipalAToken = principalAToken,
            SeniorCoordA1Token = seniorA1Token,
            HodEngA1Token = hodEngA1Token,
            Coord1Id = coord1Id,
            Coord1Token = coord1Token,
            Coord2Id = coord2Id,
            Coord2Token = coord2Token,
            Teacher1Id = teacher1Id,
            Teacher1Token = teacher1Token,
            Teacher2Id = teacher2Id,
            Teacher2Token = teacher2Token,
            SchoolAdminA1Token = schoolAdminA1Token,
            ViewerRestrictedToken = viewerRestrictedToken,
            ViewerSchoolAToken = viewerSchoolAToken,
            SupportPlatformAdminToken = supportAdminToken,
            OtherTenantOwnerToken = otherOwnerToken
        };
    }

    [Fact]
    public async Task CoreAggregations_VerifyGrain_TwoTier_ZeroAndNaScores_BatchAndMultiSchoolReconciliation()
    {
        var fx = await SeedReportingFixtureAsync();

        // 1. Principal School A Assessment Summary
        // School A active non-cancelled tasks: occBatch, occAdan2, occT1, occT2, occT3, occT4, occA2 = 7 tasks (+ 1 cancelled)
        // School A eligible instances: instAdan1 (100%, Approved), instHamza (Returned), instAdan2 (0%, Approved),
        //   instT1 (UnderReview Tier 2), instT2 (null% All-NA, Approved), instT3 (70%, Approved), instT4 (80%, Approved), instA2 (Draft, Overdue)
        //   Total = 8 instances (placeholder and cancelled excluded!).
        //   Approved = 5 (Adan1, Adan2, T2, T3, T4). Scored Approved = 4 (100, 0, 70, 80 -> avg = 250 / 4 = 62.50%).
        var rptA = await SendGetAsync<SchoolAssessmentSummaryReportDto>("/api/v1/reports/assessment-summary", fx.PrincipalAToken);
        Assert.Equal(7, rptA.Summary.ScheduledTasksCount);
        Assert.Equal(1, rptA.Summary.CancelledTasksCount);
        Assert.Equal(8, rptA.Summary.AssessmentCount);
        Assert.Equal(5, rptA.Summary.ApprovedCount);
        Assert.Equal(1, rptA.Summary.AwaitingReviewCount); // instT1 Tier 2 UnderReview (NOT counted as Approved!)
        Assert.Equal(1, rptA.Summary.ReturnedCount);
        Assert.Equal(1, rptA.Summary.NotStartedCount); // instA2
        Assert.Equal(1, rptA.Summary.OverdueCount); // instA2 only (T1 is UnderReview, Cancelled excluded)
        Assert.Equal(62.5m, rptA.Summary.CompletionRate); // 5 / 8 * 100
        Assert.Equal(4, rptA.Summary.ScoredAssessmentsCount);
        Assert.Equal(62.50m, rptA.Summary.AverageApprovedScore);

        // 2. Student Assessment Summary (Adan x2, Hamza x1 -> DistinctStudents=2, Assessments=3, Tasks=2)
        var stuRpt = await SendGetAsync<StudentAssessmentReportDto>("/api/v1/reports/student-assessments", fx.PrincipalAToken);
        Assert.Equal(2, stuRpt.Summary.ScheduledTasksCount);
        Assert.Equal(2, stuRpt.Summary.DistinctStudentsAssessed);
        Assert.Equal(3, stuRpt.Summary.AssessmentCount);
        Assert.Equal(2, stuRpt.Summary.ApprovedCount); // Adan1 (100%) + Adan2 (0%)
        Assert.Equal(1, stuRpt.Summary.ReturnedCount); // Hamza
        Assert.Equal(50.00m, stuRpt.Summary.AverageApprovedScore); // (100 + 0) / 2 = 50.00%

        // 3. Coordinator Work Summary (Separated current Returned vs historical Return events + Inactive staff preserved)
        var coordRpt = await SendGetAsync<CoordinatorWorkloadReportDto>("/api/v1/reports/coordinator-workload", fx.PrincipalAToken);
        Assert.Equal(2, coordRpt.Summary.CoordinatorsCount);
        var c1Row = coordRpt.Rows.Items.Single(r => r.CoordinatorUserId == fx.Coord1Id);
        Assert.Equal(7, c1Row.AssignedAssessmentCount);
        Assert.Equal(1, c1Row.CurrentlyReturnedCount); // Hamza only
        Assert.Equal(2, c1Row.ReturnDecisionEventsCount); // 2 historical return decisions on instT1
        Assert.Equal(5, c1Row.ApprovedCount);
        Assert.NotNull(c1Row.AverageTurnaroundHours);

        var c2Row = coordRpt.Rows.Items.Single(r => r.CoordinatorUserId == fx.Coord2Id);
        Assert.False(c2Row.IsActiveStaff);
        Assert.Equal(1, c2Row.AssignedAssessmentCount);
        Assert.Equal(1, c2Row.OverdueCount);

        // 4. Teacher Observation Summary (Approved vs Released vs Acknowledged, historical null ReleasedAtUtc)
        var obsRpt = await SendGetAsync<TeacherObservationReportDto>("/api/v1/reports/teacher-observations", fx.PrincipalAToken);
        Assert.Equal(5, obsRpt.Summary.TotalObservationsCount); // T1, T2, T3, T4, A2
        Assert.Equal(1, obsRpt.Summary.AwaitingReviewCount); // T1
        Assert.Equal(3, obsRpt.Summary.ApprovedCount); // T2, T3, T4
        Assert.Equal(1, obsRpt.Summary.AwaitingReleaseCount); // T3 (ManualRelease unreleased)
        Assert.Equal(2, obsRpt.Summary.ReleasedCount); // T2 (historical null ReleasedAtUtc), T4
        Assert.Equal(1, obsRpt.Summary.AcknowledgedCount); // T4
        Assert.Equal(1, obsRpt.Summary.ReleasedNotAcknowledgedCount); // T2
        Assert.Equal(75.00m, obsRpt.Summary.AverageApprovedScore); // (70 + 80) / 2 (T2 is All-N/A null)
        var histRow = obsRpt.Rows.Items.Single(r => r.TeacherUserId == fx.Teacher1Id && r.IsReleased);
        Assert.Null(histRow.ReleasedAtUtc); // Never fabricated!

        // 5. Corrective Actions Summary (No double-counting from updates/history, Closed-late, Cancelled excluded from rate)
        var caRpt = await SendGetAsync<CorrectiveActionReportDto>("/api/v1/reports/corrective-actions", fx.PrincipalAToken);
        Assert.Equal(3, caRpt.Summary.TotalActionsCount);
        Assert.Equal(1, caRpt.Summary.ClosedCount);
        Assert.Equal(1, caRpt.Summary.ClosedLateCount);
        Assert.Equal(1, caRpt.Summary.OpenCount);
        Assert.Equal(1, caRpt.Summary.OverdueOpenCount); // Cancelled and Closed excluded
        Assert.Equal(1, caRpt.Summary.CancelledCount);
        Assert.Equal(2, caRpt.Summary.EligibleForClosureCount); // 3 - 1 cancelled
        Assert.Equal(50.0m, caRpt.Summary.ClosureRate); // 1 / 2 * 100

        // 6. Owner Multi-School Comparison & Weighted Overall Score
        // School A: 8 assessments, 5 approved, 4 scored (sum=250, avg=62.50%)
        // School B: 1 assessment, 1 approved, 1 scored (sum=60, avg=60.00%)
        // Weighted overall = (250 + 60) / (4 + 1) = 310 / 5 = 62.00% (NOT simple mean (62.5+60)/2 = 61.25%)
        var cmp = await SendGetAsync<SchoolComparisonReportDto>("/api/v1/reports/school-comparison", fx.Owner1Token);
        Assert.Equal(2, cmp.Summary.TotalSchoolsCount);
        Assert.Equal(9, cmp.Summary.TotalAssessmentsCount);
        Assert.Equal(6, cmp.Summary.TotalApprovedCount);
        Assert.Equal(62.00m, cmp.Summary.OverallAverageApprovedScore);
        Assert.DoesNotContain(cmp.Schools, s => s.SchoolId == fx.SchoolCId);
    }

    [Fact]
    public async Task SecurityAndScopeIsolation_EnforcedAcrossAllRolesAndForgedIds()
    {
        var fx = await SeedReportingFixtureAsync();

        // 1. Principal of School A: sees 1-school comparison for School A, DENIED School B / School C
        var principalCmp = await SendGetAsync<SchoolComparisonReportDto>("/api/v1/reports/school-comparison", fx.PrincipalAToken);
        Assert.Single(principalCmp.Schools);
        Assert.Equal(fx.SchoolAId, principalCmp.Schools[0].SchoolId);

        Assert.Equal(HttpStatusCode.Forbidden, (await SendGetRawAsync($"/api/v1/reports/assessment-summary?schoolId={fx.SchoolBId}", fx.PrincipalAToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendGetRawAsync($"/api/v1/reports/school-comparison?schoolId={fx.SchoolCId}", fx.Owner1Token)).StatusCode);

        // 2. SeniorCoordinator Branch A1 cannot escape to Branch A2
        var scRpt = await SendGetAsync<SchoolAssessmentSummaryReportDto>("/api/v1/reports/assessment-summary", fx.SeniorCoordA1Token);
        Assert.All(scRpt.Rows.Items, r => Assert.Equal(fx.BranchA1Id, r.BranchId));
        Assert.Equal(HttpStatusCode.Forbidden, (await SendGetRawAsync($"/api/v1/reports/assessment-summary?branchId={fx.BranchA2Id}", fx.SeniorCoordA1Token)).StatusCode);

        // 3. HOD Subject Scope (English only, duplicate grant does NOT duplicate counts)
        var hodRpt = await SendGetAsync<SchoolAssessmentSummaryReportDto>("/api/v1/reports/assessment-summary", fx.HodEngA1Token);
        Assert.All(hodRpt.Rows.Items, r => Assert.Equal("English", r.SubjectName));
        Assert.DoesNotContain(hodRpt.Rows.Items, r => r.SubjectName == "Mathematics");
        Assert.Equal(6, hodRpt.Summary.AssessmentCount); // Adan1, Hamza, T1, T2, T3, T4 (excludes Adan2 Math & A2 branch)

        // 4. Coordinator own workload only, denied other reports & forged coordinatorId
        var coordOwn = await SendGetAsync<CoordinatorWorkloadReportDto>("/api/v1/reports/coordinator-workload", fx.Coord1Token);
        Assert.Single(coordOwn.Rows.Items);
        Assert.Equal(fx.Coord1Id, coordOwn.Rows.Items[0].CoordinatorUserId);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendGetRawAsync($"/api/v1/reports/coordinator-workload?coordinatorId={fx.Coord2Id}", fx.Coord1Token)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendGetRawAsync("/api/v1/reports/assessment-summary", fx.Coord1Token)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendGetRawAsync("/api/v1/reports/student-assessments", fx.Coord1Token)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendGetRawAsync("/api/v1/reports/school-comparison", fx.Coord1Token)).StatusCode);

        // 5. Teacher: ONLY own Approved+IsReleased observations & released corrective actions
        var tObs = await SendGetAsync<TeacherObservationReportDto>("/api/v1/reports/teacher-observations", fx.Teacher1Token);
        Assert.True(tObs.Summary.IsTeacherSelfView);
        Assert.Equal(1, tObs.Summary.TotalObservationsCount); // ONLY instT2 (instT3 unreleased, instT4 belongs to Teacher2, instT1 UnderReview)
        Assert.Equal(1, tObs.Summary.ReleasedCount);
        Assert.Equal(0, tObs.Summary.AwaitingReleaseCount);
        Assert.Null(tObs.Summary.AverageApprovedScore); // instT2 is All-N/A; instT3 (70%) must NOT leak!

        var tCa = await SendGetAsync<CorrectiveActionReportDto>("/api/v1/reports/corrective-actions", fx.Teacher1Token);
        Assert.DoesNotContain(tCa.Rows.Items, r => r.Title == "Hidden Until Released Action");

        Assert.Equal(HttpStatusCode.Forbidden, (await SendGetRawAsync($"/api/v1/reports/teacher-observations?teacherId={fx.Teacher2Id}", fx.Teacher1Token)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendGetRawAsync("/api/v1/reports/assessment-summary", fx.Teacher1Token)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendGetRawAsync("/api/v1/reports/coordinator-workload", fx.Teacher1Token)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendGetRawAsync("/api/v1/reports/student-assessments", fx.Teacher1Token)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendGetRawAsync("/api/v1/reports/school-comparison", fx.Teacher1Token)).StatusCode);

        // 6. PlatformAdmin: NO support context -> 403; WITH support context -> scoped access
        var defaultAdminToken = await GetTokenAsync("admin@eduscope.app", "Admin@123!");
        Assert.Equal(HttpStatusCode.Forbidden, (await SendGetRawAsync("/api/v1/reports/assessment-summary", defaultAdminToken)).StatusCode);
        var defaultAdminMeta = await SendGetAsync<ReportFilterMetadataDto>("/api/v1/reports/metadata", defaultAdminToken);
        Assert.True(defaultAdminMeta.RequiresSupportContext);

        var supportRpt = await SendGetAsync<SchoolAssessmentSummaryReportDto>("/api/v1/reports/assessment-summary", fx.SupportPlatformAdminToken);
        Assert.All(supportRpt.Rows.Items, r => Assert.Equal(fx.BranchA1Id, r.BranchId));

        // 7. ManagementViewer: unscoped -> 403; School A scoped -> sees School A only
        Assert.Equal(HttpStatusCode.Forbidden, (await SendGetRawAsync("/api/v1/reports/school-comparison", fx.ViewerRestrictedToken)).StatusCode);
        var viewerCmp = await SendGetAsync<SchoolComparisonReportDto>("/api/v1/reports/school-comparison", fx.ViewerSchoolAToken);
        Assert.Single(viewerCmp.Schools);
        Assert.Equal(fx.SchoolAId, viewerCmp.Schools[0].SchoolId);

        // 8. SchoolAdmin: read-only operational reports, denied School Comparison
        var saRpt = await SendGetAsync<SchoolAssessmentSummaryReportDto>("/api/v1/reports/assessment-summary", fx.SchoolAdminA1Token);
        Assert.True(saRpt.Context.IsReadOnly);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendGetRawAsync("/api/v1/reports/school-comparison", fx.SchoolAdminA1Token)).StatusCode);
    }

    [Fact]
    public async Task DateValidation_InvalidSession_AndFilteredPaginationConsistency()
    {
        var fx = await SeedReportingFixtureAsync();

        // Inverted dates -> 400 Bad Request
        Assert.Equal(HttpStatusCode.BadRequest, (await SendGetRawAsync("/api/v1/reports/assessment-summary?dateFrom=2026-12-10&dateTo=2026-12-01", fx.PrincipalAToken)).StatusCode);

        // Non-existent academic session -> 400 Bad Request
        Assert.Equal(HttpStatusCode.BadRequest, (await SendGetRawAsync($"/api/v1/reports/assessment-summary?academicSessionId={Guid.NewGuid()}", fx.PrincipalAToken)).StatusCode);

        // Cross-tenant academic session -> 403 Forbidden
        Assert.Equal(HttpStatusCode.Forbidden, (await SendGetRawAsync($"/api/v1/reports/assessment-summary?academicSessionId={fx.SessionC1Id}", fx.PrincipalAToken)).StatusCode);

        // Filtered KPI reconciliation + Pagination consistency (filter to Status=Approved, pageSize=2)
        var page1 = await SendGetAsync<SchoolAssessmentSummaryReportDto>("/api/v1/reports/assessment-summary?status=approved&pageNumber=1&pageSize=2&sortBy=date&sortDir=desc", fx.PrincipalAToken);
        var page2 = await SendGetAsync<SchoolAssessmentSummaryReportDto>("/api/v1/reports/assessment-summary?status=approved&pageNumber=2&pageSize=2&sortBy=date&sortDir=desc", fx.PrincipalAToken);
        var page3 = await SendGetAsync<SchoolAssessmentSummaryReportDto>("/api/v1/reports/assessment-summary?status=approved&pageNumber=3&pageSize=2&sortBy=date&sortDir=desc", fx.PrincipalAToken);

        Assert.Equal(5, page1.Summary.AssessmentCount);
        Assert.Equal(5, page1.Summary.ApprovedCount);
        Assert.Equal(5, page1.Rows.TotalCount);
        Assert.Equal(2, page1.Rows.Items.Count);
        Assert.Equal(2, page2.Rows.Items.Count);
        Assert.Single(page3.Rows.Items);

        var allPagedIds = page1.Rows.Items.Concat(page2.Rows.Items).Concat(page3.Rows.Items)
            .Select(r => r.AssessmentInstanceId)
            .Distinct()
            .ToList();
        Assert.Equal(5, allPagedIds.Count);
    }

    [Fact]
    public async Task ScaleBenchmark_MultiSchoolLargeDataset_AggregatesAccuratelyWithinBudget()
    {
        string tag = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
        Guid tenantId;
        var schoolIds = new List<Guid>();
        var branchIds = new List<Guid>();

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();

            var tenant = new Tenant { Name = $"Scale Org {tag}", Code = $"SCALE_{tag}", Status = TenantStatus.Active, TimeZoneId = "Pakistan Standard Time" };
            db.Tenants.Add(tenant);
            await db.SaveChangesAsync();
            tenantId = tenant.Id;

            for (int s = 0; s < 3; s++)
            {
                var school = new School { TenantId = tenantId, Name = $"Scale School {s + 1}", Code = $"SS{s}_{tag}" };
                db.Schools.Add(school);
                await db.SaveChangesAsync();
                schoolIds.Add(school.Id);

                for (int b = 0; b < 2; b++)
                {
                    var branch = new Branch { TenantId = tenantId, SchoolId = school.Id, Name = $"Campus {s + 1}-{b + 1}", Code = $"SB{s}{b}_{tag}", TimeZoneId = "Pakistan Standard Time" };
                    db.Branches.Add(branch);
                    await db.SaveChangesAsync();
                    branchIds.Add(branch.Id);
                }
            }

            var tpl = new AssessmentTemplate { TenantId = tenantId, SchoolId = schoolIds[0], Code = $"SC_{tag}", Name = "Scale Rubric", TargetType = AssessmentTargetType.Student };
            db.AssessmentTemplates.Add(tpl);
            await db.SaveChangesAsync();

            var ver = new TemplateVersion { TenantId = tenantId, TemplateId = tpl.Id, VersionNumber = 1, Status = TemplateStatus.Published, PublishedAtUtc = DateTime.UtcNow };
            db.TemplateVersions.Add(ver);
            await db.SaveChangesAsync();

            var localToday = SchoolDateTimeHelper.GetLocalToday("Pakistan Standard Time");
            var evalId = Guid.NewGuid();
            var occs = new List<TaskOccurrence>(1500);

            for (int i = 0; i < 1500; i++)
            {
                int bIdx = i % branchIds.Count;
                int sIdx = bIdx / 2;
                occs.Add(new TaskOccurrence
                {
                    TenantId = tenantId,
                    SchoolId = schoolIds[sIdx],
                    BranchId = branchIds[bIdx],
                    TemplateVersionId = ver.Id,
                    AssigneeUserId = evalId,
                    AssigneeName = "Scale Coordinator",
                    Title = $"Scale Task {i}",
                    TargetName = $"Class {i}",
                    TargetType = AssessmentTargetType.Student,
                    ScheduledDate = localToday.AddDays(-(i % 20)),
                    DueDate = localToday.AddDays(2 - (i % 5)),
                    Status = i % 3 == 0 ? TaskOccurrenceStatus.Approved : TaskOccurrenceStatus.InProgress,
                    IdempotencyKey = $"SCALE_OCC_{tag}_{i}"
                });
            }
            db.TaskOccurrences.AddRange(occs);
            await db.SaveChangesAsync();

            var insts = new List<AssessmentInstance>(3000);
            for (int i = 0; i < occs.Count; i++)
            {
                var o = occs[i];
                for (int j = 0; j < 2; j++)
                {
                    bool isApp = i % 3 == 0;
                    insts.Add(new AssessmentInstance
                    {
                        TenantId = tenantId,
                        SchoolId = o.SchoolId,
                        BranchId = o.BranchId,
                        TaskOccurrenceId = o.Id,
                        TemplateVersionId = ver.Id,
                        TargetId = Guid.NewGuid(),
                        TargetType = AssessmentTargetType.Student,
                        TargetDisplayName = $"Student {i}-{j}",
                        EvaluatorUserId = evalId,
                        Status = isApp ? AssessmentStatus.Approved : AssessmentStatus.Draft,
                        NormalizedPercentage = isApp ? 80.00m : null,
                        ApprovedAtUtc = isApp ? DateTime.UtcNow : null
                    });
                }
            }
            db.AssessmentInstances.AddRange(insts);
            await db.SaveChangesAsync();
        }

        var (_, ownerToken) = await CreateTestUserAsync($"scale.owner.{tag}@test.pk", "Scale Owner", tenantId, schoolIds[0], branchIds[0], false, false, null, null, true, SystemRole.Owner);

        // Warm-up metadata once, then measure report latencies
        _ = await SendGetAsync<ReportFilterMetadataDto>("/api/v1/reports/metadata", ownerToken);

        var sw = Stopwatch.StartNew();
        var cmp = await SendGetAsync<SchoolComparisonReportDto>("/api/v1/reports/school-comparison", ownerToken);
        sw.Stop();
        var cmpMs = sw.ElapsedMilliseconds;

        sw.Restart();
        var sum = await SendGetAsync<SchoolAssessmentSummaryReportDto>("/api/v1/reports/assessment-summary?pageSize=25", ownerToken);
        sw.Stop();
        var sumMs = sw.ElapsedMilliseconds;

        _output.WriteLine($"[ScaleBenchmark] 1,500 TaskOccurrences / 3,000 AssessmentInstances -> school-comparison: {cmpMs}ms, assessment-summary: {sumMs}ms");

        Assert.Equal(3, cmp.Summary.TotalSchoolsCount);
        Assert.Equal(1500, cmp.Summary.TotalScheduledTasksCount);
        Assert.Equal(3000, cmp.Summary.TotalAssessmentsCount);
        Assert.Equal(1000, cmp.Summary.TotalApprovedCount);
        Assert.Equal(80.00m, cmp.Summary.OverallAverageApprovedScore);

        Assert.Equal(3000, sum.Summary.AssessmentCount);
        Assert.Equal(25, sum.Rows.Items.Count);
        Assert.True(cmpMs < 5000 && sumMs < 5000, $"Expected fast SQL aggregation under 5000ms, got cmp={cmpMs}ms sum={sumMs}ms");
    }
}
