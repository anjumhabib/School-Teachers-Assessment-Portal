using EduScope.Application.Common.Helpers;
using EduScope.Application.Common.Interfaces;
using EduScope.Application.Interfaces;
using EduScope.Contracts.Dashboard;
using EduScope.Domain.Entities.Assessments;
using EduScope.Domain.Entities.Tasks;
using EduScope.Domain.Enums;
using EduScope.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EduScope.Infrastructure.Services;

public partial class DashboardService : IDashboardService
{
    private readonly EduScopeDbContext _context;
    private readonly ICurrentTenantContext _tenantContext;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ReportingService _reportingService;
    private readonly ILogger<DashboardService> _logger;

    public DashboardService(
        EduScopeDbContext context,
        ICurrentTenantContext tenantContext,
        IHttpContextAccessor httpContextAccessor,
        IReportingService reportingService,
        ILogger<DashboardService> logger)
    {
        _context = context;
        _tenantContext = tenantContext;
        _httpContextAccessor = httpContextAccessor;
        _reportingService = reportingService as ReportingService
            ?? throw new InvalidOperationException("DashboardService requires ReportingService.");
        _logger = logger;
    }

    public async Task<DashboardSummaryDto> GetDashboardSummaryAsync(CancellationToken ct = default)
    {
        var role = "User";
        var isPlatformAdmin = _tenantContext.IsPlatformAdmin;
        var isOwner = _tenantContext.HasRole(SystemRole.Owner);
        var isPrincipal = _tenantContext.HasRole(SystemRole.Principal) || _tenantContext.HasRole(SystemRole.AcademicHead);
        var isSeniorCoordinator = _tenantContext.HasRole(SystemRole.SeniorCoordinator);
        var isCoordinator = _tenantContext.HasRole(SystemRole.Coordinator);
        var isHod = _tenantContext.HasRole(SystemRole.HOD);
        var isTeacher = _tenantContext.HasRole(SystemRole.Teacher);
        var isSchoolAdmin = _tenantContext.HasRole(SystemRole.SchoolAdmin);

        if (isPlatformAdmin) role = "PlatformAdmin";
        else if (isOwner) role = "Owner";
        else if (isPrincipal) role = "Principal";
        else if (isSeniorCoordinator) role = "SeniorCoordinator";
        else if (isCoordinator) role = "Coordinator";
        else if (isHod) role = "HOD";
        else if (isTeacher) role = "Teacher";
        else if (isSchoolAdmin) role = "SchoolAdmin";

        var userName = _tenantContext.UserEmail ?? "User";
        var schoolName = "EduScope School";
        var branchName = "Main Campus";

        // Try to resolve school and branch display names
        if (_tenantContext.ActiveBranchId.HasValue)
        {
            var branch = await _context.Branches
                .Include(b => b.School)
                .AsNoTracking()
                .FirstOrDefaultAsync(b => b.Id == _tenantContext.ActiveBranchId.Value, ct);

            if (branch != null)
            {
                branchName = branch.Name;
                if (branch.School != null)
                {
                    schoolName = branch.School.Name;
                }
            }
        }
        else if (_tenantContext.SchoolId.HasValue)
        {
            var school = await _context.Schools
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == _tenantContext.SchoolId.Value, ct);

            if (school != null)
            {
                schoolName = school.Name;
            }
        }

        var today = SchoolDateTimeHelper.GetLocalToday();

        // 1. Coordinator Metrics & Tasks (evaluated if coordinator, senior coordinator, teacher, or user has assigned tasks)
        CoordinatorDashboardMetricsDto? coordinatorMetrics = null;
        var activeTasks = new List<DashboardTaskItemDto>();

