using EduScope.Domain.Entities.Academic;
using EduScope.Domain.Entities.Assessments;
using EduScope.Domain.Entities.Identity;
using EduScope.Domain.Entities.Packages;
using EduScope.Domain.Entities.Quality;
using EduScope.Domain.Entities.Subscriptions;
using EduScope.Domain.Entities.Tasks;
using EduScope.Domain.Entities.Templates;
using EduScope.Domain.Entities.Tenancy;
using EduScope.Domain.Enums;
using EduScope.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace EduScope.Infrastructure.Persistence;

public static class DatabaseSeeder
{
    public static async Task SeedAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<EduScopeDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<EduScopeDbContext>>();
        var configuration = scope.ServiceProvider.GetService<IConfiguration>();

        // Safe configuration switch: Defaults to false to prevent automatic creation of demo transactions on fresh environments
        var seedDemoTransactions = configuration?.GetValue<bool>("Seeding:SeedDemoTransactions", false) ?? false;

        // Acquire distributed lock on SQL Server to eliminate race conditions between simultaneous Web and API startups
        var lockAcquired = false;
        if (context.Database.IsSqlServer())
        {
            try
            {
                await context.Database.ExecuteSqlRawAsync(
                    "EXEC sp_getapplock @Resource = 'EduScope_DatabaseSeeder', @LockMode = 'Exclusive', @LockOwner = 'Session', @LockTimeout = 60000;");
                lockAcquired = true;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Could not acquire distributed seeder lock; proceeding with standard execution.");
            }
        }

