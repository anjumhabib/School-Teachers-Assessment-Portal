using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using EduScope.Application.Common.Helpers;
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
using Xunit.Abstractions;

namespace EduScope.IntegrationTests;

[Collection(EduScopeTestCollection.Name)]
public class Phase73DashboardAnalyticsIntegrationTests : IClassFixture<EduScopeApiTestFactory>
{
    private readonly EduScopeApiTestFactory _factory;
    private readonly HttpClient _client;
    private readonly ITestOutputHelper _output;

    public Phase73DashboardAnalyticsIntegrationTests(EduScopeApiTestFactory factory, ITestOutputHelper output)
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

    private async Task<(T Data, HttpResponseMessage Raw)> SendGetWithResponseAsync<T>(string url, string token)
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
        return (body!.Data!, resp);
    }

    private async Task<T> SendGetAsync<T>(string url, string token)
        => (await SendGetWithResponseAsync<T>(url, token)).Data;

    private async Task<HttpResponseMessage> SendGetRawAsync(string url, string? token)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        if (!string.IsNullOrEmpty(token))
        {
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }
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
                IsActive = true
            };
            db.DomainUsers.Add(domainUser);
            if (tenantId.HasValue && tenantId.Value != Guid.Empty && roles.Length > 0)
            {
                db.UserTenantMemberships.Add(new UserTenantMembership
                {
                    UserId = domainUser.Id,
                    TenantId = tenantId.Value,
                    PrimaryRole = roles[0],
                    IsActive = true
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

    private sealed class P73Fixture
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
        public Guid TemplateTeacherVerId { get; init; }
        public Guid TemplateStudentVerId { get; init; }

        public string Owner1Token { get; init; } = string.Empty;
        public string PrincipalAToken { get; init; } = string.Empty;
        public string AcademicHeadAToken { get; init; } = string.Empty;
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
        public string OtherOwnerToken { get; init; } = string.Empty;

        public Guid ReleasedObsId { get; init; }
        public Guid UnreleasedObsId { get; init; }
        public Guid DraftToMutateInstanceId { get; init; }
        public Guid DraftToMutateOccurrenceId { get; init; }
        public Guid TeacherFormDraftId { get; init; }
        public Guid ReopenedCaId { get; init; }
    }

    private async Task<P73Fixture> SeedFixtureAsync()
    {
        string tag = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
        Guid t1Id, t2Id, sAId, sBId, sCId, bA1Id, bA2Id, bB1Id, bC1Id;
        Guid sesA1Id, sesC1Id, g8Id, sec8AId, engId, mathId;
        List<Guid> studentIds = new();

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();

            var t1 = new Tenant { Name = $"P73 Org1 {tag}", Code = $"P73O1_{tag}", Status = TenantStatus.Active, TimeZoneId = "Pakistan Standard Time" };
            var t2 = new Tenant { Name = $"P73 Org2 {tag}", Code = $"P73O2_{tag}", Status = TenantStatus.Active, TimeZoneId = "Pakistan Standard Time" };
            db.Tenants.AddRange(t1, t2);
            await db.SaveChangesAsync();

            var sA = new School { TenantId = t1.Id, Name = $"P73 Alpha {tag}", Code = $"P73SA_{tag}" };
            var sB = new School { TenantId = t1.Id, Name = $"P73 Beta {tag}", Code = $"P73SB_{tag}" };
            var sC = new School { TenantId = t2.Id, Name = $"P73 Gamma {tag}", Code = $"P73SC_{tag}" };
            db.Schools.AddRange(sA, sB, sC);
            await db.SaveChangesAsync();

            var bA1 = new Branch { TenantId = t1.Id, SchoolId = sA.Id, Name = "Alpha Main", Code = $"P73BA1_{tag}", TimeZoneId = "Pakistan Standard Time" };
            var bA2 = new Branch { TenantId = t1.Id, SchoolId = sA.Id, Name = "Alpha South", Code = $"P73BA2_{tag}", TimeZoneId = "Pakistan Standard Time" };
            var bB1 = new Branch { TenantId = t1.Id, SchoolId = sB.Id, Name = "Beta Main", Code = $"P73BB1_{tag}", TimeZoneId = "Pakistan Standard Time" };
            var bC1 = new Branch { TenantId = t2.Id, SchoolId = sC.Id, Name = "Gamma Main", Code = $"P73BC1_{tag}", TimeZoneId = "Pakistan Standard Time" };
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

            for (int i = 1; i <= 40; i++)
            {
                var st = new Student
                {
                    TenantId = t1.Id,
                    SchoolId = sA.Id,
                    BranchId = bA1.Id,
                    FullName = $"Student {i:00} {tag}",
                    RollNumber = $"R{tag}-{i:00}"
                };
                db.Students.Add(st);
                studentIds.Add(st.Id);
            }
            await db.SaveChangesAsync();

            t1Id = t1.Id; t2Id = t2.Id;
            sAId = sA.Id; sBId = sB.Id; sCId = sC.Id;
            bA1Id = bA1.Id; bA2Id = bA2.Id; bB1Id = bB1.Id; bC1Id = bC1.Id;
            sesA1Id = sesA1.Id; sesC1Id = sesC1.Id;
            g8Id = g8.Id; sec8AId = sec8A.Id;
            engId = eng.Id; mathId = math.Id;
        }

        var (_, owner1Token) = await CreateTestUserAsync($"p73.owner1.{tag}@test.pk", "Owner One", t1Id, sAId, bA1Id, false, false, null, null, SystemRole.Owner);
        var (prinId, principalAToken) = await CreateTestUserAsync($"p73.prinA.{tag}@test.pk", "Principal Alpha", t1Id, sAId, bA1Id, false, true, null, null, SystemRole.Principal);
        var (_, acadHeadAToken) = await CreateTestUserAsync($"p73.acadA.{tag}@test.pk", "Academic Head", t1Id, sAId, bA1Id, false, true, null, null, SystemRole.AcademicHead);
        var (_, seniorA1Token) = await CreateTestUserAsync($"p73.seniorA1.{tag}@test.pk", "Senior Coord A1", t1Id, sAId, bA1Id, false, true, null, null, SystemRole.SeniorCoordinator);
        var (_, hodEngA1Token) = await CreateTestUserAsync($"p73.hodEng.{tag}@test.pk", "HOD English", t1Id, sAId, bA1Id, false, true, null, "English", SystemRole.HOD);
        var (coord1Id, coord1Token) = await CreateTestUserAsync($"p73.coord1.{tag}@test.pk", "Coord One", t1Id, sAId, bA1Id, false, true, null, null, SystemRole.Coordinator);
        var (coord2Id, coord2Token) = await CreateTestUserAsync($"p73.coord2.{tag}@test.pk", "Coord Two", t1Id, sAId, bA2Id, false, true, null, null, SystemRole.Coordinator);
        var (teacher1Id, teacher1Token) = await CreateTestUserAsync($"p73.teacher1.{tag}@test.pk", "Teacher One", t1Id, sAId, bA1Id, false, true, null, null, SystemRole.Teacher);
        var (teacher2Id, teacher2Token) = await CreateTestUserAsync($"p73.teacher2.{tag}@test.pk", "Teacher Two", t1Id, sAId, bA1Id, false, true, null, null, SystemRole.Teacher);
        var (_, schoolAdminA1Token) = await CreateTestUserAsync($"p73.saA1.{tag}@test.pk", "SchoolAdmin A1", t1Id, sAId, bA1Id, false, true, null, null, SystemRole.SchoolAdmin);
        var (_, viewerRestrictedToken) = await CreateTestUserAsync($"p73.viewer0.{tag}@test.pk", "Viewer Unscoped", t1Id, null, null, false, false, null, null, SystemRole.ManagementViewer);
        var (_, viewerSchoolAToken) = await CreateTestUserAsync($"p73.viewerA.{tag}@test.pk", "Viewer SchoolA", t1Id, sAId, null, false, false, null, null, SystemRole.ManagementViewer);
        var (_, supportAdminToken) = await CreateTestUserAsync($"p73.pa.{tag}@test.pk", "Support PA", t1Id, sAId, bA1Id, true, false, null, null, SystemRole.PlatformAdmin);
        var (_, otherOwnerToken) = await CreateTestUserAsync($"p73.owner2.{tag}@test.pk", "Owner Two", t2Id, sCId, bC1Id, false, false, null, null, SystemRole.Owner);

        Guid tVerTeacherId, tVerStudentId, releasedObsId, unreleasedObsId, draftMutId, draftMutOccId, tfDraftId, reopenedCaId;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var localToday = SchoolDateTimeHelper.GetLocalToday("Pakistan Standard Time");
            var monthCurr = new DateTime(localToday.Year, localToday.Month, Math.Min(10, localToday.Day));
            var monthPrev = new DateTime(localToday.Year, localToday.Month, 1).AddMonths(-1).AddDays(4);

            var tplT = new AssessmentTemplate { TenantId = t1Id, SchoolId = sAId, BranchId = bA1Id, Code = $"PT_{tag}", Name = "Teacher Obs Rubric", TargetType = AssessmentTargetType.Teacher, TemplateType = TemplateType.Assessment, IsActive = true };
            var tplS = new AssessmentTemplate { TenantId = t1Id, SchoolId = sAId, BranchId = bA1Id, Code = $"PS_{tag}", Name = "Student Notebook Rubric", TargetType = AssessmentTargetType.Student, TemplateType = TemplateType.Assessment, IsActive = true };
            var tplF = new AssessmentTemplate { TenantId = t1Id, SchoolId = sAId, BranchId = bA1Id, Code = $"PF_{tag}", Name = "Weekly Syllabus Form", TargetType = AssessmentTargetType.Teacher, TemplateType = TemplateType.TeacherForm, IsActive = true };
            db.AssessmentTemplates.AddRange(tplT, tplS, tplF);

            var verT = new TemplateVersion { TenantId = t1Id, Template = tplT, VersionNumber = 1, Status = TemplateStatus.Published, PublishedAtUtc = DateTime.UtcNow };
            var verS = new TemplateVersion { TenantId = t1Id, Template = tplS, VersionNumber = 1, Status = TemplateStatus.Published, PublishedAtUtc = DateTime.UtcNow };
            var verF = new TemplateVersion { TenantId = t1Id, Template = tplF, VersionNumber = 1, Status = TemplateStatus.Published, PublishedAtUtc = DateTime.UtcNow };
            db.TemplateVersions.AddRange(verT, verS, verF);

            var critT = new TemplateCriterion { TenantId = t1Id, TemplateVersion = verT, Code = "C1", Title = "Instruction", ResponseType = CriterionResponseType.Rating1To5, ScoringMode = CriterionScoringMode.Direct, MaxScore = 5, Weight = 100, IsRequired = true };
            db.TemplateCriteria.Add(critT);

            // 1. Released observation for Teacher 1 (scored 80%) + Unreleased observation for Teacher 1 (scored 41%)
            var occRel = new TaskOccurrence { TenantId = t1Id, SchoolId = sAId, BranchId = bA1Id, AcademicSessionId = sesA1Id, TemplateVersion = verT, IdempotencyKey = $"P73-REL-{tag}", Title = "English Obs Released", TargetType = AssessmentTargetType.Teacher, TargetId = teacher1Id, TargetName = "Teacher One", GradeClassId = g8Id, GradeName = "Grade 8", SubjectId = engId, SubjectName = "English", AssigneeUserId = coord1Id, AssigneeName = "Coord One", ScheduledDate = monthPrev, DueDate = monthPrev.AddDays(2), Status = TaskOccurrenceStatus.Approved, CreatedAtUtc = DateTime.UtcNow.AddDays(-20) };
            var occUnrel = new TaskOccurrence { TenantId = t1Id, SchoolId = sAId, BranchId = bA1Id, AcademicSessionId = sesA1Id, TemplateVersion = verT, IdempotencyKey = $"P73-UNREL-{tag}", Title = "English Obs Unreleased", TargetType = AssessmentTargetType.Teacher, TargetId = teacher1Id, TargetName = "Teacher One", GradeClassId = g8Id, GradeName = "Grade 8", SubjectId = engId, SubjectName = "English", AssigneeUserId = coord1Id, AssigneeName = "Coord One", ScheduledDate = monthCurr, DueDate = monthCurr.AddDays(2), Status = TaskOccurrenceStatus.Approved, CreatedAtUtc = DateTime.UtcNow.AddDays(-3) };
            // Draft due yesterday (overdue!) for freshness test
            var occMut = new TaskOccurrence { TenantId = t1Id, SchoolId = sAId, BranchId = bA1Id, AcademicSessionId = sesA1Id, TemplateVersion = verT, IdempotencyKey = $"P73-MUT-{tag}", Title = "English Obs Pending Mutation", TargetType = AssessmentTargetType.Teacher, TargetId = teacher2Id, TargetName = "Teacher Two", GradeClassId = g8Id, GradeName = "Grade 8", SubjectId = engId, SubjectName = "English", AssigneeUserId = coord1Id, AssigneeName = "Coord One", ScheduledDate = monthCurr, DueDate = localToday.AddDays(-1), Status = TaskOccurrenceStatus.Scheduled, CreatedAtUtc = DateTime.UtcNow.AddDays(-2) };

            // 2. 40-Student Batch TaskOccurrence (1 occurrence, 40 AssessmentInstances!)
            var occBatch = new TaskOccurrence { TenantId = t1Id, SchoolId = sAId, BranchId = bA1Id, AcademicSessionId = sesA1Id, TemplateVersion = verS, IdempotencyKey = $"P73-BATCH40-{tag}", Title = "Grade 8-A English Batch", TargetType = AssessmentTargetType.Student, TargetId = g8Id, TargetName = "Grade 8-A", GradeClassId = g8Id, ClassSectionId = sec8AId, GradeName = "Grade 8", SubjectId = engId, SubjectName = "English", AssigneeUserId = coord1Id, AssigneeName = "Coord One", ScheduledDate = monthCurr, DueDate = localToday.AddDays(3), Status = TaskOccurrenceStatus.InProgress, CreatedAtUtc = DateTime.UtcNow.AddDays(-1) };

            // 3. School B historical NULL-session record + Alpha2 Math record + Foreign Tenant C record
            var occB = new TaskOccurrence { TenantId = t1Id, SchoolId = sBId, BranchId = bB1Id, AcademicSessionId = null, TemplateVersion = verT, IdempotencyKey = $"P73-SB-{tag}", Title = "Beta Historical Obs", TargetType = AssessmentTargetType.Teacher, TargetId = teacher2Id, TargetName = "Teacher Two", GradeName = "Grade 8", SubjectName = "Mathematics", AssigneeUserId = coord2Id, AssigneeName = "Coord Two", ScheduledDate = monthPrev, DueDate = monthPrev.AddDays(2), Status = TaskOccurrenceStatus.Approved, CreatedAtUtc = DateTime.UtcNow.AddDays(-15) };
            var occA2Math = new TaskOccurrence { TenantId = t1Id, SchoolId = sAId, BranchId = bA2Id, AcademicSessionId = null, TemplateVersion = verT, IdempotencyKey = $"P73-A2M-{tag}", Title = "Alpha2 Math Obs", TargetType = AssessmentTargetType.Teacher, TargetId = teacher2Id, TargetName = "Teacher Two", GradeName = "Grade 8", SubjectName = "Mathematics", AssigneeUserId = coord2Id, AssigneeName = "Coord Two", ScheduledDate = monthPrev, DueDate = monthPrev.AddDays(2), Status = TaskOccurrenceStatus.Submitted, CreatedAtUtc = DateTime.UtcNow.AddDays(-10) };
            var occC = new TaskOccurrence { TenantId = t2Id, SchoolId = sCId, BranchId = bC1Id, AcademicSessionId = sesC1Id, TemplateVersion = verT, IdempotencyKey = $"P73-SC-{tag}", Title = "Gamma Foreign Obs", TargetType = AssessmentTargetType.Teacher, TargetId = teacher2Id, TargetName = "Foreign Teacher", GradeName = "Grade 8", SubjectName = "English", AssigneeUserId = coord2Id, AssigneeName = "Foreign Coord", ScheduledDate = monthCurr, DueDate = monthCurr.AddDays(2), Status = TaskOccurrenceStatus.Approved, CreatedAtUtc = DateTime.UtcNow.AddDays(-1) };

            db.TaskOccurrences.AddRange(occRel, occUnrel, occMut, occBatch, occB, occA2Math, occC);

            var instRel = new AssessmentInstance { TenantId = t1Id, SchoolId = sAId, BranchId = bA1Id, AcademicSessionId = sesA1Id, TaskOccurrence = occRel, TemplateVersion = verT, TargetType = AssessmentTargetType.Teacher, TargetId = teacher1Id, TargetDisplayName = "Teacher One", SubjectId = engId, EvaluatorUserId = coord1Id, Status = AssessmentStatus.Approved, NormalizedPercentage = 80m, IsReleased = true, ReleasedAtUtc = DateTime.UtcNow.AddDays(-18), SubmittedAtUtc = DateTime.UtcNow.AddDays(-19), ApprovedAtUtc = DateTime.UtcNow.AddDays(-18) };
            var instUnrel = new AssessmentInstance { TenantId = t1Id, SchoolId = sAId, BranchId = bA1Id, AcademicSessionId = sesA1Id, TaskOccurrence = occUnrel, TemplateVersion = verT, TargetType = AssessmentTargetType.Teacher, TargetId = teacher1Id, TargetDisplayName = "Teacher One", SubjectId = engId, EvaluatorUserId = coord1Id, Status = AssessmentStatus.Approved, NormalizedPercentage = 41m, IsReleased = false, SubmittedAtUtc = DateTime.UtcNow.AddDays(-2), ApprovedAtUtc = DateTime.UtcNow.AddDays(-1) };
            var instMut = new AssessmentInstance { TenantId = t1Id, SchoolId = sAId, BranchId = bA1Id, AcademicSessionId = sesA1Id, TaskOccurrence = occMut, TemplateVersion = verT, TargetType = AssessmentTargetType.Teacher, TargetId = teacher2Id, TargetDisplayName = "Teacher Two", SubjectId = engId, EvaluatorUserId = coord1Id, Status = AssessmentStatus.Draft };
            var instB = new AssessmentInstance { TenantId = t1Id, SchoolId = sBId, BranchId = bB1Id, AcademicSessionId = null, TaskOccurrence = occB, TemplateVersion = verT, TargetType = AssessmentTargetType.Teacher, TargetId = teacher2Id, TargetDisplayName = "Teacher Two", EvaluatorUserId = coord2Id, Status = AssessmentStatus.Approved, NormalizedPercentage = 60m, IsReleased = true, ApprovedAtUtc = DateTime.UtcNow.AddDays(-14) };
            var instA2Math = new AssessmentInstance { TenantId = t1Id, SchoolId = sAId, BranchId = bA2Id, AcademicSessionId = null, TaskOccurrence = occA2Math, TemplateVersion = verT, TargetType = AssessmentTargetType.Teacher, TargetId = teacher2Id, TargetDisplayName = "Teacher Two", EvaluatorUserId = coord2Id, Status = AssessmentStatus.Submitted, SubmittedAtUtc = DateTime.UtcNow.AddDays(-9) };
            var instC = new AssessmentInstance { TenantId = t2Id, SchoolId = sCId, BranchId = bC1Id, AcademicSessionId = sesC1Id, TaskOccurrence = occC, TemplateVersion = verT, TargetType = AssessmentTargetType.Teacher, TargetId = teacher2Id, TargetDisplayName = "Foreign Teacher", EvaluatorUserId = coord2Id, Status = AssessmentStatus.Approved, NormalizedPercentage = 99m, IsReleased = true, ApprovedAtUtc = DateTime.UtcNow };

            db.AssessmentInstances.AddRange(instRel, instUnrel, instMut, instB, instA2Math, instC);

            // Historical approval event in current month even though occRel was scheduled in previous month!
            db.AssessmentApprovalHistories.Add(new AssessmentApprovalHistory
            {
                TenantId = t1Id,
                AssessmentInstance = instRel,
                ApprovalTier = 1,
                ReviewerUserId = prinId,
                ReviewerName = "Principal Alpha",
                ReviewerRole = "Principal",
                Decision = ApprovalDecision.Approved,
                PreviousStatus = AssessmentStatus.Submitted,
                NextStatus = AssessmentStatus.Approved,
                DecidedAtUtc = DateTime.UtcNow.AddHours(-2)
            });

            // 40 student instances in 1 batch:
            // 1..10 Approved (0% for #1, null All-N/A for #2, 90% for #3..10)
            // 11..15 UnderReview (Tier 2 - NOT Approved!)
            // 16..20 Submitted
            // 21..25 Returned
            // 26..30 Draft InProgress (EvaluatorRemarks set)
            // 31..40 Draft NotStarted
            for (int i = 0; i < 40; i++)
            {
                int n = i + 1;
                var st = n switch
                {
                    <= 10 => AssessmentStatus.Approved,
                    <= 15 => AssessmentStatus.UnderReview,
                    <= 20 => AssessmentStatus.Submitted,
                    <= 25 => AssessmentStatus.Returned,
                    _ => AssessmentStatus.Draft
                };
                decimal? pct = n == 1 ? 0m : (n == 2 ? null : (n <= 10 ? 90m : null));
                db.AssessmentInstances.Add(new AssessmentInstance
                {
                    TenantId = t1Id,
                    SchoolId = sAId,
                    BranchId = bA1Id,
                    AcademicSessionId = sesA1Id,
                    TaskOccurrence = occBatch,
                    TemplateVersion = verS,
                    TargetType = AssessmentTargetType.Student,
                    TargetId = studentIds[i],
                    TargetDisplayName = $"Student {n:00} {tag}",
                    ClassSectionId = sec8AId,
                    SubjectId = engId,
                    EvaluatorUserId = coord1Id,
                    Status = st,
                    RequiredApprovalTiers = st == AssessmentStatus.UnderReview ? 2 : 1,
                    CurrentApprovalTier = st == AssessmentStatus.UnderReview ? 2 : 1,
                    NormalizedPercentage = pct,
                    EvaluatorRemarks = (n >= 26 && n <= 30) ? "Partial work saved" : string.Empty,
                    ApprovedAtUtc = st == AssessmentStatus.Approved ? DateTime.UtcNow.AddDays(-1) : null
                });
            }

            // Corrective actions:
            // 1. Assigned to Teacher 1 linked to UNRELEASED obs (must stay hidden from Teacher 1!)
            // 2. Assigned to Teacher 1 linked to RELEASED obs (Overdue Open)
            // 3. Reopened action (status ReturnedForWork, ClosedAtUtc was earlier -> must NOT count as closed!)
            var caHidden = new CorrectiveAction { TenantId = t1Id, SchoolId = sAId, BranchId = bA1Id, AssessmentInstance = instUnrel, Title = "Hidden Unreleased Obs Action", AssignedToUserId = teacher1Id, AssignedToName = "Teacher One", CreatedByUserId = prinId, CreatedByName = "Principal Alpha", Priority = ActionPriority.High, Status = ActionStatus.Open, DueDate = localToday.AddDays(-2) };
            var caVisible = new CorrectiveAction { TenantId = t1Id, SchoolId = sAId, BranchId = bA1Id, AssessmentInstance = instRel, Title = "Visible Released Obs Action", AssignedToUserId = teacher1Id, AssignedToName = "Teacher One", CreatedByUserId = prinId, CreatedByName = "Principal Alpha", Priority = ActionPriority.Critical, Status = ActionStatus.Open, DueDate = localToday.AddDays(-1) };
            var caReopened = new CorrectiveAction { TenantId = t1Id, SchoolId = sAId, BranchId = bA1Id, AssessmentInstance = instRel, Title = "Reopened Action", AssignedToUserId = coord1Id, AssignedToName = "Coord One", CreatedByUserId = prinId, CreatedByName = "Principal Alpha", Priority = ActionPriority.Medium, Status = ActionStatus.ReturnedForWork, DueDate = localToday.AddDays(3), LastReturnReason = "More evidence needed" };
            var caClosed = new CorrectiveAction { TenantId = t1Id, SchoolId = sAId, BranchId = bA1Id, Title = "Verified Closed Action", AssignedToUserId = coord1Id, AssignedToName = "Coord One", CreatedByUserId = prinId, CreatedByName = "Principal Alpha", Priority = ActionPriority.Low, Status = ActionStatus.Closed, DueDate = localToday.AddDays(2), ClosedAtUtc = DateTime.UtcNow };
            db.CorrectiveActions.AddRange(caHidden, caVisible, caReopened, caClosed);

            // TeacherForm (Draft overdue for Teacher 1 + Submitted for Teacher 2)
            var tf1 = new TeacherForm { TenantId = t1Id, SchoolId = sAId, BranchId = bA1Id, TemplateId = tplF.Id, TemplateVersionId = verF.Id, TeacherUserId = teacher1Id, TeacherName = "Teacher One", AcademicSessionId = sesA1Id, ClassSectionId = sec8AId, SubjectId = engId, GradeName = "Grade 8-A", SubjectName = "English", Title = "Weekly Form T1", FormDate = monthCurr, DueDate = localToday.AddDays(-1), Status = "Draft" };
            var tf2 = new TeacherForm { TenantId = t1Id, SchoolId = sAId, BranchId = bA1Id, TemplateId = tplF.Id, TemplateVersionId = verF.Id, TeacherUserId = teacher2Id, TeacherName = "Teacher Two", AcademicSessionId = sesA1Id, ClassSectionId = sec8AId, SubjectId = mathId, GradeName = "Grade 8-A", SubjectName = "Mathematics", Title = "Weekly Form T2", FormDate = monthCurr, DueDate = localToday.AddDays(2), Status = "Submitted", SubmittedAtUtc = DateTime.UtcNow };
            db.TeacherForms.AddRange(tf1, tf2);

            await db.SaveChangesAsync();

            tVerTeacherId = verT.Id;
            tVerStudentId = verS.Id;
            releasedObsId = instRel.Id;
            unreleasedObsId = instUnrel.Id;
            draftMutId = instMut.Id;
            draftMutOccId = occMut.Id;
            tfDraftId = tf1.Id;
            reopenedCaId = caReopened.Id;
        }

        return new P73Fixture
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
            TemplateTeacherVerId = tVerTeacherId,
            TemplateStudentVerId = tVerStudentId,
            Owner1Token = owner1Token,
            PrincipalAToken = principalAToken,
            AcademicHeadAToken = acadHeadAToken,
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
            OtherOwnerToken = otherOwnerToken,
            ReleasedObsId = releasedObsId,
            UnreleasedObsId = unreleasedObsId,
            DraftToMutateInstanceId = draftMutId,
            DraftToMutateOccurrenceId = draftMutOccId,
            TeacherFormDraftId = tfDraftId,
            ReopenedCaId = reopenedCaId
        };
    }

    [Fact]
    public async Task RoleDashboards_SecurityIsolation_And_TeacherConfidentiality()
    {
        var fx = await SeedFixtureAsync();

        // 1. Unauthenticated -> 401
        var unauth = await SendGetRawAsync("/api/v1/dashboard/analytics", null);
        Assert.Equal(HttpStatusCode.Unauthorized, unauth.StatusCode);

        // 2. Owner sees 2 authorized schools only (never foreign Tenant 2 School C), and Cache-Control: private, no-store
        var (ownerDto, ownerResp) = await SendGetWithResponseAsync<DashboardAnalyticsDto>("/api/v1/dashboard/analytics", fx.Owner1Token);
        Assert.Equal("Owner", ownerDto.Context.DashboardMode);
        Assert.NotNull(ownerDto.SchoolComparison);
        Assert.Equal(2, ownerDto.SchoolComparison!.TotalSchoolsCount);
        Assert.DoesNotContain(ownerDto.SchoolComparison.Schools, s => s.SchoolId == fx.SchoolCId);
        Assert.Contains("no-store", ownerResp.Headers.CacheControl?.ToString() ?? string.Empty);

        // Owner forging foreign tenant school -> 403
        Assert.Equal(HttpStatusCode.Forbidden, (await SendGetRawAsync($"/api/v1/dashboard/analytics?schoolId={fx.SchoolCId}", fx.Owner1Token)).StatusCode);

        // 3. Principal & AcademicHead -> Principal mode, own school only, cross-tenant session -> 403
        var prinDto = await SendGetAsync<DashboardAnalyticsDto>("/api/v1/dashboard/analytics", fx.PrincipalAToken);
        Assert.Equal("Principal", prinDto.Context.DashboardMode);
        Assert.Single(prinDto.SchoolComparison!.Schools);
        Assert.Equal(fx.SchoolAId, prinDto.SchoolComparison.Schools[0].SchoolId);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendGetRawAsync($"/api/v1/dashboard/analytics?schoolId={fx.SchoolBId}", fx.PrincipalAToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendGetRawAsync($"/api/v1/dashboard/analytics?academicSessionId={fx.SessionC1Id}", fx.PrincipalAToken)).StatusCode);

        var acadDto = await SendGetAsync<DashboardAnalyticsDto>("/api/v1/dashboard/analytics", fx.AcademicHeadAToken);
        Assert.Equal("Principal", acadDto.Context.DashboardMode);

        // 4. SeniorCoordinator -> Branch A1 only, no SchoolComparison, forged Branch A2 -> 403
        var seniorDto = await SendGetAsync<DashboardAnalyticsDto>("/api/v1/dashboard/analytics", fx.SeniorCoordA1Token);
        Assert.Equal("BranchSupervisor", seniorDto.Context.DashboardMode);
        Assert.Null(seniorDto.SchoolComparison);
        Assert.Equal(43, seniorDto.AssessmentStatusDistribution!.TotalAssessmentsCount); // 1 rel + 1 unrel + 1 draft + 40 student (excludes Alpha2 Math!)
        Assert.Equal(HttpStatusCode.Forbidden, (await SendGetRawAsync($"/api/v1/dashboard/analytics?branchId={fx.BranchA2Id}", fx.SeniorCoordA1Token)).StatusCode);

        // 5. HOD scoped to English -> English only, no Math TeacherForms, forged Math SubjectId -> 403
        var hodDto = await SendGetAsync<DashboardAnalyticsDto>("/api/v1/dashboard/analytics", fx.HodEngA1Token);
        Assert.Equal("BranchSupervisor", hodDto.Context.DashboardMode);
        Assert.Equal(1, hodDto.TeacherFormsProgress!.TotalFormsCount); // Only English form, not Math form!
        Assert.Equal(HttpStatusCode.Forbidden, (await SendGetRawAsync($"/api/v1/dashboard/analytics?subjectId={fx.SubjectMathId}", fx.HodEngA1Token)).StatusCode);

        // 6. Coordinator -> own workload & own actions only, no StudentProgress/SchoolComparison/TeacherObservations, forged coordinatorId/teacherId -> 403
        var coordDto = await SendGetAsync<DashboardAnalyticsDto>("/api/v1/dashboard/analytics", fx.Coord1Token);
        Assert.Equal("Coordinator", coordDto.Context.DashboardMode);
        Assert.Null(coordDto.StudentProgress);
        Assert.Null(coordDto.SchoolComparison);
        Assert.Null(coordDto.TeacherObservations);
        Assert.Single(coordDto.CoordinatorComparison!.Items);
        Assert.Equal(fx.Coord1Id, coordDto.CoordinatorComparison.Items[0].CoordinatorUserId);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendGetRawAsync($"/api/v1/dashboard/analytics?coordinatorId={fx.Coord2Id}", fx.Coord1Token)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendGetRawAsync($"/api/v1/dashboard/analytics?teacherId={fx.Teacher1Id}", fx.Coord1Token)).StatusCode);

        // 7. Teacher -> personal dashboard ONLY: released obs (80%), ZERO unreleased obs (41% hidden!), ZERO student/coordinator/school modules
        var teacherDto = await SendGetAsync<DashboardAnalyticsDto>("/api/v1/dashboard/analytics", fx.Teacher1Token);
        Assert.Equal("Teacher", teacherDto.Context.DashboardMode);
        Assert.Null(teacherDto.AssessmentStatusDistribution);
        Assert.Null(teacherDto.CompletionTrend);
        Assert.Null(teacherDto.CoordinatorComparison);
        Assert.Null(teacherDto.StudentProgress);
        Assert.Null(teacherDto.SchoolComparison);
        Assert.NotNull(teacherDto.TeacherObservations);
        Assert.True(teacherDto.TeacherObservations!.IsTeacherSelfView);
        Assert.Equal(1, teacherDto.TeacherObservations.TotalObservationsCount);
        Assert.Equal(1, teacherDto.TeacherObservations.ReleasedCount);
        Assert.Equal(0, teacherDto.TeacherObservations.AwaitingReleaseCount);
        Assert.Equal(0, teacherDto.TeacherObservations.AwaitingReviewCount);
        Assert.Equal(80.00m, teacherDto.TeacherObservations.AverageApprovedScore); // 41% unreleased NEVER leaked!
        Assert.Equal(1, teacherDto.CorrectiveActions!.TotalActionsCount); // Hidden unreleased obs action excluded!
        Assert.Equal(1, teacherDto.TeacherFormsProgress!.TotalFormsCount);
        Assert.False(teacherDto.TeacherFormsProgress.HasStructuredSyllabusData);

        // Forged params for Teacher -> 403
        Assert.Equal(HttpStatusCode.Forbidden, (await SendGetRawAsync($"/api/v1/dashboard/analytics?teacherId={fx.Teacher2Id}", fx.Teacher1Token)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendGetRawAsync($"/api/v1/dashboard/analytics?coordinatorId={fx.Coord1Id}", fx.Teacher1Token)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendGetRawAsync($"/api/v1/dashboard/analytics?gradeClassId={fx.Grade8Id}", fx.Teacher1Token)).StatusCode);

        // 8. SchoolAdmin -> Read-only oversight, no SchoolComparison
        var saDto = await SendGetAsync<DashboardAnalyticsDto>("/api/v1/dashboard/analytics", fx.SchoolAdminA1Token);
        Assert.Equal("SchoolAdmin", saDto.Context.DashboardMode);
        Assert.True(saDto.Context.IsReadOnly);
        Assert.Null(saDto.SchoolComparison);

        // 9. ManagementViewer -> unscoped 403, scoped 200 ReadOnly
        Assert.Equal(HttpStatusCode.Forbidden, (await SendGetRawAsync("/api/v1/dashboard/analytics", fx.ViewerRestrictedToken)).StatusCode);
        var viewerDto = await SendGetAsync<DashboardAnalyticsDto>("/api/v1/dashboard/analytics", fx.ViewerSchoolAToken);
        Assert.Equal("ManagementViewer", viewerDto.Context.DashboardMode);
        Assert.True(viewerDto.Context.IsReadOnly);
        Assert.Single(viewerDto.SchoolComparison!.Schools);

        // 10. PlatformAdmin -> no support context 403, with support context 200 ReadOnly
        var defaultAdminToken = await GetTokenAsync("admin@eduscope.app", "Admin@123!");
        Assert.Equal(HttpStatusCode.Forbidden, (await SendGetRawAsync("/api/v1/dashboard/analytics", defaultAdminToken)).StatusCode);
        var paDto = await SendGetAsync<DashboardAnalyticsDto>("/api/v1/dashboard/analytics", fx.SupportPlatformAdminToken);
        Assert.Equal("PlatformAdmin", paDto.Context.DashboardMode);
        Assert.True(paDto.Context.IsReadOnly);
    }

    [Fact]
    public async Task ExactMetricReconciliation_WithTSK701_And_SessionGranularityValidation()
    {
        var fx = await SeedFixtureAsync();

        // Reconcile Principal Alpha analytics with TSK-701 reports
        var ana = await SendGetAsync<DashboardAnalyticsDto>("/api/v1/dashboard/analytics", fx.PrincipalAToken);
        var rptSummary = await SendGetAsync<SchoolAssessmentSummaryReportDto>("/api/v1/reports/assessment-summary", fx.PrincipalAToken);
        var rptStudent = await SendGetAsync<StudentAssessmentReportDto>("/api/v1/reports/student-assessments", fx.PrincipalAToken);
        var rptCoord = await SendGetAsync<CoordinatorWorkloadReportDto>("/api/v1/reports/coordinator-workload", fx.PrincipalAToken);
        var rptObs = await SendGetAsync<TeacherObservationReportDto>("/api/v1/reports/teacher-observations", fx.PrincipalAToken);
        var rptCa = await SendGetAsync<CorrectiveActionReportDto>("/api/v1/reports/corrective-actions", fx.PrincipalAToken);

        // Status Distribution exact match with RPT-701-01
        var dist = ana.AssessmentStatusDistribution!;
        Assert.Equal(rptSummary.Summary.ScheduledTasksCount, dist.ScheduledTasksCount);
        Assert.Equal(rptSummary.Summary.AssessmentCount, dist.TotalAssessmentsCount);
        Assert.Equal(rptSummary.Summary.NotStartedCount, dist.NotStartedCount);
        Assert.Equal(rptSummary.Summary.InProgressCount, dist.InProgressCount);
        Assert.Equal(rptSummary.Summary.AwaitingReviewCount, dist.SubmittedCount + dist.UnderReviewCount);
        Assert.Equal(5, dist.UnderReviewCount); // Two-Tier UnderReview NOT counted as Approved!
        Assert.Equal(6, dist.SubmittedCount);   // 5 student + 1 Alpha2 Math
        Assert.Equal(rptSummary.Summary.ApprovedCount, dist.ApprovedCount);
        Assert.Equal(rptSummary.Summary.ReturnedCount, dist.ReturnedCount);
        Assert.Equal(rptSummary.Summary.OverdueCount, dist.OverdueCount);
        Assert.Equal(rptSummary.Summary.CompletionRate, dist.CompletionRate);
        Assert.Equal(rptSummary.Summary.AverageApprovedScore, dist.AverageApprovedScore);
        Assert.Equal(dist.TotalAssessmentsCount,
            dist.NotStartedCount + dist.InProgressCount + dist.SubmittedCount + dist.UnderReviewCount + dist.ReturnedCount + dist.ApprovedCount);

        // Student Progress: 1 batch occurrence -> 40 individual assessments, 40 distinct students, 0% preserved & All-N/A excluded
        var stu = ana.StudentProgress!;
        Assert.Equal(1, stu.ScheduledTasksCount);
        Assert.Equal(40, stu.DistinctStudentsAssessed);
        Assert.Equal(40, stu.AssessmentCount);
        Assert.Equal(rptStudent.Summary.CompletionRate, stu.CompletionRate);
        Assert.Equal(rptStudent.Summary.AverageApprovedScore, stu.AverageApprovedScore);
        // 10 approved students: #1=0%, #2=null, #3..10=90% => 720 / 9 = 80.00%
        Assert.Equal(80.00m, stu.AverageApprovedScore);

        // Coordinator Comparison reconciles with RPT-701-02
        Assert.Equal(rptCoord.Summary.AssignedAssessmentCount, ana.CoordinatorComparison!.TotalAssessmentsCount);
        Assert.Equal(rptCoord.Summary.CompletionRate, ana.CoordinatorComparison.OverallCompletionRate);

        // Teacher Observations reconciles with RPT-701-03
        Assert.Equal(rptObs.Summary.TotalObservationsCount, ana.TeacherObservations!.TotalObservationsCount);
        Assert.Equal(rptObs.Summary.ReleasedCount, ana.TeacherObservations.ReleasedCount);
        Assert.Equal(rptObs.Summary.AwaitingReleaseCount, ana.TeacherObservations.AwaitingReleaseCount);

        // Corrective Actions reconciles with RPT-701-05 (reopened action is ReturnedForWork, NOT Closed!)
        Assert.Equal(rptCa.Summary.TotalActionsCount, ana.CorrectiveActions!.TotalActionsCount);
        Assert.Equal(1, ana.CorrectiveActions.ClosedCount);
        Assert.Equal(1, ana.CorrectiveActions.ReturnedForWorkCount);
        Assert.Equal(rptCa.Summary.ClosureRate, ana.CorrectiveActions.ClosureRate);

        // Cohort ScheduledDate vs Historical Approval Events separation in CompletionTrend
        int totalCohortApproved = ana.CompletionTrend!.Buckets.Sum(b => b.FinallyApprovedCount);
        int totalApprovalEvents = ana.CompletionTrend.Buckets.Sum(b => b.ApprovalEventsCount);
        Assert.Equal(dist.ApprovedCount, totalCohortApproved);
        Assert.Equal(1, totalApprovalEvents); // Only instRel has ApprovalHistory row

        // Session filter: selecting SessionA1 excludes Alpha2 Math (which has AcademicSessionId = null!)
        var sessionFiltered = await SendGetAsync<DashboardAnalyticsDto>(
            $"/api/v1/dashboard/analytics?academicSessionId={fx.SessionA1Id}", fx.PrincipalAToken);
        Assert.Equal(43, sessionFiltered.AssessmentStatusDistribution!.TotalAssessmentsCount);
        Assert.Equal(44, dist.TotalAssessmentsCount); // All Sessions includes NULL session!

        // Weekly granularity works cleanly
        var weekly = await SendGetAsync<DashboardAnalyticsDto>(
            "/api/v1/dashboard/analytics?granularity=week", fx.PrincipalAToken);
        Assert.Equal("week", weekly.CompletionTrend!.Granularity);
        Assert.True(weekly.CompletionTrend.Buckets.Count >= 1);

        // Invalid date range & nonexistent session -> 400; empty future range -> 200 with zeros & null N/A
        Assert.Equal(HttpStatusCode.BadRequest, (await SendGetRawAsync("/api/v1/dashboard/analytics?dateFrom=2026-12-15&dateTo=2026-12-01", fx.PrincipalAToken)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendGetRawAsync($"/api/v1/dashboard/analytics?academicSessionId={Guid.NewGuid()}", fx.PrincipalAToken)).StatusCode);

        var emptyFuture = await SendGetAsync<DashboardAnalyticsDto>(
            "/api/v1/dashboard/analytics?dateFrom=2030-01-01&dateTo=2030-01-31", fx.PrincipalAToken);
        Assert.Equal(0, emptyFuture.AssessmentStatusDistribution!.TotalAssessmentsCount);
        Assert.Null(emptyFuture.AssessmentStatusDistribution.CompletionRate);
        Assert.Null(emptyFuture.AssessmentStatusDistribution.AverageApprovedScore);
    }

    [Fact]
    public async Task Freshness_AuthorizedMutationUpdatesDashboardImmediately_And_IsolatesOtherUsers()
    {
        var fx = await SeedFixtureAsync();

        var beforePrin = await SendGetAsync<DashboardAnalyticsDto>("/api/v1/dashboard/analytics", fx.PrincipalAToken);
        var beforeTeacher1 = await SendGetAsync<DashboardAnalyticsDto>("/api/v1/dashboard/analytics", fx.Teacher1Token);

        int approvedBefore = beforePrin.AssessmentStatusDistribution!.ApprovedCount;
        int overdueBefore = beforePrin.AssessmentStatusDistribution.OverdueCount;

        // Mutate DraftToMutateInstanceId in disposable DB (Coordinator submits, Principal approves)
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var inst = await db.AssessmentInstances.IgnoreQueryFilters()
                .FirstAsync(a => a.Id == fx.DraftToMutateInstanceId);
            inst.Status = AssessmentStatus.Approved;
            inst.NormalizedPercentage = 95m;
            inst.IsReleased = true;
            inst.ApprovedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync();
        }

        var afterPrin = await SendGetAsync<DashboardAnalyticsDto>("/api/v1/dashboard/analytics", fx.PrincipalAToken);
        var afterTeacher1 = await SendGetAsync<DashboardAnalyticsDto>("/api/v1/dashboard/analytics", fx.Teacher1Token);

        Assert.Equal(approvedBefore + 1, afterPrin.AssessmentStatusDistribution!.ApprovedCount);
        Assert.Equal(overdueBefore - 1, afterPrin.AssessmentStatusDistribution.OverdueCount);
        Assert.True(afterPrin.Context.GeneratedAtUtc >= beforePrin.Context.GeneratedAtUtc);

        // Teacher 1 (unrelated to Teacher 2's observation) sees exact same personal counts
        Assert.Equal(beforeTeacher1.TeacherObservations!.TotalObservationsCount, afterTeacher1.TeacherObservations!.TotalObservationsCount);
        Assert.Equal(beforeTeacher1.TeacherObservations.AverageApprovedScore, afterTeacher1.TeacherObservations.AverageApprovedScore);
    }

    [Fact]
    public async Task ScaleBenchmark_1500Occurrences_3000Instances_AggregatesAccuratelyWithinBudget()
    {
        string tag = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
        Guid tId, s1Id, s2Id, b1Id, b2Id;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
            var tenant = new Tenant { Name = $"Scale73 {tag}", Code = $"S73_{tag}", Status = TenantStatus.Active, TimeZoneId = "Pakistan Standard Time" };
            db.Tenants.Add(tenant);
            await db.SaveChangesAsync();

            var s1 = new School { TenantId = tenant.Id, Name = $"Scale S1 {tag}", Code = $"SS1_{tag}" };
            var s2 = new School { TenantId = tenant.Id, Name = $"Scale S2 {tag}", Code = $"SS2_{tag}" };
            db.Schools.AddRange(s1, s2);
            await db.SaveChangesAsync();

            var b1 = new Branch { TenantId = tenant.Id, SchoolId = s1.Id, Name = "B1", Code = $"B1_{tag}", TimeZoneId = "Pakistan Standard Time" };
            var b2 = new Branch { TenantId = tenant.Id, SchoolId = s2.Id, Name = "B2", Code = $"B2_{tag}", TimeZoneId = "Pakistan Standard Time" };
            db.Branches.AddRange(b1, b2);
            await db.SaveChangesAsync();

            var tpl = new AssessmentTemplate { TenantId = tenant.Id, SchoolId = s1.Id, BranchId = b1.Id, Code = $"STPL_{tag}", Name = "Scale Rubric", TargetType = AssessmentTargetType.Student, TemplateType = TemplateType.Assessment, IsActive = true };
            var ver = new TemplateVersion { TenantId = tenant.Id, Template = tpl, VersionNumber = 1, Status = TemplateStatus.Published, PublishedAtUtc = DateTime.UtcNow };
            db.AssessmentTemplates.Add(tpl);
            db.TemplateVersions.Add(ver);
            await db.SaveChangesAsync();

            var coord1 = Guid.NewGuid();
            var coord2 = Guid.NewGuid();
            var occs = new List<TaskOccurrence>(1500);
            var insts = new List<AssessmentInstance>(3000);
            var baseDate = new DateTime(2026, 7, 1);

            for (int i = 0; i < 1500; i++)
            {
                bool isS1 = i < 750;
                var occ = new TaskOccurrence
                {
                    TenantId = tenant.Id,
                    SchoolId = isS1 ? s1.Id : s2.Id,
                    BranchId = isS1 ? b1.Id : b2.Id,
                    TemplateVersionId = ver.Id,
                    IdempotencyKey = $"S73-{tag}-{i}",
                    Title = $"Scale Task {i}",
                    TargetType = AssessmentTargetType.Student,
                    TargetId = Guid.NewGuid(),
                    TargetName = $"Class {i % 10}",
                    GradeName = $"Grade {7 + (i % 4)}",
                    SubjectName = i % 2 == 0 ? "English" : "Mathematics",
                    AssigneeUserId = i % 2 == 0 ? coord1 : coord2,
                    AssigneeName = i % 2 == 0 ? "Coord Alpha" : "Coord Beta",
                    ScheduledDate = baseDate.AddDays(i % 150),
                    DueDate = baseDate.AddDays((i % 150) + 3),
                    Status = TaskOccurrenceStatus.InProgress
                };
                occs.Add(occ);

                for (int j = 0; j < 2; j++)
                {
                    bool approved = ((i + j) % 3) == 0;
                    insts.Add(new AssessmentInstance
                    {
                        TenantId = tenant.Id,
                        SchoolId = occ.SchoolId,
                        BranchId = occ.BranchId,
                        TaskOccurrence = occ,
                        TemplateVersionId = ver.Id,
                        TargetType = AssessmentTargetType.Student,
                        TargetId = Guid.NewGuid(),
                        TargetDisplayName = $"Scale Student {i}-{j}",
                        EvaluatorUserId = occ.AssigneeUserId,
                        Status = approved ? AssessmentStatus.Approved : AssessmentStatus.Submitted,
                        NormalizedPercentage = approved ? 80m : null,
                        ApprovedAtUtc = approved ? DateTime.UtcNow : null
                    });
                }
            }

            db.TaskOccurrences.AddRange(occs);
            db.AssessmentInstances.AddRange(insts);
            await db.SaveChangesAsync();

            tId = tenant.Id; s1Id = s1.Id; s2Id = s2.Id; b1Id = b1.Id; b2Id = b2.Id;
        }

        var (_, ownerToken) = await CreateTestUserAsync($"scale73.owner.{tag}@test.pk", "Scale Owner", tId, s1Id, b1Id, false, false, null, null, SystemRole.Owner);

        var sw = Stopwatch.StartNew();
        var dto = await SendGetAsync<DashboardAnalyticsDto>("/api/v1/dashboard/analytics", ownerToken);
        sw.Stop();

        _output.WriteLine($"ScaleBenchmark 1500 occ / 3000 inst: {sw.ElapsedMilliseconds}ms, buckets={dto.CompletionTrend!.Buckets.Count}");

        Assert.Equal(1500, dto.AssessmentStatusDistribution!.ScheduledTasksCount);
        Assert.Equal(3000, dto.AssessmentStatusDistribution.TotalAssessmentsCount);
        Assert.Equal(80.00m, dto.AssessmentStatusDistribution.AverageApprovedScore);
        Assert.Equal(2, dto.SchoolComparison!.TotalSchoolsCount);
        Assert.True(dto.CompletionTrend.Buckets.Count <= DashboardAnalyticsCalculator.MaxMonthlyBuckets);
        Assert.True(sw.ElapsedMilliseconds < 5000, $"Expected < 5000ms, got {sw.ElapsedMilliseconds}ms");
    }
}