        if (_tenantContext.UserId.HasValue)
        {
            var myTasksQuery = _context.TaskOccurrences
                .AsNoTracking()
                .Where(t => t.AssigneeUserId == _tenantContext.UserId.Value);

            var hasMyTasks = await myTasksQuery.AnyAsync(ct);

            if (isCoordinator || isSeniorCoordinator || isHod || hasMyTasks)
            {
                var actionRequiredCount = await myTasksQuery.CountAsync(
                    t => t.Status == TaskOccurrenceStatus.Scheduled ||
                         t.Status == TaskOccurrenceStatus.InProgress ||
                         t.Status == TaskOccurrenceStatus.Returned, ct);

                // Only actionable tasks due today (exclude approved, cancelled, submitted, under review)
                var dueTodayCount = await myTasksQuery.CountAsync(
                    t => t.DueDate.Date == today &&
                         (t.Status == TaskOccurrenceStatus.Scheduled ||
                          t.Status == TaskOccurrenceStatus.InProgress ||
                          t.Status == TaskOccurrenceStatus.Returned), ct);

                var returnedCount = await myTasksQuery.CountAsync(
                    t => t.Status == TaskOccurrenceStatus.Returned, ct);

                var completedCount = await myTasksQuery.CountAsync(
                    t => t.Status == TaskOccurrenceStatus.Submitted ||
                         t.Status == TaskOccurrenceStatus.UnderReview ||
                         t.Status == TaskOccurrenceStatus.Approved, ct);

                var upcomingCount = await myTasksQuery.CountAsync(
                    t => t.DueDate.Date > today &&
                         (t.Status == TaskOccurrenceStatus.Scheduled || t.Status == TaskOccurrenceStatus.InProgress), ct);

                coordinatorMetrics = new CoordinatorDashboardMetricsDto(
                    actionRequiredCount,
                    dueTodayCount,
                    returnedCount,
                    completedCount,
                    upcomingCount
                );

                // Active actionable tasks only
                var taskItems = await myTasksQuery
                    .Where(t => t.Status == TaskOccurrenceStatus.Scheduled ||
                                t.Status == TaskOccurrenceStatus.InProgress ||
                                t.Status == TaskOccurrenceStatus.Returned)
                    .OrderBy(t => t.DueDate)
                    .Take(5)
                    .ToListAsync(ct);

                activeTasks = taskItems.Select(t => new DashboardTaskItemDto(
                    t.Id.ToString(),
                    string.IsNullOrEmpty(t.IdempotencyKey) ? t.Id.ToString() : t.IdempotencyKey,
                    t.Title,
                    t.TargetName,
                    t.TargetType.ToString(),
                    t.GradeName,
                    t.SubjectName,
                    t.DueDate,
                    t.Status.ToString(),
                    t.DueDate.Date == today,
                    t.DueDate.Date < today,
                    t.Priority
                )).ToList();
            }
        }

        // 2. Principal / Supervisor Metrics & Activity
        PrincipalDashboardMetricsDto? principalMetrics = null;
        var recentActivity = new List<DashboardActivityItemDto>();

