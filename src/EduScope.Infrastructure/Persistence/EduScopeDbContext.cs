using EduScope.Application.Common.Interfaces;
using EduScope.Domain.Common;
using EduScope.Domain.Entities.Academic;
using EduScope.Domain.Entities.Assessments;
using EduScope.Domain.Entities.Audit;
using EduScope.Domain.Entities.Identity;
using EduScope.Domain.Entities.Notifications;
using EduScope.Domain.Entities.Packages;
using EduScope.Domain.Entities.Quality;
using EduScope.Domain.Entities.Storage;
using EduScope.Domain.Entities.Subscriptions;
using EduScope.Domain.Entities.Tasks;
using EduScope.Domain.Entities.Templates;
using EduScope.Domain.Entities.Tenancy;
using EduScope.Domain.Enums;
using EduScope.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using System.Reflection;

namespace EduScope.Infrastructure.Persistence;

public class EduScopeDbContext : IdentityDbContext<ApplicationUser, ApplicationRole, Guid>
{
    private readonly ICurrentTenantContext? _tenantContext;

    public EduScopeDbContext(
        DbContextOptions<EduScopeDbContext> options,
        ICurrentTenantContext? tenantContext = null)
        : base(options)
    {
        _tenantContext = tenantContext;
    }

    // SaaS & Tenancy
    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<School> Schools => Set<School>();
    public DbSet<Branch> Branches => Set<Branch>();

    // Packages & Subscriptions
    public DbSet<Package> Packages => Set<Package>();
    public DbSet<PackageVersion> PackageVersions => Set<PackageVersion>();
    public DbSet<PackageLimit> PackageLimits => Set<PackageLimit>();
    public DbSet<PackageFeature> PackageFeatures => Set<PackageFeature>();
    public DbSet<OrganizationSubscription> Subscriptions => Set<OrganizationSubscription>();
    public DbSet<SubscriptionPeriod> SubscriptionPeriods => Set<SubscriptionPeriod>();
    public DbSet<EntitlementOverride> EntitlementOverrides => Set<EntitlementOverride>();
    public DbSet<UsageCounter> UsageCounters => Set<UsageCounter>();

    // Domain Identity & Scopes
    public DbSet<User> DomainUsers => Set<User>();
    public DbSet<UserTenantMembership> UserTenantMemberships => Set<UserTenantMembership>();
    public DbSet<UserScopeGrant> UserScopeGrants => Set<UserScopeGrant>();

    // Academic Structure
    public DbSet<AcademicSession> AcademicSessions => Set<AcademicSession>();
    public DbSet<AcademicTerm> AcademicTerms => Set<AcademicTerm>();
    public DbSet<GradeClass> GradeClasses => Set<GradeClass>();
    public DbSet<ClassSection> ClassSections => Set<ClassSection>();
    public DbSet<SubjectMaster> SubjectMasters => Set<SubjectMaster>();
    public DbSet<TeacherSubjectMapping> TeacherSubjectMappings => Set<TeacherSubjectMapping>();
    public DbSet<Student> Students => Set<Student>();
    public DbSet<StudentEnrollment> StudentEnrollments => Set<StudentEnrollment>();

    // Templates
    public DbSet<AssessmentTemplate> AssessmentTemplates => Set<AssessmentTemplate>();
    public DbSet<TemplateVersion> TemplateVersions => Set<TemplateVersion>();
    public DbSet<TemplateCriterion> TemplateCriteria => Set<TemplateCriterion>();

    // Tasks & Scheduling
    public DbSet<AssignmentPlan> AssignmentPlans => Set<AssignmentPlan>();
    public DbSet<TaskOccurrence> TaskOccurrences => Set<TaskOccurrence>();

    // Assessments
    public DbSet<AssessmentInstance> AssessmentInstances => Set<AssessmentInstance>();
    public DbSet<AssessmentResponse> AssessmentResponses => Set<AssessmentResponse>();
    public DbSet<AssessmentApprovalHistory> AssessmentApprovalHistories => Set<AssessmentApprovalHistory>();

