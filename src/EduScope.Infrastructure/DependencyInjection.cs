using EduScope.Application.Common.Interfaces;
using EduScope.Application.Interfaces;
using EduScope.Application.Services;
using EduScope.Infrastructure.Identity;
using EduScope.Infrastructure.Persistence;
using EduScope.Infrastructure.Services;
using EduScope.Infrastructure.Services.Notifications;
using EduScope.Infrastructure.Services.ReportingExport;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EduScope.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? "Server=.;Database=EduScopeDb;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true;";

        services.AddDbContext<EduScopeDbContext>(options =>
            options.UseSqlServer(connectionString, sql =>
            {
                sql.MigrationsAssembly(typeof(EduScopeDbContext).Assembly.FullName);
                sql.EnableRetryOnFailure(maxRetryCount: 3, maxRetryDelay: TimeSpan.FromSeconds(5), errorNumbersToAdd: null);
            }));

        services.AddIdentity<ApplicationUser, ApplicationRole>(options =>
        {
            options.Password.RequireDigit = false;
            options.Password.RequireLowercase = false;
            options.Password.RequireUppercase = false;
            options.Password.RequireNonAlphanumeric = false;
            options.Password.RequiredLength = 6;
            options.User.RequireUniqueEmail = true;
            options.Lockout.AllowedForNewUsers = true;
            options.Lockout.MaxFailedAccessAttempts = 10;
            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        })
        .AddEntityFrameworkStores<EduScopeDbContext>()
        .AddDefaultTokenProviders();

        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentTenantContext, CurrentTenantContext>();

        // Phase 2 Multi-Tenant SaaS & Entitlement Services
        services.AddScoped<IFeatureEntitlementService, FeatureEntitlementService>();
        services.AddScoped<ITenantService, TenantService>();
        services.AddScoped<ISchoolBranchService, SchoolBranchService>();
        services.AddScoped<IPackageService, PackageService>();
        services.AddScoped<ISubscriptionService, SubscriptionService>();

        // Phase 3 Academic Structure & Scope Services
        services.AddScoped<IAcademicStructureService, AcademicStructureService>();
        services.AddScoped<IStaffManagementService, StaffManagementService>();
        services.AddScoped<IStudentEnrollmentService, StudentEnrollmentService>();
        services.AddScoped<ICoordinatorScopeService, CoordinatorScopeService>();

        // Phase 4 Assessment Templates, Scoring & Teacher Forms
        services.AddScoped<ITemplateService, TemplateService>();
        services.AddScoped<ITeacherFormService, TeacherFormService>();

        // Phase 8.2 / 9.1 Evidence Files & Secure Storage
        services.Configure<Storage.StorageOptions>(configuration.GetSection(Storage.StorageOptions.SectionName));
        services.AddSingleton<IStorageProvider, Storage.LocalFileStorageProvider>();
        var malwareProvider = configuration.GetValue<string>($"{Storage.StorageOptions.SectionName}:MalwareScannerProvider");
        if (string.Equals(malwareProvider, "ClamAv", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<IFileMalwareScanner, Storage.ClamAvFileMalwareScanner>();
        }
        else
        {
            services.AddSingleton<IFileMalwareScanner, Storage.NoOpFileMalwareScanner>();
        }
        services.AddScoped<IFileStorageService, FileStorageService>();

        // Phase 5 Coordinator Task Assignments, Scheduling & Academic Assessment Execution
        services.AddScoped<ITaskRecurrenceService, TaskRecurrenceService>();
        services.AddScoped<IAssignmentPlanService, AssignmentPlanService>();
        services.AddScoped<IAssessmentExecutionService, AssessmentExecutionService>();
        services.AddScoped<IAssessmentReviewService, AssessmentReviewService>();
        services.AddScoped<IObservationService, ObservationService>();
        services.AddScoped<ICorrectiveActionService, CorrectiveActionService>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<ReportingService>();
        services.AddScoped<IReportingService>(sp => sp.GetRequiredService<ReportingService>());
        services.AddScoped<IReportExportService, ReportExportService>();

        // Phase 8.4 Comprehensive Audit Trail & Support Access
        services.AddScoped<IAuditService, AuditService>();
        services.AddScoped<ISupportAccessService, SupportAccessService>();

        // Phase 8.1 Notifications & Alert Dispatcher
        services.Configure<NotificationEmailOptions>(configuration.GetSection(NotificationEmailOptions.SectionName));
        services.Configure<NotificationBackgroundOptions>(configuration.GetSection(NotificationBackgroundOptions.SectionName));

        var emailEnabled = configuration.GetValue<bool>($"{NotificationEmailOptions.SectionName}:Enabled");
        var emailProvider = configuration.GetValue<string>($"{NotificationEmailOptions.SectionName}:Provider");
        if (emailEnabled && string.Equals(emailProvider, "Smtp", StringComparison.OrdinalIgnoreCase))
        {
            services.AddTransient<INotificationEmailSender, SmtpNotificationEmailSender>();
        }
        else
        {
            services.AddTransient<INotificationEmailSender, NoOpNotificationEmailSender>();
        }

        services.AddScoped<INotificationDispatcher, NotificationDispatcher>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<INotificationOutboxProcessor, NotificationOutboxProcessor>();
        services.AddScoped<INotificationReminderService, NotificationReminderService>();
        services.AddHostedService<NotificationBackgroundService>();

        return services;
    }
}