        try
        {
            // Apply migrations if pending
            await context.Database.MigrateAsync();

        // 1. Roles
        var roles = Enum.GetNames<SystemRole>();
        foreach (var r in roles)
        {
            if (!await roleManager.RoleExistsAsync(r))
            {
                await roleManager.CreateAsync(new ApplicationRole(r) { Description = $"Role for {r}" });
            }
        }

        // 2. Packages
        if (!await context.Packages.AnyAsync())
        {
            logger.LogInformation("Seeding default SaaS packages...");

            var trialPackage = new Package
            {
                Name = "Free Trial",
                Code = "TRIAL",
                Description = "14-day evaluation trial for schools",
                DisplayOrder = 1
            };
            var trialVer = new PackageVersion
            {
                Package = trialPackage,
                VersionNumber = 1,
                MonthlyPrice = 0,
                AnnualPrice = 0,
                TrialDays = 14,
                IsPublished = true,
                PublishedAtUtc = DateTime.UtcNow
            };
            trialVer.Limits.Add(new PackageLimit { Key = LimitKey.MaxSchools, MaxValue = 1 });
            trialVer.Limits.Add(new PackageLimit { Key = LimitKey.MaxBranches, MaxValue = 1 });
            trialVer.Limits.Add(new PackageLimit { Key = LimitKey.MaxActiveUsers, MaxValue = 15 });
            trialVer.Limits.Add(new PackageLimit { Key = LimitKey.MaxEnrolledStudents, MaxValue = 150 });
            trialVer.Features.Add(new PackageFeature { Key = FeatureKey.TeacherForms, IsEnabled = true });
            trialPackage.Versions.Add(trialVer);

            var proPackage = new Package
            {
                Name = "Professional",
                Code = "PRO",
                Description = "Full-featured multi-campus monitoring package",
                DisplayOrder = 2
            };
            var proVer = new PackageVersion
            {
                Package = proPackage,
                VersionNumber = 1,
                MonthlyPrice = 149,
                AnnualPrice = 1490,
                TrialDays = 0,
                IsPublished = true,
                PublishedAtUtc = DateTime.UtcNow
            };
            proVer.Limits.Add(new PackageLimit { Key = LimitKey.MaxSchools, MaxValue = 5 });
            proVer.Limits.Add(new PackageLimit { Key = LimitKey.MaxBranches, MaxValue = 15 });
            proVer.Limits.Add(new PackageLimit { Key = LimitKey.MaxActiveUsers, MaxValue = 250 });
            proVer.Limits.Add(new PackageLimit { Key = LimitKey.MaxEnrolledStudents, MaxValue = 5000 });
            proVer.Features.Add(new PackageFeature { Key = FeatureKey.AdvancedRubrics, IsEnabled = true });
            proVer.Features.Add(new PackageFeature { Key = FeatureKey.MultiTierApprovals, IsEnabled = true });
            proVer.Features.Add(new PackageFeature { Key = FeatureKey.TeacherForms, IsEnabled = true });
            proVer.Features.Add(new PackageFeature { Key = FeatureKey.Analytics, IsEnabled = true });
            proVer.Features.Add(new PackageFeature { Key = FeatureKey.DocxExport, IsEnabled = true });
            proVer.Features.Add(new PackageFeature { Key = FeatureKey.PdfExport, IsEnabled = true });
            proPackage.Versions.Add(proVer);

            context.Packages.AddRange(trialPackage, proPackage);
            await context.SaveChangesAsync();
        }

        // 3. Platform Admin
        var adminEmail = "admin@eduscope.app";
        var adminUser = await userManager.FindByEmailAsync(adminEmail);
        if (adminUser == null)
        {
            logger.LogInformation("Creating Platform Admin user...");
            adminUser = new ApplicationUser
            {
                UserName = adminEmail,
                Email = adminEmail,
                FullName = "Platform Administrator",
                IsPlatformAdmin = true,
                EmailConfirmed = true
            };
            await userManager.CreateAsync(adminUser, "Admin@123!");
            await userManager.AddToRoleAsync(adminUser, SystemRole.PlatformAdmin.ToString());
        }

        // 4. Greenfield Public School Organization
        var tenant = await context.Tenants.IgnoreQueryFilters().FirstOrDefaultAsync(t => t.Code == "greenfield");
        if (tenant == null)
        {
            logger.LogInformation("Seeding Greenfield Public School demo tenant...");
            tenant = new Tenant
            {
                Name = "Greenfield Public School",
                Code = "greenfield",
                Status = TenantStatus.Active,
                PrimaryContactEmail = "nadia@greenfield.edu.pk",
                TimeZoneId = "Pakistan Standard Time"
            };
            context.Tenants.Add(tenant);
            await context.SaveChangesAsync();

            var school = new School
            {
                TenantId = tenant.Id,
                Name = "Greenfield Public School",
                Code = "GPS-MAIN",
                IsActive = true
            };
            context.Schools.Add(school);
            await context.SaveChangesAsync();

            var branch = new Branch
            {
                TenantId = tenant.Id,
                SchoolId = school.Id,
                Name = "Main Campus",
                Code = "CAMPUS-1",
                Address = "Gulberg III",
                City = "Lahore",
                TimeZoneId = "Pakistan Standard Time",
                IsActive = true
            };
            context.Branches.Add(branch);
            await context.SaveChangesAsync();

            // Link subscription to Pro Package
            var proVer = await context.PackageVersions.FirstOrDefaultAsync(v => v.Package!.Code == "PRO");
            if (proVer != null)
            {
                var subscription = new OrganizationSubscription
                {
                    TenantId = tenant.Id,
                    PackageVersionId = proVer.Id,
                    Status = SubscriptionStatus.Active,
                    StartDateUtc = DateTime.UtcNow,
                    EndDateUtc = DateTime.UtcNow.AddYears(1)
                };
                context.Subscriptions.Add(subscription);
                await context.SaveChangesAsync();
            }

            // Academic Session
            var session = new AcademicSession
            {
                TenantId = tenant.Id,
                SchoolId = school.Id,
                BranchId = branch.Id,
                Name = "2026–2027",
                StartDate = new DateTime(2026, 8, 1),
                EndDate = new DateTime(2027, 6, 30),
                IsCurrent = true
            };
            context.AcademicSessions.Add(session);

            // Grades & Sections
            var g6 = new GradeClass { TenantId = tenant.Id, SchoolId = school.Id, BranchId = branch.Id, Name = "Grade 6", DisplayOrder = 1 };
            g6.Sections.Add(new ClassSection { TenantId = tenant.Id, SchoolId = school.Id, BranchId = branch.Id, SectionName = "A" });
            g6.Sections.Add(new ClassSection { TenantId = tenant.Id, SchoolId = school.Id, BranchId = branch.Id, SectionName = "B" });

            var g7 = new GradeClass { TenantId = tenant.Id, SchoolId = school.Id, BranchId = branch.Id, Name = "Grade 7", DisplayOrder = 2 };
            var sec7A = new ClassSection { TenantId = tenant.Id, SchoolId = school.Id, BranchId = branch.Id, SectionName = "A" };
            g7.Sections.Add(sec7A);
            g7.Sections.Add(new ClassSection { TenantId = tenant.Id, SchoolId = school.Id, BranchId = branch.Id, SectionName = "B" });

            var g8 = new GradeClass { TenantId = tenant.Id, SchoolId = school.Id, BranchId = branch.Id, Name = "Grade 8", DisplayOrder = 3 };
            var sec8B = new ClassSection { TenantId = tenant.Id, SchoolId = school.Id, BranchId = branch.Id, SectionName = "B" };
            g8.Sections.Add(sec8B);

            context.GradeClasses.AddRange(g6, g7, g8);

            // Subjects
            var eng = new SubjectMaster { TenantId = tenant.Id, SchoolId = school.Id, BranchId = branch.Id, Code = "ENG", Name = "English" };
            var math = new SubjectMaster { TenantId = tenant.Id, SchoolId = school.Id, BranchId = branch.Id, Code = "MATH", Name = "Mathematics" };
            var sci = new SubjectMaster { TenantId = tenant.Id, SchoolId = school.Id, BranchId = branch.Id, Code = "SCI", Name = "Science" };
            context.SubjectMasters.AddRange(eng, math, sci);
            await context.SaveChangesAsync();

            // Students
            var st1 = new Student { TenantId = tenant.Id, SchoolId = school.Id, BranchId = branch.Id, FullName = "Ali Raza", RollNumber = "07-014", GuardianName = "Ahmed Raza", GuardianPhone = "0300-000-0101" };
            var st2 = new Student { TenantId = tenant.Id, SchoolId = school.Id, BranchId = branch.Id, FullName = "Fatima Zahra", RollNumber = "07-018", GuardianName = "Umar Farooq", GuardianPhone = "0300-000-0102" };
            var st3 = new Student { TenantId = tenant.Id, SchoolId = school.Id, BranchId = branch.Id, FullName = "Hamza Ali", RollNumber = "07-023", GuardianName = "Khalid Ali", GuardianPhone = "0300-000-0103" };
            var st4 = new Student { TenantId = tenant.Id, SchoolId = school.Id, BranchId = branch.Id, FullName = "Maryam Noor", RollNumber = "06-011", GuardianName = "Asad Noor", GuardianPhone = "0300-000-0104" };
            context.Students.AddRange(st1, st2, st3, st4);
            await context.SaveChangesAsync();

            // Initial Enrollments (Enroll st1 & st2 into Grade 7-A; leave st3 & st4 unenrolled to test both states)
            var enr1 = new StudentEnrollment
            {
                TenantId = tenant.Id,
                SchoolId = school.Id,
                BranchId = branch.Id,
                StudentId = st1.Id,
                AcademicSessionId = session.Id,
                ClassSectionId = sec7A.Id,
                EnrollmentDate = DateTime.UtcNow,
                Status = EnrollmentStatus.Active,
                IsActive = true
            };
            var enr2 = new StudentEnrollment
            {
                TenantId = tenant.Id,
                SchoolId = school.Id,
                BranchId = branch.Id,
                StudentId = st2.Id,
                AcademicSessionId = session.Id,
                ClassSectionId = sec7A.Id,
                EnrollmentDate = DateTime.UtcNow,
                Status = EnrollmentStatus.Active,
                IsActive = true
            };
            context.StudentEnrollments.AddRange(enr1, enr2);
            await context.SaveChangesAsync();

            // Staff & Demo Users
            var demoUsers = new (string Email, string Name, SystemRole Role)[]
            {
                ("owner@greenfield.edu.pk", "Dr. Greenfield Owner", SystemRole.Owner),
                ("nadia@greenfield.edu.pk", "Nadia Siddiqui", SystemRole.Principal),
                ("farah@greenfield.edu.pk", "Farah Iqbal", SystemRole.SeniorCoordinator),
                ("sana@greenfield.edu.pk", "Sana Fatima", SystemRole.Coordinator),
                ("usman@greenfield.edu.pk", "Usman Khan", SystemRole.Coordinator),
                ("ayesha@greenfield.edu.pk", "Ayesha Malik", SystemRole.Teacher),
                ("bilal@greenfield.edu.pk", "Bilal Ahmed", SystemRole.Teacher),
                ("hina@greenfield.edu.pk", "Hina Tariq", SystemRole.Teacher),
                ("kamran@greenfield.edu.pk", "Kamran Saeed", SystemRole.HOD),
                ("zoya@greenfield.edu.pk", "Zoya Aslam", SystemRole.SchoolAdmin)
            };

            foreach (var du in demoUsers)
            {
                var appUser = await userManager.FindByEmailAsync(du.Email);
                if (appUser == null)
                {
                    appUser = new ApplicationUser
                    {
                        UserName = du.Email,
                        Email = du.Email,
                        FullName = du.Name,
                        CurrentTenantId = tenant.Id,
                        CurrentSchoolId = school.Id,
                        CurrentBranchId = branch.Id,
                        EmailConfirmed = true
                    };
                    await userManager.CreateAsync(appUser, "Password123!");
                    await userManager.AddToRoleAsync(appUser, du.Role.ToString());

                    var dUser = new User
                    {
                        Id = appUser.Id,
                        Email = du.Email,
                        FullName = du.Name,
                        IsActive = true
                    };
                    dUser.TenantMemberships.Add(new UserTenantMembership
                    {
                        TenantId = tenant.Id,
                        PrimaryRole = du.Role,
                        IsActive = true
                    });
                    dUser.ScopeGrants.Add(new UserScopeGrant
                    {
                        TenantId = tenant.Id,
                        SchoolId = school.Id,
                        BranchId = branch.Id,
                        Role = du.Role,
                        IsActive = true
                    });
                    context.DomainUsers.Add(dUser);
                }
            }
            await context.SaveChangesAsync();

            // Templates
            var obsTemplate = new AssessmentTemplate
            {
                TenantId = tenant.Id,
                Code = "TMP-101",
                Name = "Classroom Observation",
                Category = "Teacher",
                TargetType = AssessmentTargetType.Teacher
            };
            var obsVer = new TemplateVersion
            {
                TenantId = tenant.Id,
                Template = obsTemplate,
                VersionNumber = 1,
                Status = TemplateStatus.Published,
                PublishedAtUtc = DateTime.UtcNow
            };
            var c1 = new TemplateCriterion { TenantId = tenant.Id, Code = "C1", Title = "Lesson plan available", ResponseType = CriterionResponseType.YesNo, ScoringMode = CriterionScoringMode.Direct, MaxScore = 1, Weight = 1, IsRequired = true, DisplayOrder = 1 };
            var c2 = new TemplateCriterion { TenantId = tenant.Id, Code = "C2", Title = "Teaching methodology", ResponseType = CriterionResponseType.RemarksOnly, ScoringMode = CriterionScoringMode.Derived, MaxScore = 0, Weight = 1, DisplayOrder = 2 };
            var c3 = new TemplateCriterion { TenantId = tenant.Id, Parent = c2, Code = "C3", Title = "Student engagement", ResponseType = CriterionResponseType.Rating1To5, ScoringMode = CriterionScoringMode.Direct, MaxScore = 5, Weight = 1, IsRequired = true, DisplayOrder = 3 };
            var c7 = new TemplateCriterion { TenantId = tenant.Id, Code = "C7", Title = "Classroom management", ResponseType = CriterionResponseType.Rating1To5, ScoringMode = CriterionScoringMode.Direct, MaxScore = 5, Weight = 2, IsRequired = true, DisplayOrder = 4 };
            obsVer.Criteria.Add(c1);
            obsVer.Criteria.Add(c2);
            obsVer.Criteria.Add(c3);
            obsVer.Criteria.Add(c7);
            obsTemplate.Versions.Add(obsVer);

            var nbTemplate = new AssessmentTemplate
            {
                TenantId = tenant.Id,
                Code = "TMP-102",
                Name = "Student Notebook Inspection",
                Category = "Student",
                TargetType = AssessmentTargetType.Student
            };
            var nbVer = new TemplateVersion
            {
                TenantId = tenant.Id,
                Template = nbTemplate,
                VersionNumber = 1,
                Status = TemplateStatus.Published,
                PublishedAtUtc = DateTime.UtcNow
            };
            var n1 = new TemplateCriterion { TenantId = tenant.Id, Code = "N1", Title = "Notebook available", ResponseType = CriterionResponseType.YesNo, ScoringMode = CriterionScoringMode.Direct, MaxScore = 1, Weight = 1, IsRequired = true, DisplayOrder = 1 };
            var n2 = new TemplateCriterion { TenantId = tenant.Id, Code = "N2", Title = "Work completed", ResponseType = CriterionResponseType.Rating1To5, ScoringMode = CriterionScoringMode.Direct, MaxScore = 5, Weight = 2, IsRequired = true, DisplayOrder = 2 };
            var n3 = new TemplateCriterion { TenantId = tenant.Id, Code = "N3", Title = "Neatness and handwriting", ResponseType = CriterionResponseType.Rating1To5, ScoringMode = CriterionScoringMode.Direct, MaxScore = 5, Weight = 1, IsRequired = true, DisplayOrder = 3 };
            nbVer.Criteria.Add(n1);
            nbVer.Criteria.Add(n2);
            nbVer.Criteria.Add(n3);
            nbTemplate.Versions.Add(nbVer);

            context.AssessmentTemplates.AddRange(obsTemplate, nbTemplate);
            await context.SaveChangesAsync();

            obsTemplate.CurrentPublishedVersionId = obsVer.Id;
            nbTemplate.CurrentPublishedVersionId = nbVer.Id;
            await context.SaveChangesAsync();

            // Task Occurrences & Sample Corrective Actions (Guarded by seedDemoTransactions)
            if (seedDemoTransactions)
            {
                var sana = await userManager.FindByEmailAsync("sana@greenfield.edu.pk");
                var usman = await userManager.FindByEmailAsync("usman@greenfield.edu.pk");

                var t1 = new TaskOccurrence
                {
                    TenantId = tenant.Id,
                    SchoolId = school.Id,
                    BranchId = branch.Id,
                    TemplateVersionId = obsVer.Id,
                    AssigneeUserId = sana!.Id,
                    AssigneeName = "Sana Fatima",
                    Title = "Classroom Observation",
                    TargetName = "Ayesha Malik",
                    TargetType = AssessmentTargetType.Teacher,
                    GradeName = "Grade 7-A",
                    SubjectName = "English",
                    ScheduledDate = DateTime.UtcNow.Date,
                    DueDate = DateTime.UtcNow.Date.AddDays(1),
                    Status = TaskOccurrenceStatus.InProgress,
                    Remarks = "Engagement is improving.",
                    IdempotencyKey = $"INIT_TASK_1_{tenant.Id}"
                };

                var t2 = new TaskOccurrence
                {
                    TenantId = tenant.Id,
                    SchoolId = school.Id,
                    BranchId = branch.Id,
                    TemplateVersionId = nbVer.Id,
                    AssigneeUserId = sana.Id,
                    AssigneeName = "Sana Fatima",
                    Title = "Notebook Inspection",
                    TargetName = "Ali Raza",
                    TargetType = AssessmentTargetType.Student,
                    GradeName = "Grade 7-A",
                    SubjectName = "English",
                    ScheduledDate = DateTime.UtcNow.Date.AddDays(1),
                    DueDate = DateTime.UtcNow.Date.AddDays(2),
                    Status = TaskOccurrenceStatus.Scheduled,
                    IdempotencyKey = $"INIT_TASK_2_{tenant.Id}"
                };

                var t3 = new TaskOccurrence
                {
                    TenantId = tenant.Id,
                    SchoolId = school.Id,
                    BranchId = branch.Id,
                    TemplateVersionId = obsVer.Id,
                    AssigneeUserId = usman!.Id,
                    AssigneeName = "Usman Khan",
                    Title = "Classroom Observation",
                    TargetName = "Hina Tariq",
                    TargetType = AssessmentTargetType.Teacher,
                    GradeName = "Grade 6-A",
                    SubjectName = "Science",
                    ScheduledDate = DateTime.UtcNow.Date.AddDays(-3),
                    DueDate = DateTime.UtcNow.Date.AddDays(-2),
                    Status = TaskOccurrenceStatus.Approved,
                    ScorePercentage = 90,
                    Remarks = "Strong classroom engagement.",
                    IdempotencyKey = $"INIT_TASK_3_{tenant.Id}"
                };

                context.TaskOccurrences.AddRange(t1, t2, t3);
                await context.SaveChangesAsync();

                // Corrective Actions
                var ca1 = new CorrectiveAction
                {
                    TenantId = tenant.Id,
                    SchoolId = school.Id,
                    BranchId = branch.Id,
                    Title = "Improve notebook checking consistency",
                    Description = "Ensure regular checking and corrections for Grade 6 science notebooks.",
                    AssignedToUserId = usman.Id,
                    AssignedToName = "Hina Tariq",
                    CreatedByUserId = sana.Id,
                    CreatedByName = "Sana Fatima",
                    Priority = ActionPriority.High,
                    Status = ActionStatus.Open,
                    DueDate = DateTime.UtcNow.Date.AddDays(5),
                    LinkedItemReference = "T-1006"
                };
                context.CorrectiveActions.Add(ca1);
                await context.SaveChangesAsync();
            }

            logger.LogInformation("Database seeded successfully with complete Greenfield Public School demo data!");
        }

        // Ensure owner@greenfield.edu.pk exists
        var greenfieldTenant = await context.Tenants.IgnoreQueryFilters().FirstOrDefaultAsync(t => t.Code == "greenfield");
        if (greenfieldTenant != null)
        {
            var gfOwner = await userManager.FindByEmailAsync("owner@greenfield.edu.pk");
            if (gfOwner == null)
            {
                var gfSchool = await context.Schools.IgnoreQueryFilters().FirstOrDefaultAsync(s => s.TenantId == greenfieldTenant.Id);
                var gfBranch = await context.Branches.IgnoreQueryFilters().FirstOrDefaultAsync(b => b.TenantId == greenfieldTenant.Id);

                gfOwner = new ApplicationUser
                {
                    UserName = "owner@greenfield.edu.pk",
                    Email = "owner@greenfield.edu.pk",
                    FullName = "Dr. Greenfield Owner",
                    CurrentTenantId = greenfieldTenant.Id,
                    CurrentSchoolId = gfSchool?.Id,
                    CurrentBranchId = gfBranch?.Id,
                    EmailConfirmed = true
                };
                await userManager.CreateAsync(gfOwner, "Password123!");
                await userManager.AddToRoleAsync(gfOwner, SystemRole.Owner.ToString());

                var dUser = new User
                {
                    Id = gfOwner.Id,
                    Email = "owner@greenfield.edu.pk",
                    FullName = "Dr. Greenfield Owner",
                    IsActive = true
                };
                dUser.TenantMemberships.Add(new UserTenantMembership
                {
                    TenantId = greenfieldTenant.Id,
                    PrimaryRole = SystemRole.Owner,
                    IsActive = true
                });
                context.DomainUsers.Add(dUser);
                await context.SaveChangesAsync();
            }
        }

        // 5. Beacon Education Network (Second Tenant for cross-tenant isolation verification)
        var beaconTenant = await context.Tenants.IgnoreQueryFilters().FirstOrDefaultAsync(t => t.Code == "beacon");
        if (beaconTenant == null)
        {
            logger.LogInformation("Seeding Beacon Education Network second tenant...");
            beaconTenant = new Tenant
            {
                Name = "Beacon Education Network",
                Code = "beacon",
                Status = TenantStatus.Active,
                PrimaryContactEmail = "owner@beacon.edu.pk",
                TimeZoneId = "Pakistan Standard Time"
            };
            context.Tenants.Add(beaconTenant);
            await context.SaveChangesAsync();

            var beaconSchool = new School
            {
                TenantId = beaconTenant.Id,
                Name = "Beacon Academy",
                Code = "BAC-01",
                IsActive = true
            };
            context.Schools.Add(beaconSchool);
            await context.SaveChangesAsync();

            var beaconBranch = new Branch
            {
                TenantId = beaconTenant.Id,
                SchoolId = beaconSchool.Id,
                Name = "Gulberg Campus",
                Code = "BAC-GC",
                City = "Lahore",
                TimeZoneId = "Pakistan Standard Time",
                IsActive = true
            };
            context.Branches.Add(beaconBranch);
            await context.SaveChangesAsync();

            var trialVer = await context.PackageVersions.FirstOrDefaultAsync(v => v.Package!.Code == "TRIAL");
            if (trialVer != null)
            {
                context.Subscriptions.Add(new OrganizationSubscription
                {
                    TenantId = beaconTenant.Id,
                    PackageVersionId = trialVer.Id,
                    Status = SubscriptionStatus.Active,
                    StartDateUtc = DateTime.UtcNow,
                    EndDateUtc = DateTime.UtcNow.AddDays(14)
                });
                await context.SaveChangesAsync();
            }

            // Seed demo users for Beacon
            var beaconUsers = new (string Email, string Name, SystemRole Role)[]
            {
                ("owner@beacon.edu.pk", "Beacon Owner", SystemRole.Owner),
                ("principal@beacon.edu.pk", "Beacon Principal", SystemRole.Principal),
                ("coordinator@beacon.edu.pk", "Beacon Coordinator", SystemRole.Coordinator)
            };

            foreach (var bu in beaconUsers)
            {
                var appUser = await userManager.FindByEmailAsync(bu.Email);
                if (appUser == null)
                {
                    appUser = new ApplicationUser
                    {
                        UserName = bu.Email,
                        Email = bu.Email,
                        FullName = bu.Name,
                        CurrentTenantId = beaconTenant.Id,
                        CurrentSchoolId = beaconSchool.Id,
                        CurrentBranchId = beaconBranch.Id,
                        EmailConfirmed = true
                    };
                    await userManager.CreateAsync(appUser, "Password123!");
                    await userManager.AddToRoleAsync(appUser, bu.Role.ToString());

                    var dUser = new User
                    {
                        Id = appUser.Id,
                        Email = bu.Email,
                        FullName = bu.Name,
                        IsActive = true
                    };
                    dUser.TenantMemberships.Add(new UserTenantMembership
                    {
                        TenantId = beaconTenant.Id,
                        PrimaryRole = bu.Role,
                        IsActive = true
                    });
                    dUser.ScopeGrants.Add(new UserScopeGrant
                    {
                        TenantId = beaconTenant.Id,
                        SchoolId = beaconSchool.Id,
                        BranchId = beaconBranch.Id,
                        Role = bu.Role,
                        IsActive = true
                    });
                    context.DomainUsers.Add(dUser);
                }
            }
            await context.SaveChangesAsync();

            // Beacon Assessment Template
            var beaconTemplate = new AssessmentTemplate
            {
                TenantId = beaconTenant.Id,
                Code = "BAC-TMP-01",
                Name = "Teacher Classroom Observation",
                Category = "Teacher",
                TargetType = AssessmentTargetType.Teacher
            };
            var bVer = new TemplateVersion
            {
                TenantId = beaconTenant.Id,
                Template = beaconTemplate,
                VersionNumber = 1,
                Status = TemplateStatus.Published,
                PublishedAtUtc = DateTime.UtcNow
            };
            bVer.Criteria.Add(new TemplateCriterion
            {
                TenantId = beaconTenant.Id,
                Code = "BC1",
                Title = "Lesson structure",
                ResponseType = CriterionResponseType.Rating1To5,
                ScoringMode = CriterionScoringMode.Direct,
                MaxScore = 5,
                Weight = 1,
                IsRequired = true,
                DisplayOrder = 1
            });
            beaconTemplate.Versions.Add(bVer);
            context.AssessmentTemplates.Add(beaconTemplate);
            await context.SaveChangesAsync();
            beaconTemplate.CurrentPublishedVersionId = bVer.Id;
            await context.SaveChangesAsync();

            // Beacon Task Occurrence T-2001 (Guarded by seedDemoTransactions)
            if (seedDemoTransactions)
            {
                var beaconCoord = await userManager.FindByEmailAsync("coordinator@beacon.edu.pk");
                var bt1 = new TaskOccurrence
                {
                    TenantId = beaconTenant.Id,
                    SchoolId = beaconSchool.Id,
                    BranchId = beaconBranch.Id,
                    TemplateVersionId = bVer.Id,
                    AssigneeUserId = beaconCoord!.Id,
                    AssigneeName = "Beacon Coordinator",
                    Title = "Teacher Classroom Observation",
                    TargetName = "Tariq Jamil",
                    TargetType = AssessmentTargetType.Teacher,
                    GradeName = "Grade 9-A",
                    SubjectName = "Physics",
                    ScheduledDate = DateTime.UtcNow.Date,
                    DueDate = DateTime.UtcNow.Date.AddDays(2),
                    Status = TaskOccurrenceStatus.Scheduled,
                    IdempotencyKey = $"BEACON_TASK_1_{beaconTenant.Id}"
                };
                context.TaskOccurrences.Add(bt1);
                await context.SaveChangesAsync();
            }

            logger.LogInformation("Beacon Education Network seeded successfully!");
        }

        // 6. Phase 4 Templates & Teacher Forms Seeding (Idempotent for Greenfield Public School)
        await SeedPhase4TemplatesAndFormsAsync(context, userManager, logger, seedDemoTransactions);
        }
        finally
        {
            if (lockAcquired && context.Database.IsSqlServer())
            {
                try
                {
                    await context.Database.ExecuteSqlRawAsync(
                        "EXEC sp_releaseapplock @Resource = 'EduScope_DatabaseSeeder', @LockOwner = 'Session';");
                }
                catch
                {
                    // Ignore release errors on shutdown
                }
            }
        }
    }

    private static async Task SeedPhase4TemplatesAndFormsAsync(
        EduScopeDbContext context,
        UserManager<ApplicationUser> userManager,
        ILogger logger,
        bool seedDemoTransactions)
    {
        var tenant = await context.Tenants.IgnoreQueryFilters().FirstOrDefaultAsync(t => t.Code == "greenfield");
        if (tenant == null) return;

        var school = await context.Schools.IgnoreQueryFilters().FirstOrDefaultAsync(s => s.TenantId == tenant.Id);
        var branch = await context.Branches.IgnoreQueryFilters().FirstOrDefaultAsync(b => b.TenantId == tenant.Id);
        if (school == null || branch == null) return;

        // Template A: TMP-101 (Teacher Classroom Observation)
        var obsTemplate = await context.AssessmentTemplates
            .IgnoreQueryFilters()
            .Include(t => t.Versions)
                .ThenInclude(v => v.Criteria)
            .FirstOrDefaultAsync(t => t.TenantId == tenant.Id && t.Code == "TMP-101");

        if (obsTemplate == null)
        {
            obsTemplate = new AssessmentTemplate
            {
                TenantId = tenant.Id,
                SchoolId = school.Id,
                BranchId = branch.Id,
                Code = "TMP-101",
                Name = "Teacher Classroom Observation",
                Category = "Teaching & Learning",
                TargetType = AssessmentTargetType.Teacher,
                TemplateType = TemplateType.Assessment,
                IsActive = true
            };
            var v1 = new TemplateVersion
            {
                TenantId = tenant.Id,
                Template = obsTemplate,
                VersionNumber = 1,
                Status = TemplateStatus.Published,
                PublishedAtUtc = DateTime.UtcNow,
                ChangeSummary = "Official Teacher Classroom Observation Rubric"
            };

            // 1.0 Lesson Planning (Derived)
            var c1Root = new TemplateCriterion { TenantId = tenant.Id, Code = "1.0", Title = "Lesson Planning & Objectives", ResponseType = CriterionResponseType.RemarksOnly, ScoringMode = CriterionScoringMode.Derived, MaxScore = 0, Weight = 1, DisplayOrder = 1 };
            var c1_1 = new TemplateCriterion { TenantId = tenant.Id, Parent = c1Root, Code = "1.1", Title = "Lesson Plan Availability", ResponseType = CriterionResponseType.YesNo, ScoringMode = CriterionScoringMode.Direct, MaxScore = 1, Weight = 1, IsRequired = true, DisplayOrder = 1 };
            var c1_2 = new TemplateCriterion { TenantId = tenant.Id, Parent = c1Root, Code = "1.2", Title = "Learning Objectives Clarity", ResponseType = CriterionResponseType.Rating1To5, ScoringMode = CriterionScoringMode.Direct, MaxScore = 5, Weight = 2, IsRequired = true, DisplayOrder = 2 };
            var c1_3 = new TemplateCriterion { TenantId = tenant.Id, Parent = c1Root, Code = "1.3", Title = "Curriculum & Syllabus Alignment", ResponseType = CriterionResponseType.Rating1To5, ScoringMode = CriterionScoringMode.Direct, MaxScore = 5, Weight = 1, AllowNotApplicable = true, DisplayOrder = 3 };

            // 2.0 Teaching Methodology (Hybrid)
            var c2Root = new TemplateCriterion { TenantId = tenant.Id, Code = "2.0", Title = "Teaching Methodology & Pedagogy", ResponseType = CriterionResponseType.Rating1To5, ScoringMode = CriterionScoringMode.Hybrid, MaxScore = 5, Weight = 2, DisplayOrder = 2 };
            var c2_1 = new TemplateCriterion { TenantId = tenant.Id, Parent = c2Root, Code = "2.1", Title = "Student Engagement & Participation", ResponseType = CriterionResponseType.Rating1To5, ScoringMode = CriterionScoringMode.Direct, MaxScore = 5, Weight = 2, IsRequired = true, DisplayOrder = 1 };
            var c2_2 = new TemplateCriterion { TenantId = tenant.Id, Parent = c2Root, Code = "2.2", Title = "Questioning Techniques", ResponseType = CriterionResponseType.RemarksOnly, ScoringMode = CriterionScoringMode.Derived, MaxScore = 0, Weight = 1, DisplayOrder = 2 };
            var c2_2_1 = new TemplateCriterion { TenantId = tenant.Id, Parent = c2_2, Code = "2.2.1", Title = "Open-Ended Questions Used", ResponseType = CriterionResponseType.YesNo, ScoringMode = CriterionScoringMode.Direct, MaxScore = 1, Weight = 1, DisplayOrder = 1 };
            var c2_2_2 = new TemplateCriterion { TenantId = tenant.Id, Parent = c2_2, Code = "2.2.2", Title = "Critical Thinking Encouraged", ResponseType = CriterionResponseType.Rating1To5, ScoringMode = CriterionScoringMode.Direct, MaxScore = 5, Weight = 2, DisplayOrder = 2 };

            // 3.0 Classroom Management (Direct)
            var c3Root = new TemplateCriterion { TenantId = tenant.Id, Code = "3.0", Title = "Classroom Management & Discipline", ResponseType = CriterionResponseType.Rating1To5, ScoringMode = CriterionScoringMode.Direct, MaxScore = 5, Weight = 2, IsRequired = true, AllowRemarks = true, DisplayOrder = 3 };

            // 4.0 Recommendations (NoneGroup)
            var c4Root = new TemplateCriterion { TenantId = tenant.Id, Code = "4.0", Title = "Commendations & Areas for Growth", ResponseType = CriterionResponseType.RemarksOnly, ScoringMode = CriterionScoringMode.NoneGroup, MaxScore = 0, Weight = 0, DisplayOrder = 4 };

            v1.Criteria.Add(c1Root); v1.Criteria.Add(c1_1); v1.Criteria.Add(c1_2); v1.Criteria.Add(c1_3);
            v1.Criteria.Add(c2Root); v1.Criteria.Add(c2_1); v1.Criteria.Add(c2_2); v1.Criteria.Add(c2_2_1); v1.Criteria.Add(c2_2_2);
            v1.Criteria.Add(c3Root); v1.Criteria.Add(c4Root);

            obsTemplate.Versions.Add(v1);
            context.AssessmentTemplates.Add(obsTemplate);
            await context.SaveChangesAsync();
            obsTemplate.CurrentPublishedVersionId = v1.Id;
            await context.SaveChangesAsync();
        }

        // Template B: TMP-102 (Student Notebook Inspection)
        var nbTemplate = await context.AssessmentTemplates
            .IgnoreQueryFilters()
            .Include(t => t.Versions)
                .ThenInclude(v => v.Criteria)
            .FirstOrDefaultAsync(t => t.TenantId == tenant.Id && t.Code == "TMP-102");

        if (nbTemplate == null)
        {
            nbTemplate = new AssessmentTemplate
            {
                TenantId = tenant.Id,
                SchoolId = school.Id,
                BranchId = branch.Id,
                Code = "TMP-102",
                Name = "Student Notebook Inspection",
                Category = "Academic Audit",
                TargetType = AssessmentTargetType.Student,
                TemplateType = TemplateType.Assessment,
                IsActive = true
            };
            var v1 = new TemplateVersion
            {
                TenantId = tenant.Id,
                Template = nbTemplate,
                VersionNumber = 1,
                Status = TemplateStatus.Published,
                PublishedAtUtc = DateTime.UtcNow,
                ChangeSummary = "Student Notebook Inspection Rubric"
            };

            var n1 = new TemplateCriterion { TenantId = tenant.Id, Code = "N1", Title = "Notebook Index & Completeness", ResponseType = CriterionResponseType.YesNo, ScoringMode = CriterionScoringMode.Direct, MaxScore = 1, Weight = 1, IsRequired = true, DisplayOrder = 1 };
            var n2 = new TemplateCriterion { TenantId = tenant.Id, Code = "N2", Title = "Quality of Work & Corrections Completed", ResponseType = CriterionResponseType.Rating1To5, ScoringMode = CriterionScoringMode.Direct, MaxScore = 5, Weight = 2, IsRequired = true, DisplayOrder = 2 };
            var n3 = new TemplateCriterion { TenantId = tenant.Id, Code = "N3", Title = "Neatness, Presentation & Handwriting", ResponseType = CriterionResponseType.Rating1To5, ScoringMode = CriterionScoringMode.Direct, MaxScore = 5, Weight = 1, IsRequired = true, DisplayOrder = 3 };
            var n4 = new TemplateCriterion { TenantId = tenant.Id, Code = "N4", Title = "Teacher Checking & Timely Feedback", ResponseType = CriterionResponseType.NumericMarks, ScoringMode = CriterionScoringMode.Direct, MaxScore = 10, Weight = 2, AllowEvidence = true, DisplayOrder = 4 };

            v1.Criteria.Add(n1); v1.Criteria.Add(n2); v1.Criteria.Add(n3); v1.Criteria.Add(n4);
            nbTemplate.Versions.Add(v1);
            context.AssessmentTemplates.Add(nbTemplate);
            await context.SaveChangesAsync();
            nbTemplate.CurrentPublishedVersionId = v1.Id;
            await context.SaveChangesAsync();
        }

        // Template C: TMP-103 (Weekly Syllabus Progress - Teacher Form)
        var sylTemplate = await context.AssessmentTemplates
            .IgnoreQueryFilters()
            .Include(t => t.Versions)
                .ThenInclude(v => v.Criteria)
            .FirstOrDefaultAsync(t => t.TenantId == tenant.Id && t.Code == "TMP-103");

        if (sylTemplate == null)
        {
            sylTemplate = new AssessmentTemplate
            {
                TenantId = tenant.Id,
                SchoolId = school.Id,
                BranchId = branch.Id,
                Code = "TMP-103",
                Name = "Weekly Syllabus Progress",
                Category = "Syllabus Tracking",
                TargetType = AssessmentTargetType.Teacher,
                TemplateType = TemplateType.TeacherForm,
                IsActive = true
            };
            var v1 = new TemplateVersion
            {
                TenantId = tenant.Id,
                Template = sylTemplate,
                VersionNumber = 1,
                Status = TemplateStatus.Published,
                PublishedAtUtc = DateTime.UtcNow,
                ChangeSummary = "Standard Weekly Syllabus Progress Self-Declaration"
            };

            var sp1 = new TemplateCriterion { TenantId = tenant.Id, Code = "SP1", Title = "Planned Syllabus Topics for Week", ResponseType = CriterionResponseType.LongText, ScoringMode = CriterionScoringMode.NoneGroup, IsRequired = true, DisplayOrder = 1 };
            var sp2 = new TemplateCriterion { TenantId = tenant.Id, Code = "SP2", Title = "Completed Syllabus Topics", ResponseType = CriterionResponseType.LongText, ScoringMode = CriterionScoringMode.NoneGroup, IsRequired = true, DisplayOrder = 2 };
            var sp3 = new TemplateCriterion { TenantId = tenant.Id, Code = "SP3", Title = "Pending or Delayed Topics", ResponseType = CriterionResponseType.LongText, ScoringMode = CriterionScoringMode.NoneGroup, DisplayOrder = 3 };
            var sp4 = new TemplateCriterion { TenantId = tenant.Id, Code = "SP4", Title = "Pacing Status", ResponseType = CriterionResponseType.Choice, ScoringMode = CriterionScoringMode.NoneGroup, ChoiceOptionsJson = "[\"On Schedule\",\"Ahead of Plan\",\"Minor Delay (<1 week)\",\"Significant Delay\"]", DisplayOrder = 4 };
            var sp5 = new TemplateCriterion { TenantId = tenant.Id, Code = "SP5", Title = "Pacing Remarks & Catch-up Plan", ResponseType = CriterionResponseType.RemarksOnly, ScoringMode = CriterionScoringMode.NoneGroup, DisplayOrder = 5 };

            v1.Criteria.Add(sp1); v1.Criteria.Add(sp2); v1.Criteria.Add(sp3); v1.Criteria.Add(sp4); v1.Criteria.Add(sp5);
            sylTemplate.Versions.Add(v1);
            context.AssessmentTemplates.Add(sylTemplate);
            await context.SaveChangesAsync();
            sylTemplate.CurrentPublishedVersionId = v1.Id;
            await context.SaveChangesAsync();
        }

        // Template D: TMP-104 (Daily Lesson Completion - Teacher Form)
        var dailyTemplate = await context.AssessmentTemplates
            .IgnoreQueryFilters()
            .Include(t => t.Versions)
                .ThenInclude(v => v.Criteria)
            .FirstOrDefaultAsync(t => t.TenantId == tenant.Id && t.Code == "TMP-104");

        if (dailyTemplate == null)
        {
            dailyTemplate = new AssessmentTemplate
            {
                TenantId = tenant.Id,
                SchoolId = school.Id,
                BranchId = branch.Id,
                Code = "TMP-104",
                Name = "Daily Lesson Completion",
                Category = "Lesson Log",
                TargetType = AssessmentTargetType.Teacher,
                TemplateType = TemplateType.TeacherForm,
                IsActive = true
            };
            var v1 = new TemplateVersion
            {
                TenantId = tenant.Id,
                Template = dailyTemplate,
                VersionNumber = 1,
                Status = TemplateStatus.Published,
                PublishedAtUtc = DateTime.UtcNow,
                ChangeSummary = "Daily Lesson Completion Log"
            };

            var dl1 = new TemplateCriterion { TenantId = tenant.Id, Code = "DL1", Title = "Planned Lesson Objective", ResponseType = CriterionResponseType.ShortText, ScoringMode = CriterionScoringMode.NoneGroup, IsRequired = true, DisplayOrder = 1 };
            var dl2 = new TemplateCriterion { TenantId = tenant.Id, Code = "DL2", Title = "Actual Lesson Completed", ResponseType = CriterionResponseType.LongText, ScoringMode = CriterionScoringMode.NoneGroup, IsRequired = true, DisplayOrder = 2 };
            var dl3 = new TemplateCriterion { TenantId = tenant.Id, Code = "DL3", Title = "Homework Assigned", ResponseType = CriterionResponseType.ShortText, ScoringMode = CriterionScoringMode.NoneGroup, DisplayOrder = 3 };
            var dl4 = new TemplateCriterion { TenantId = tenant.Id, Code = "DL4", Title = "Student Learning Gaps / Challenges", ResponseType = CriterionResponseType.LongText, ScoringMode = CriterionScoringMode.NoneGroup, DisplayOrder = 4 };

            v1.Criteria.Add(dl1); v1.Criteria.Add(dl2); v1.Criteria.Add(dl3); v1.Criteria.Add(dl4);
            dailyTemplate.Versions.Add(v1);
            context.AssessmentTemplates.Add(dailyTemplate);
            await context.SaveChangesAsync();
            dailyTemplate.CurrentPublishedVersionId = v1.Id;
            await context.SaveChangesAsync();
        }

        // Teacher Form Instances (Guarded by seedDemoTransactions)
        if (seedDemoTransactions)
        {
            var ayesha = await userManager.FindByEmailAsync("ayesha@greenfield.edu.pk");
            var bilal = await userManager.FindByEmailAsync("bilal@greenfield.edu.pk");
            var hina = await userManager.FindByEmailAsync("hina@greenfield.edu.pk");

            if (ayesha != null && !await context.TeacherForms.IgnoreQueryFilters().AnyAsync(f => f.TenantId == tenant.Id && f.TeacherUserId == ayesha.Id))
            {
                var tf1 = new TeacherForm
                {
                    TenantId = tenant.Id,
                    SchoolId = school.Id,
                    BranchId = branch.Id,
                    TemplateId = sylTemplate?.Id,
                    TemplateVersionId = sylTemplate?.CurrentPublishedVersionId,
                    TeacherUserId = ayesha.Id,
                    TeacherName = "Ayesha Malik",
                    Title = "Weekly Syllabus Progress",
                    GradeName = "Grade 7-A",
                    SubjectName = "English",
                    ReportingPeriod = "Week of Nov 17, 2026",
                    FormDate = DateTime.UtcNow.Date,
                    DueDate = DateTime.UtcNow.Date.AddDays(3),
                    CoveragePercentage = 72,
                    Status = "Draft",
                    Remarks = "Grammar unit 4 completed; essay writing in progress."
                };

                var tf2 = new TeacherForm
                {
                    TenantId = tenant.Id,
                    SchoolId = school.Id,
                    BranchId = branch.Id,
                    TemplateId = dailyTemplate?.Id,
                    TemplateVersionId = dailyTemplate?.CurrentPublishedVersionId,
                    TeacherUserId = ayesha.Id,
                    TeacherName = "Ayesha Malik",
                    Title = "Daily Lesson Completion",
                    GradeName = "Grade 7-A",
                    SubjectName = "English",
                    ReportingPeriod = "Daily Log - Nov 16, 2026",
                    FormDate = DateTime.UtcNow.Date.AddDays(-2),
                    CoveragePercentage = 100,
                    Status = "Submitted",
                    SubmittedAtUtc = DateTime.UtcNow.AddDays(-2),
                    Remarks = "Comprehension passage read and questions answered."
                };

                context.TeacherForms.AddRange(tf1, tf2);
            }

            if (bilal != null && !await context.TeacherForms.IgnoreQueryFilters().AnyAsync(f => f.TenantId == tenant.Id && f.TeacherUserId == bilal.Id))
            {
                var tf3 = new TeacherForm
                {
                    TenantId = tenant.Id,
                    SchoolId = school.Id,
                    BranchId = branch.Id,
                    TemplateId = sylTemplate?.Id,
                    TemplateVersionId = sylTemplate?.CurrentPublishedVersionId,
                    TeacherUserId = bilal.Id,
                    TeacherName = "Bilal Ahmed",
                    Title = "Weekly Syllabus Progress",
                    GradeName = "Grade 8-B",
                    SubjectName = "Mathematics",
                    ReportingPeriod = "Week of Nov 10, 2026",
                    FormDate = DateTime.UtcNow.Date.AddDays(-7),
                    CoveragePercentage = 84,
                    Status = "Submitted",
                    SubmittedAtUtc = DateTime.UtcNow.AddDays(-5),
                    Remarks = "Linear equations and algebraic factorization completed."
                };
                context.TeacherForms.Add(tf3);
            }

            if (hina != null && !await context.TeacherForms.IgnoreQueryFilters().AnyAsync(f => f.TenantId == tenant.Id && f.TeacherUserId == hina.Id))
            {
                var tf4 = new TeacherForm
                {
                    TenantId = tenant.Id,
                    SchoolId = school.Id,
                    BranchId = branch.Id,
                    TemplateId = sylTemplate?.Id,
                    TemplateVersionId = sylTemplate?.CurrentPublishedVersionId,
                    TeacherUserId = hina.Id,
                    TeacherName = "Hina Tariq",
                    Title = "Monthly Teacher Self-Review",
                    GradeName = "Grade 6-A",
                    SubjectName = "Science",
                    ReportingPeriod = "Month of October 2026",
                    FormDate = DateTime.UtcNow.Date.AddDays(-15),
                    CoveragePercentage = 78,
                    Status = "Reviewed",
                    SubmittedAtUtc = DateTime.UtcNow.AddDays(-12),
                    ReviewedAtUtc = DateTime.UtcNow.AddDays(-10),
                    Remarks = "Science lab experiments completed; quarterly revision underway."
                };
                context.TeacherForms.Add(tf4);
            }

            await context.SaveChangesAsync();
        }

        logger.LogInformation("Phase 4 Assessment Templates & Teacher Forms seeded successfully!");

        // Phase 5 Seeding
        await SeedPhase5AssignmentsAndExecutionAsync(context, userManager, logger, seedDemoTransactions);
    }

    private static async Task SeedPhase5AssignmentsAndExecutionAsync(
        EduScopeDbContext context,
        UserManager<ApplicationUser> userManager,
        ILogger logger,
        bool seedDemoTransactions)
    {
        if (!seedDemoTransactions) return;
        var tenant = await context.Tenants.IgnoreQueryFilters().FirstOrDefaultAsync(t => t.Code == "greenfield");
        if (tenant == null) return;

        var school = await context.Schools.IgnoreQueryFilters().FirstOrDefaultAsync(s => s.TenantId == tenant.Id);
        var branch = await context.Branches.IgnoreQueryFilters().FirstOrDefaultAsync(b => b.TenantId == tenant.Id);
        if (school == null || branch == null) return;

        if (!await context.AssignmentPlans.IgnoreQueryFilters().AnyAsync(p => p.TenantId == tenant.Id))
        {
            logger.LogInformation("Seeding Phase 5 Assignment Plans and recurring schedules...");

            var sana = await userManager.FindByEmailAsync("sana@greenfield.edu.pk");
            var usman = await userManager.FindByEmailAsync("usman@greenfield.edu.pk");
            var ayesha = await userManager.FindByEmailAsync("ayesha@greenfield.edu.pk");
            var hina = await userManager.FindByEmailAsync("hina@greenfield.edu.pk");
            var nadia = await userManager.FindByEmailAsync("nadia@greenfield.edu.pk");

            var obsTemplate = await context.AssessmentTemplates.IgnoreQueryFilters().Include(t => t.Versions).FirstOrDefaultAsync(t => t.Code == "TMP-101" && t.TenantId == tenant.Id);
            var nbTemplate = await context.AssessmentTemplates.IgnoreQueryFilters().Include(t => t.Versions).FirstOrDefaultAsync(t => t.Code == "TMP-102" && t.TenantId == tenant.Id);

            var session = await context.AcademicSessions.IgnoreQueryFilters().FirstOrDefaultAsync(s => s.BranchId == branch.Id && s.IsCurrent);
            var grade7 = await context.GradeClasses.IgnoreQueryFilters().FirstOrDefaultAsync(g => g.BranchId == branch.Id && g.Name.Contains("7"));
            var sec7A = await context.ClassSections.IgnoreQueryFilters().FirstOrDefaultAsync(s => s.BranchId == branch.Id && s.SectionName.Contains("A"));
            var engSub = await context.SubjectMasters.IgnoreQueryFilters().FirstOrDefaultAsync(s => s.BranchId == branch.Id && s.Name.Contains("English"));

            var obsVerId = obsTemplate?.CurrentPublishedVersionId ?? obsTemplate?.Versions.FirstOrDefault()?.Id ?? Guid.Empty;
            var nbVerId = nbTemplate?.CurrentPublishedVersionId ?? nbTemplate?.Versions.FirstOrDefault()?.Id ?? Guid.Empty;

            if (sana != null && obsTemplate != null && obsVerId != Guid.Empty)
            {
                var plan1 = new AssignmentPlan
                {
                    TenantId = tenant.Id,
                    SchoolId = school.Id,
                    BranchId = branch.Id,
                    Title = "Weekly English Classroom Observations",
                    Instructions = "Evaluate teaching methodology, lesson pacing, and student engagement using TMP-101 rubric.",
                    TemplateId = obsTemplate.Id,
                    AssigneeUserId = sana.Id,
                    TargetType = AssessmentTargetType.Teacher,
                    TargetTeacherUserId = ayesha?.Id,
                    AcademicSessionId = session?.Id,
                    GradeClassId = grade7?.Id,
                    ClassSectionId = sec7A?.Id,
                    SubjectId = engSub?.Id,
                    ScopeDescription = "Grade 7-A · English",
                    ExecutionMode = "Single",
                    Frequency = RecurrenceFrequency.Weekly,
                    DueDaysOffset = 2,
                    Priority = "Normal",
                    Status = "Active",
                    StartDate = DateTime.UtcNow.Date.AddDays(-14),
                    LastOccurrenceDate = DateTime.UtcNow.Date,
                    NextOccurrenceDate = DateTime.UtcNow.Date.AddDays(7)
                };
                context.AssignmentPlans.Add(plan1);
                await context.SaveChangesAsync();

                var t1 = await context.TaskOccurrences.IgnoreQueryFilters().FirstOrDefaultAsync(t => t.IdempotencyKey == $"INIT_TASK_1_{tenant.Id}");
                if (t1 != null)
                {
                    t1.AssignmentPlanId = plan1.Id;
                    t1.SupervisorUserId = nadia?.Id;
                }
            }

            if (sana != null && nbTemplate != null && nbVerId != Guid.Empty)
            {
                var plan2 = new AssignmentPlan
                {
                    TenantId = tenant.Id,
                    SchoolId = school.Id,
                    BranchId = branch.Id,
                    Title = "Monthly Student Notebook Inspection",
                    Instructions = "Check notebook maintenance, teacher corrections, neatness, and syllabus alignment.",
                    TemplateId = nbTemplate.Id,
                    AssigneeUserId = sana.Id,
                    TargetType = AssessmentTargetType.Student,
                    AcademicSessionId = session?.Id,
                    GradeClassId = grade7?.Id,
                    ClassSectionId = sec7A?.Id,
                    SubjectId = engSub?.Id,
                    ScopeDescription = "Grade 7-A · English",
                    ExecutionMode = "PerStudent",
                    Frequency = RecurrenceFrequency.Monthly,
                    DueDaysOffset = 3,
                    Priority = "Normal",
                    Status = "Active",
                    StartDate = DateTime.UtcNow.Date.AddDays(-7),
                    LastOccurrenceDate = DateTime.UtcNow.Date.AddDays(1),
                    NextOccurrenceDate = DateTime.UtcNow.Date.AddDays(20)
                };
                context.AssignmentPlans.Add(plan2);
                await context.SaveChangesAsync();

                var t2 = await context.TaskOccurrences.IgnoreQueryFilters().FirstOrDefaultAsync(t => t.IdempotencyKey == $"INIT_TASK_2_{tenant.Id}");
                if (t2 != null)
                {
                    t2.AssignmentPlanId = plan2.Id;
                    t2.SupervisorUserId = nadia?.Id;
                    t2.ExecutionMode = "PerStudent";
                }
            }

            if (usman != null && obsTemplate != null && obsVerId != Guid.Empty)
            {
                var plan3 = new AssignmentPlan
                {
                    TenantId = tenant.Id,
                    SchoolId = school.Id,
                    BranchId = branch.Id,
                    Title = "Daily Science Lesson Plan Verification",
                    Instructions = "Daily check of lesson plan preparation and lab equipment readiness.",
                    TemplateId = obsTemplate.Id,
                    AssigneeUserId = usman.Id,
                    TargetType = AssessmentTargetType.Teacher,
                    TargetTeacherUserId = hina?.Id,
                    ScopeDescription = "Grade 6-A · Science",
                    ExecutionMode = "Single",
                    Frequency = RecurrenceFrequency.Daily,
                    DueDaysOffset = 1,
                    Priority = "Normal",
                    Status = "Active",
                    StartDate = DateTime.UtcNow.Date.AddDays(-20),
                    LastOccurrenceDate = DateTime.UtcNow.Date.AddDays(-3),
                    NextOccurrenceDate = DateTime.UtcNow.Date.AddDays(1)
                };
                context.AssignmentPlans.Add(plan3);
                await context.SaveChangesAsync();

                var t3 = await context.TaskOccurrences.IgnoreQueryFilters().FirstOrDefaultAsync(t => t.IdempotencyKey == $"INIT_TASK_3_{tenant.Id}");
                if (t3 != null)
                {
                    t3.AssignmentPlanId = plan3.Id;
                    t3.SupervisorUserId = nadia?.Id;
                }
            }

            await context.SaveChangesAsync();
        }

        // Seed AssessmentInstances for existing task occurrences if not present
        var existingOccurrences = await context.TaskOccurrences.IgnoreQueryFilters()
            .Include(t => t.TemplateVersion)
                .ThenInclude(v => v!.Criteria)
            .Where(t => t.TenantId == tenant.Id)
            .ToListAsync();

        foreach (var occ in existingOccurrences)
        {
            var instExists = await context.AssessmentInstances.IgnoreQueryFilters().AnyAsync(a => a.TaskOccurrenceId == occ.Id);
            if (!instExists && occ.TemplateVersion != null)
            {
                var inst = new AssessmentInstance
                {
                    TenantId = occ.TenantId,
                    SchoolId = occ.SchoolId,
                    BranchId = occ.BranchId,
                    TaskOccurrenceId = occ.Id,
                    TemplateVersionId = occ.TemplateVersionId,
                    TargetId = occ.TargetId ?? occ.Id,
                    TargetType = occ.TargetType,
                    TargetDisplayName = occ.TargetName,
                    EvaluatorUserId = occ.AssigneeUserId,
                    AcademicSessionId = occ.AcademicSessionId,
                    ClassSectionId = occ.ClassSectionId,
                    SubjectId = occ.SubjectId,
                    EvaluatorRemarks = occ.Remarks
                };

                if (occ.Status == TaskOccurrenceStatus.Approved)
                {
                    inst.Status = AssessmentStatus.Approved;
                    inst.NormalizedPercentage = occ.ScorePercentage ?? 90;
                    inst.SubmittedAtUtc = DateTime.UtcNow.AddDays(-2);
                    inst.ReviewedAtUtc = DateTime.UtcNow.AddDays(-1);
                    inst.ReviewRemarks = "Approved with commendation.";
                }
                else if (occ.Status == TaskOccurrenceStatus.InProgress)
                {
                    inst.Status = AssessmentStatus.Draft;
                    inst.NormalizedPercentage = occ.ScorePercentage;
                }
                else
                {
                    inst.Status = AssessmentStatus.Draft;
                }

                // Add sample responses for criteria
                foreach (var c in occ.TemplateVersion.Criteria)
                {
                    var resp = new AssessmentResponse
                    {
                        CriterionId = c.Id,
                        TenantId = occ.TenantId
                    };
                    if (c.Code == "C1")
                    {
                        resp.StringValue = "Yes";
                        resp.NumericScore = 1;
                    }
                    else if (c.Code == "C3")
                    {
                        resp.StringValue = "4";
                        resp.NumericScore = 4;
                    }
                    else if (c.Code == "C7")
                    {
                        resp.StringValue = "4";
                        resp.NumericScore = 4;
                    }
                    inst.Responses.Add(resp);
                }

                context.AssessmentInstances.Add(inst);
            }
        }

        // Seed a sample Submitted assessment for supervisor review queue
        var nadiaReviewer = await userManager.FindByEmailAsync("nadia@greenfield.edu.pk");
        var sanaReviewee = await userManager.FindByEmailAsync("sana@greenfield.edu.pk");
        var obsTpl = await context.AssessmentTemplates.IgnoreQueryFilters().Include(t => t.Versions).FirstOrDefaultAsync(t => t.Code == "TMP-101" && t.TenantId == tenant.Id);
        var tplVer = obsTpl?.Versions.FirstOrDefault();

        if (nadiaReviewer != null && sanaReviewee != null && tplVer != null)
        {
            var hasPendingReview = await context.AssessmentInstances.IgnoreQueryFilters().AnyAsync(a => a.TenantId == tenant.Id && a.Status == AssessmentStatus.Submitted);
            if (!hasPendingReview)
            {
                var reviewOcc = new TaskOccurrence
                {
                    TenantId = tenant.Id,
                    SchoolId = school.Id,
                    BranchId = branch.Id,
                    TemplateVersionId = tplVer.Id,
                    AssigneeUserId = sanaReviewee.Id,
                    AssigneeName = "Sana Fatima",
                    SupervisorUserId = nadiaReviewer.Id,
                    Title = "Classroom Observation - Physics Lab",
                    TargetName = "Bilal Ahmed",
                    TargetType = AssessmentTargetType.Teacher,
                    GradeName = "Grade 8-B",
                    SubjectName = "Physics",
                    ScheduledDate = DateTime.UtcNow.Date.AddDays(-2),
                    DueDate = DateTime.UtcNow.Date.AddDays(-1),
                    Status = TaskOccurrenceStatus.Submitted,
                    ScorePercentage = 84.0m,
                    Remarks = "Good demonstration of practical optics; class participation was active.",
                    IdempotencyKey = $"REVIEW_SAMPLE_TASK_{tenant.Id}"
                };
                context.TaskOccurrences.Add(reviewOcc);
                await context.SaveChangesAsync();

                var reviewInst = new AssessmentInstance
                {
                    TenantId = tenant.Id,
                    SchoolId = school.Id,
                    BranchId = branch.Id,
                    TaskOccurrenceId = reviewOcc.Id,
                    TemplateVersionId = tplVer.Id,
                    TargetId = Guid.NewGuid(),
                    TargetType = AssessmentTargetType.Teacher,
                    TargetDisplayName = "Bilal Ahmed",
                    EvaluatorUserId = sanaReviewee.Id,
                    Status = AssessmentStatus.Submitted,
                    NormalizedPercentage = 84.0m,
                    SubmittedAtUtc = DateTime.UtcNow.AddHours(-18),
                    EvaluatorRemarks = "Interactive lab work; students successfully conducted lens focal length experiments."
                };
                context.AssessmentInstances.Add(reviewInst);
                await context.SaveChangesAsync();
            }
        }

        await context.SaveChangesAsync();
        logger.LogInformation("Phase 5 Coordinator Assignments & Execution data seeded successfully!");
    }
}