        var isSupervisor = isPlatformAdmin || isOwner || isPrincipal || isSeniorCoordinator || isHod || isSchoolAdmin;
        if (isSupervisor && !(isPlatformAdmin && _tenantContext.TenantId == Guid.Empty))
        {
            var taskScopeQuery = _context.TaskOccurrences.AsNoTracking()
                .Where(t => t.TenantId == _tenantContext.TenantId);
            var instanceScopeQuery = _context.AssessmentInstances.AsNoTracking()
                .Where(a => a.TenantId == _tenantContext.TenantId);

            if (!isPlatformAdmin && !isOwner)
            {
                if (isPrincipal && _tenantContext.SchoolId.HasValue)
                {
                    taskScopeQuery = taskScopeQuery.Where(t => t.SchoolId == _tenantContext.SchoolId.Value);
                    instanceScopeQuery = instanceScopeQuery.Where(a => a.SchoolId == _tenantContext.SchoolId.Value);
                }
                else if (_tenantContext.ActiveBranchId.HasValue)
                {
                    taskScopeQuery = taskScopeQuery.Where(t => t.BranchId == _tenantContext.ActiveBranchId.Value);
                    instanceScopeQuery = instanceScopeQuery.Where(a => a.BranchId == _tenantContext.ActiveBranchId.Value);
                }
            }

            var pendingQuery = instanceScopeQuery.Where(
                a => a.Status == AssessmentStatus.Submitted || a.Status == AssessmentStatus.UnderReview);

            // In Two-Tier mode, Principal-only / AcademicHead-only users see Tier 2 items (and Single-Tier items) as actionable pending reviews
            if (!isPlatformAdmin && !isOwner && (isPrincipal || _tenantContext.HasRole(SystemRole.AcademicHead)) &&
                !isSeniorCoordinator && !isHod)
            {
                pendingQuery = pendingQuery.Where(a => a.RequiredApprovalTiers <= 1 || a.CurrentApprovalTier >= 2);
            }
            else if (!isPlatformAdmin && !isOwner && !isPrincipal && !_tenantContext.HasRole(SystemRole.AcademicHead) &&
                     (isSeniorCoordinator || isHod))
            {
                pendingQuery = pendingQuery.Where(a => a.RequiredApprovalTiers <= 1 || a.CurrentApprovalTier == 1);
            }

            var pendingReviewsCount = await pendingQuery.CountAsync(ct);

            var overdueTasksCount = await taskScopeQuery.CountAsync(
                t => t.DueDate.Date < today &&
                     t.Status != TaskOccurrenceStatus.Approved &&
                     t.Status != TaskOccurrenceStatus.Cancelled &&
                     t.Status != TaskOccurrenceStatus.Submitted &&
                     t.Status != TaskOccurrenceStatus.UnderReview, ct);

            var submittedTasksCount = await taskScopeQuery.CountAsync(
                t => t.Status == TaskOccurrenceStatus.Submitted || t.Status == TaskOccurrenceStatus.UnderReview, ct);

            var approvedAssessmentsCount = await instanceScopeQuery.CountAsync(
                a => a.Status == AssessmentStatus.Approved, ct);

            principalMetrics = new PrincipalDashboardMetricsDto(
                pendingReviewsCount,
                overdueTasksCount,
                submittedTasksCount,
                approvedAssessmentsCount
            );

            // Fetch recent assessment activity
            var recentInstances = await instanceScopeQuery
                .Include(a => a.TaskOccurrence)
                    .ThenInclude(t => t!.TemplateVersion)
                        .ThenInclude(v => v!.Template)
                .Where(a => a.Status != AssessmentStatus.Draft)
                .OrderByDescending(a => a.LastModifiedAtUtc ?? a.SubmittedAtUtc ?? a.CreatedAtUtc)
                .Take(5)
                .ToListAsync(ct);

            recentActivity = recentInstances.Select(a =>
            {
                var actionType = a.Status switch
                {
                    AssessmentStatus.Approved => "Approved",
                    AssessmentStatus.Submitted => "Submitted",
                    AssessmentStatus.Returned => "Returned",
                    AssessmentStatus.UnderReview => "Under Review",
                    _ => "Updated"
                };

                var statusBadge = a.Status switch
                {
                    AssessmentStatus.Approved => "green",
                    AssessmentStatus.Submitted => "blue",
                    AssessmentStatus.Returned => "amber",
                    AssessmentStatus.UnderReview => "purple",
                    _ => "blue"
                };

                var ts = a.LastModifiedAtUtc ?? a.SubmittedAtUtc ?? a.CreatedAtUtc;
                var relative = GetRelativeTimeString(ts);
                var actor = a.TaskOccurrence?.AssigneeName ?? "Coordinator";
                var title = a.TaskOccurrence?.Title ?? a.TaskOccurrence?.TemplateVersion?.Template?.Name ?? "Assessment";

                return new DashboardActivityItemDto(
                    a.Id.ToString(),
                    title,
                    actor,
                    a.TargetDisplayName,
                    actionType,
                    statusBadge,
                    a.NormalizedPercentage,
                    ts,
                    relative
                );
            }).ToList();
        }

        return new DashboardSummaryDto(
            role,
            userName,
            schoolName,
            branchName,
            coordinatorMetrics,
            principalMetrics,
            activeTasks,
            recentActivity
        );
    }

    private static string GetRelativeTimeString(DateTime dt)
    {
        var span = DateTime.UtcNow - dt;
        if (span.TotalMinutes < 1) return "Just now";
        if (span.TotalMinutes < 60) return $"{(int)span.TotalMinutes}m ago";
        if (span.TotalHours < 24) return $"{(int)span.TotalHours}h ago";
        if (span.TotalDays < 2) return "Yesterday";
        if (span.TotalDays < 7) return $"{(int)span.TotalDays} days ago";
        return dt.ToString("MMM dd, yyyy");
    }
}