    // Quality & Forms
    public DbSet<TeacherForm> TeacherForms => Set<TeacherForm>();
    public DbSet<TeacherFormResponse> TeacherFormResponses => Set<TeacherFormResponse>();
    public DbSet<ObservationRelease> ObservationReleases => Set<ObservationRelease>();
    public DbSet<CorrectiveAction> CorrectiveActions => Set<CorrectiveAction>();
    public DbSet<CorrectiveActionUpdate> CorrectiveActionUpdates => Set<CorrectiveActionUpdate>();
    public DbSet<CorrectiveActionHistory> CorrectiveActionHistories => Set<CorrectiveActionHistory>();

    // Storage
    public DbSet<FileAttachment> FileAttachments => Set<FileAttachment>();

    // Audit & Support Access
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<SupportSession> SupportSessions => Set<SupportSession>();

    // Notifications & Outbox
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<NotificationOutboxMessage> NotificationOutboxMessages => Set<NotificationOutboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Configure Tenancy & Constraints
        modelBuilder.Entity<Tenant>(b =>
        {
            b.HasIndex(t => t.Code).IsUnique();
            b.Property(t => t.Name).HasMaxLength(200).IsRequired();
            b.Property(t => t.Code).HasMaxLength(50).IsRequired();
        });

        modelBuilder.Entity<School>(b =>
        {
            b.HasIndex(s => new { s.TenantId, s.Code }).IsUnique();
            b.Property(s => s.Name).HasMaxLength(200).IsRequired();
            b.Property(s => s.Code).HasMaxLength(50).IsRequired();
            b.Property(s => s.ApprovalMode).HasDefaultValue(ApprovalMode.SingleTier);
            b.HasOne(s => s.Tenant)
                .WithMany(t => t.Schools)
                .HasForeignKey(s => s.TenantId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Branch>(b =>
        {
            b.HasIndex(br => new { br.TenantId, br.SchoolId, br.Code }).IsUnique();
            b.Property(br => br.Name).HasMaxLength(200).IsRequired();
            b.Property(br => br.Code).HasMaxLength(50).IsRequired();
            b.HasOne(br => br.School)
                .WithMany(s => s.Branches)
                .HasForeignKey(br => br.SchoolId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // Concurrency tokens
        modelBuilder.Entity<OrganizationSubscription>()
            .Property(s => s.RowVersion)
            .IsRowVersion();

        modelBuilder.Entity<TaskOccurrence>()
            .Property(t => t.RowVersion)
            .IsRowVersion();

        modelBuilder.Entity<AssessmentInstance>()
            .Property(a => a.RowVersion)
            .IsRowVersion();

        modelBuilder.Entity<TemplateVersion>()
            .Property(v => v.RowVersion)
            .IsRowVersion();

        modelBuilder.Entity<TeacherForm>()
            .Property(f => f.RowVersion)
            .IsRowVersion();

        modelBuilder.Entity<CorrectiveAction>(b =>
        {
            b.Property(a => a.RowVersion).IsRowVersion();
            b.Property(a => a.Title).HasMaxLength(250);
            b.Property(a => a.Description).HasMaxLength(2000);
            b.Property(a => a.ExpectedOutcome).HasMaxLength(2000);
            b.Property(a => a.AssignedToName).HasMaxLength(200);
            b.Property(a => a.CreatedByName).HasMaxLength(200);
            b.Property(a => a.VerifiedByName).HasMaxLength(200);
            b.Property(a => a.ClosureRemarks).HasMaxLength(2000);
            b.Property(a => a.LastReturnReason).HasMaxLength(2000);
            b.Property(a => a.LinkedItemReference).HasMaxLength(100);

            b.HasOne(a => a.AssessmentInstance)
                .WithMany()
                .HasForeignKey(a => a.AssessmentInstanceId)
                .OnDelete(DeleteBehavior.Restrict);

            b.HasOne(a => a.Criterion)
                .WithMany()
                .HasForeignKey(a => a.CriterionId)
                .OnDelete(DeleteBehavior.Restrict);

            b.HasIndex(a => new { a.TenantId, a.SchoolId, a.BranchId, a.Status });
            b.HasIndex(a => new { a.TenantId, a.AssignedToUserId, a.Status });
            b.HasIndex(a => new { a.TenantId, a.AssessmentInstanceId });
        });

        modelBuilder.Entity<CorrectiveActionUpdate>(b =>
        {
            b.Property(u => u.AuthorName).HasMaxLength(200);
            b.Property(u => u.AuthorRole).HasMaxLength(100);
            b.Property(u => u.Notes).HasMaxLength(2000);
            b.Property(u => u.EvidenceFileName).HasMaxLength(260);
            b.HasIndex(u => new { u.CorrectiveActionId, u.CreatedAtUtc });
            b.HasOne(u => u.CorrectiveAction)
                .WithMany(a => a.Updates)
                .HasForeignKey(u => u.CorrectiveActionId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<CorrectiveActionHistory>(b =>
        {
            b.Property(h => h.ActorName).HasMaxLength(200);
            b.Property(h => h.ActorRole).HasMaxLength(100);
            b.Property(h => h.EventType).HasMaxLength(60);
            b.Property(h => h.Remarks).HasMaxLength(2000);
            b.HasIndex(h => new { h.CorrectiveActionId, h.OccurredAtUtc });
            b.HasOne(h => h.CorrectiveAction)
                .WithMany(a => a.History)
                .HasForeignKey(h => h.CorrectiveActionId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // Idempotency constraint on task occurrences
        modelBuilder.Entity<TaskOccurrence>()
            .HasIndex(t => t.IdempotencyKey)
            .IsUnique();

        // Decimal Precision Specifications
        modelBuilder.Entity<PackageVersion>(b =>
        {
            b.Property(p => p.MonthlyPrice).HasPrecision(18, 2);
            b.Property(p => p.AnnualPrice).HasPrecision(18, 2);
        });

        modelBuilder.Entity<SubscriptionPeriod>(b =>
        {
            b.Property(p => p.AmountDue).HasPrecision(18, 2);
            b.Property(p => p.AmountPaid).HasPrecision(18, 2);
        });

        modelBuilder.Entity<TemplateCriterion>(b =>
        {
            b.Property(p => p.MinScore).HasPrecision(9, 2);
            b.Property(p => p.MaxScore).HasPrecision(9, 2);
            b.Property(p => p.Weight).HasPrecision(9, 2);
        });

        modelBuilder.Entity<TaskOccurrence>(b =>
        {
            b.Property(p => p.ScorePercentage).HasPrecision(5, 2);
            b.HasIndex(t => new { t.TenantId, t.SchoolId, t.BranchId, t.ScheduledDate })
                .HasDatabaseName("IX_TaskOccurrences_Tenant_School_Branch_ScheduledDate")
                .HasFilter("[IsDeleted] = 0")
                .IncludeProperties(t => new { t.Status, t.DueDate, t.AssigneeUserId, t.TargetType, t.AcademicSessionId, t.GradeClassId, t.ClassSectionId, t.SubjectId });
            b.HasIndex(t => new { t.TenantId, t.AssigneeUserId, t.Status, t.DueDate })
                .HasDatabaseName("IX_TaskOccurrences_Tenant_Assignee_Status_DueDate")
                .HasFilter("[IsDeleted] = 0");
        });

        modelBuilder.Entity<School>(b =>
        {
            b.Property(s => s.ObservationReleaseMode).HasDefaultValue(ObservationReleaseMode.AutoOnApproval);
        });

        modelBuilder.Entity<AssessmentInstance>(b =>
        {
            b.Property(p => p.RawScoreEarned).HasPrecision(9, 2);
            b.Property(p => p.MaxScorePossible).HasPrecision(9, 2);
            b.Property(p => p.NormalizedPercentage).HasPrecision(5, 2);
            b.Property(p => p.ApprovalPolicySnapshot).HasDefaultValue(ApprovalMode.SingleTier);
            b.Property(p => p.RequiredApprovalTiers).HasDefaultValue(1);
            b.Property(p => p.CurrentApprovalTier).HasDefaultValue(1);
            b.Property(p => p.IsReleased).HasDefaultValue(false);
            b.Property(p => p.TeacherReflectionNotes).HasMaxLength(2000);
            b.HasIndex(p => new { p.TenantId, p.TargetType, p.Status, p.IsReleased, p.TargetId });
            b.HasIndex(p => new { p.TenantId, p.SchoolId, p.BranchId, p.Status })
                .HasDatabaseName("IX_AssessmentInstances_Tenant_School_Branch_Status")
                .HasFilter("[IsDeleted] = 0")
                .IncludeProperties(p => new { p.TaskOccurrenceId, p.TargetType, p.TargetId, p.EvaluatorUserId, p.NormalizedPercentage, p.IsReleased, p.AcknowledgedAtUtc, p.SubmittedAtUtc, p.RequiredApprovalTiers, p.CurrentApprovalTier, p.AcademicSessionId, p.ClassSectionId, p.SubjectId });
            b.HasIndex(p => new { p.TenantId, p.EvaluatorUserId, p.Status })
                .HasDatabaseName("IX_AssessmentInstances_Tenant_Evaluator_Status")
                .HasFilter("[IsDeleted] = 0")
                .IncludeProperties(p => new { p.TaskOccurrenceId, p.SchoolId, p.BranchId, p.NormalizedPercentage, p.SubmittedAtUtc });
        });

        modelBuilder.Entity<AssessmentApprovalHistory>(b =>
        {
            b.HasIndex(h => new { h.AssessmentInstanceId, h.DecidedAtUtc });
            b.HasIndex(h => new { h.TenantId, h.Decision, h.NextStatus, h.DecidedAtUtc })
                .HasDatabaseName("IX_AssessmentApprovalHistories_Tenant_Decision_DecidedAtUtc")
                .IncludeProperties(h => new { h.AssessmentInstanceId });
            b.Property(h => h.ReviewerName).HasMaxLength(200);
            b.Property(h => h.ReviewerRole).HasMaxLength(100);
            b.HasOne(h => h.AssessmentInstance)
                .WithMany(a => a.ApprovalHistory)
                .HasForeignKey(h => h.AssessmentInstanceId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AssessmentResponse>(b =>
        {
            b.Property(p => p.NumericScore).HasPrecision(9, 2);
        });

        modelBuilder.Entity<Notification>(b =>
        {
            b.Property(n => n.Title).HasMaxLength(200).IsRequired();
            b.Property(n => n.Message).HasMaxLength(1000).IsRequired();
            b.Property(n => n.RelatedEntityType).HasMaxLength(64);
            b.Property(n => n.DestinationUrl).HasMaxLength(500);
            b.Property(n => n.EventKey).HasMaxLength(256).IsRequired();

            b.HasIndex(n => new { n.RecipientUserId, n.EventKey })
                .IsUnique()
                .HasFilter("[IsDeleted] = 0");

            b.HasIndex(n => new { n.TenantId, n.RecipientUserId, n.IsRead, n.CreatedAtUtc });
        });

        modelBuilder.Entity<NotificationOutboxMessage>(b =>
        {
            b.Property(m => m.Subject).HasMaxLength(200).IsRequired();
            b.Property(m => m.BodyText).HasMaxLength(4000).IsRequired();
            b.Property(m => m.DestinationPath).HasMaxLength(500);
            b.Property(m => m.EventKey).HasMaxLength(256).IsRequired();
            b.Property(m => m.LockedByInstance).HasMaxLength(128);
            b.Property(m => m.ProviderMessageId).HasMaxLength(200);
            b.Property(m => m.LastErrorSafe).HasMaxLength(500);
            b.Property(m => m.RowVersion).IsRowVersion();

            b.HasIndex(m => new { m.Channel, m.RecipientUserId, m.EventKey })
                .IsUnique()
                .HasFilter("[IsDeleted] = 0");

            b.HasIndex(m => new { m.Status, m.NextAttemptAtUtc, m.LockedUntilUtc });

            b.HasOne(m => m.Notification)
                .WithMany()
                .HasForeignKey(m => m.NotificationId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<TeacherFormResponse>(b =>
        {
            b.Property(p => p.NumericScore).HasPrecision(9, 2);
            b.HasOne(r => r.TeacherForm)
                .WithMany(f => f.Responses)
                .HasForeignKey(r => r.TeacherFormId)
                .OnDelete(DeleteBehavior.Cascade);
            b.HasOne(r => r.Criterion)
                .WithMany()
                .HasForeignKey(r => r.CriterionId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<TeacherForm>(b =>
        {
            b.Property(p => p.CoveragePercentage).HasPrecision(5, 2);
            b.HasOne(f => f.TemplateVersion)
                .WithMany()
                .HasForeignKey(f => f.TemplateVersionId)
                .OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(f => new { f.TenantId, f.SchoolId, f.BranchId, f.Status, f.DueDate })
                .HasDatabaseName("IX_TeacherForms_Tenant_School_Branch_Status_DueDate")
                .HasFilter("[IsDeleted] = 0")
                .IncludeProperties(f => new { f.TeacherUserId, f.FormDate, f.AcademicSessionId, f.CreatedAtUtc });
        });

        modelBuilder.Entity<UserScopeGrant>(b =>
        {
            b.HasIndex(g => new { g.TenantId, g.UserId, g.IsActive })
                .HasDatabaseName("IX_UserScopeGrants_Tenant_User_Active")
                .HasFilter("[IsDeleted] = 0")
                .IncludeProperties(g => new { g.SchoolId, g.BranchId, g.EffectiveFromUtc, g.EffectiveToUtc, g.Role });
        });

        modelBuilder.Entity<AcademicTerm>(b =>
        {
            b.Property(p => p.WeightagePercentage).HasPrecision(5, 2);
            b.HasOne(t => t.AcademicSession)
                .WithMany(s => s.Terms)
                .HasForeignKey(t => t.AcademicSessionId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // Rubric hierarchy configuration
        modelBuilder.Entity<TemplateCriterion>()
            .HasOne(c => c.Parent)
            .WithMany(p => p.Children)
            .HasForeignKey(c => c.ParentId)
            .OnDelete(DeleteBehavior.Restrict);

        // SQL Server cycle prevention
        modelBuilder.Entity<AssessmentInstance>(b =>
        {
            b.HasOne(a => a.TaskOccurrence)
                .WithMany(t => t.AssessmentInstances)
                .HasForeignKey(a => a.TaskOccurrenceId)
                .OnDelete(DeleteBehavior.Cascade);

            b.HasOne(a => a.TemplateVersion)
                .WithMany()
                .HasForeignKey(a => a.TemplateVersionId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<TaskOccurrence>(b =>
        {
            b.HasOne(t => t.AssignmentPlan)
                .WithMany(p => p.Occurrences)
                .HasForeignKey(t => t.AssignmentPlanId)
                .OnDelete(DeleteBehavior.SetNull);

            b.HasOne(t => t.TemplateVersion)
                .WithMany()
                .HasForeignKey(t => t.TemplateVersionId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<StudentEnrollment>(b =>
        {
            b.HasOne(e => e.Student)
                .WithMany(s => s.Enrollments)
                .HasForeignKey(e => e.StudentId)
                .OnDelete(DeleteBehavior.Cascade);

            b.HasOne(e => e.ClassSection)
                .WithMany(c => c.Enrollments)
                .HasForeignKey(e => e.ClassSectionId)
                .OnDelete(DeleteBehavior.Restrict);

            b.HasOne(e => e.AcademicSession)
                .WithMany()
                .HasForeignKey(e => e.AcademicSessionId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<TeacherSubjectMapping>(b =>
        {
            b.HasOne(m => m.AcademicSession)
                .WithMany()
                .HasForeignKey(m => m.AcademicSessionId)
                .OnDelete(DeleteBehavior.Restrict);

            b.HasOne(m => m.ClassSection)
                .WithMany()
                .HasForeignKey(m => m.ClassSectionId)
                .OnDelete(DeleteBehavior.Restrict);

            b.HasOne(m => m.Subject)
                .WithMany()
                .HasForeignKey(m => m.SubjectId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<FileAttachment>(b =>
        {
            b.Property(f => f.StorageProvider).HasMaxLength(32);
            b.Property(f => f.StorageKey).HasMaxLength(500);
            b.Property(f => f.Sha256Hash).HasMaxLength(64);
            b.Property(f => f.ParentEntityType).HasMaxLength(64);
            b.HasIndex(f => new { f.TenantId, f.ParentEntityType, f.ParentEntityId });
            b.HasIndex(f => new { f.TenantId, f.IsDeleted, f.CreatedAtUtc });
        });

        modelBuilder.Entity<AuditLog>(b =>
        {
            b.Property(a => a.UserEmail).HasMaxLength(256);
            b.Property(a => a.Action).HasMaxLength(128).IsRequired();
            b.Property(a => a.EntityType).HasMaxLength(128).IsRequired();
            b.Property(a => a.EntityId).HasMaxLength(128);
            b.Property(a => a.IpAddress).HasMaxLength(64);
            b.Property(a => a.UserAgent).HasMaxLength(500);
            b.Property(a => a.ActorRole).HasMaxLength(100);
            b.Property(a => a.Category).HasMaxLength(64);
            b.Property(a => a.Outcome).HasMaxLength(32);
            b.Property(a => a.Summary).HasMaxLength(500);
            b.Property(a => a.CorrelationId).HasMaxLength(128);

            b.HasIndex(a => new { a.TenantId, a.TimestampUtc });
            b.HasIndex(a => new { a.TenantId, a.SchoolId, a.TimestampUtc });
            b.HasIndex(a => new { a.TenantId, a.Category, a.TimestampUtc });
            b.HasIndex(a => new { a.EntityType, a.EntityId, a.TimestampUtc });
            b.HasIndex(a => new { a.UserId, a.TimestampUtc });
            b.HasIndex(a => a.SupportSessionId);
        });

        modelBuilder.Entity<SupportSession>(b =>
        {
            b.Property(s => s.PlatformAdminEmail).HasMaxLength(256).IsRequired();
            b.Property(s => s.Reason).HasMaxLength(500).IsRequired();
            b.Property(s => s.EndedByEmail).HasMaxLength(256);
            b.Property(s => s.IpAddress).HasMaxLength(64);
            b.Property(s => s.UserAgent).HasMaxLength(500);

            b.HasIndex(s => new { s.PlatformAdminUserId, s.Status, s.ExpiresAtUtc });
            b.HasIndex(s => new { s.TargetTenantId, s.StartedAtUtc });
        });

        modelBuilder.Entity<School>(b =>
        {
            b.Property(s => s.ContactEmail).HasMaxLength(200);
            b.Property(s => s.ContactPhone).HasMaxLength(50);
            b.Property(s => s.Address).HasMaxLength(500);
            b.Property(s => s.TimeZoneId).HasMaxLength(100);
            b.Property(s => s.WorkingDays).HasMaxLength(64);
            b.Property(s => s.HolidaysJson).HasMaxLength(4000);
            b.Property(s => s.EscalationRecipientRole).HasMaxLength(32);
        });

        // Global Query Filters for Tenancy and Soft Delete
        Guid currentTenantId = _tenantContext?.TenantId ?? Guid.Empty;
        bool isPlatformAdmin = _tenantContext?.IsPlatformAdmin ?? false;

        // Apply filters dynamically to all ITenantScopedEntity
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            if (typeof(ISoftDeletable).IsAssignableFrom(entityType.ClrType) &&
                typeof(ITenantScopedEntity).IsAssignableFrom(entityType.ClrType))
            {
                var method = typeof(EduScopeDbContext)
                    .GetMethod(nameof(ConfigureTenantAndSoftDeleteFilter), BindingFlags.NonPublic | BindingFlags.Static)?
                    .MakeGenericMethod(entityType.ClrType);

                method?.Invoke(null, new object[] { modelBuilder, this });
            }
            else if (typeof(ISoftDeletable).IsAssignableFrom(entityType.ClrType))
            {
                var method = typeof(EduScopeDbContext)
                    .GetMethod(nameof(ConfigureSoftDeleteFilter), BindingFlags.NonPublic | BindingFlags.Static)?
                    .MakeGenericMethod(entityType.ClrType);

                method?.Invoke(null, new object[] { modelBuilder });
            }
        }
    }

    private static void ConfigureTenantAndSoftDeleteFilter<TEntity>(ModelBuilder modelBuilder, EduScopeDbContext context)
        where TEntity : class, ITenantScopedEntity, ISoftDeletable
    {
        modelBuilder.Entity<TEntity>().HasQueryFilter(e =>
            !e.IsDeleted &&
            (context._tenantContext == null || context._tenantContext.IsPlatformAdmin || e.TenantId == context._tenantContext.TenantId));
    }

    private static void ConfigureSoftDeleteFilter<TEntity>(ModelBuilder modelBuilder)
        where TEntity : class, ISoftDeletable
    {
        modelBuilder.Entity<TEntity>().HasQueryFilter(e => !e.IsDeleted);
    }

    public override int SaveChanges()
    {
        EnforceAppendOnlyAuditLogs();
        EnforceReadOnlySupportSession();
        ApplyAuditTrailMetadata();
        return base.SaveChanges();
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        EnforceAppendOnlyAuditLogs();
        EnforceReadOnlySupportSession();
        ApplyAuditTrailMetadata();
        return base.SaveChangesAsync(cancellationToken);
    }

    private void EnforceReadOnlySupportSession()
    {
        if (_tenantContext == null || !_tenantContext.IsPlatformAdmin || !_tenantContext.SupportSessionId.HasValue)
            return;

        var hasTenantMutations = ChangeTracker.Entries<ITenantScopedEntity>()
            .Any(e => e.State == EntityState.Added || e.State == EntityState.Modified || e.State == EntityState.Deleted);

        if (!hasTenantMutations)
            return;

        var sessionId = _tenantContext.SupportSessionId.Value;
        var session = SupportSessions.AsNoTracking().FirstOrDefault(s => s.Id == sessionId);
        if (session == null || session.AccessMode == SupportAccessMode.ReadOnly)
        {
            throw new UnauthorizedAccessException("Read-only support mode is active. Tenant data mutations are prohibited.");
        }
    }

    private void EnforceAppendOnlyAuditLogs()
    {
        foreach (var entry in ChangeTracker.Entries<AuditLog>())
        {
            if (entry.State == EntityState.Modified || entry.State == EntityState.Deleted)
            {
                throw new InvalidOperationException("AuditLog records are append-only and cannot be modified or deleted.");
            }
        }
    }

    private void ApplyAuditTrailMetadata()
    {
        var now = DateTime.UtcNow;
        var user = _tenantContext?.UserEmail ?? "System";

        foreach (var entry in ChangeTracker.Entries<AuditableEntity>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedAtUtc = now;
                entry.Entity.CreatedBy = user;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.LastModifiedAtUtc = now;
                entry.Entity.LastModifiedBy = user;
            }
            else if (entry.State == EntityState.Deleted)
            {
                entry.State = EntityState.Modified;
                entry.Entity.IsDeleted = true;
                entry.Entity.DeletedAtUtc = now;
                entry.Entity.DeletedBy = user;
            }
        }
    }
}
