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

            var myTaskAgg = (await myTasksQuery
                .GroupBy(_ => 1)
                .Select(g => new
                {
                    Total = g.Count(),
                    ActionRequired = g.Count(t => t.Status == TaskOccurrenceStatus.Scheduled ||
                                                  t.Status == TaskOccurrenceStatus.InProgress ||
                                                  t.Status == TaskOccurrenceStatus.Returned),
                    DueToday = g.Count(t => t.DueDate >= today && t.DueDate < today.AddDays(1) &&
                                            (t.Status == TaskOccurrenceStatus.Scheduled ||
                                             t.Status == TaskOccurrenceStatus.InProgress ||
                                             t.Status == TaskOccurrenceStatus.Returned)),
                    Returned = g.Count(t => t.Status == TaskOccurrenceStatus.Returned),
                    Completed = g.Count(t => t.Status == TaskOccurrenceStatus.Submitted ||
                                             t.Status == TaskOccurrenceStatus.UnderReview ||
                                             t.Status == TaskOccurrenceStatus.Approved),
                    Upcoming = g.Count(t => t.DueDate >= today.AddDays(1) &&
                                            (t.Status == TaskOccurrenceStatus.Scheduled || t.Status == TaskOccurrenceStatus.InProgress))
                })
                .ToListAsync(ct))
                .FirstOrDefault();

            bool hasMyTasks = (myTaskAgg?.Total ?? 0) > 0;

            if (isCoordinator || isSeniorCoordinator || isHod || hasMyTasks)
            {
                coordinatorMetrics = new CoordinatorDashboardMetricsDto(
                    myTaskAgg?.ActionRequired ?? 0,
                    myTaskAgg?.DueToday ?? 0,
                    myTaskAgg?.Returned ?? 0,
                    myTaskAgg?.Completed ?? 0,
                    myTaskAgg?.Upcoming ?? 0
                );

                // Active actionable tasks only
                var taskItems = hasMyTasks
                    ? await myTasksQuery
                        .Where(t => t.Status == TaskOccurrenceStatus.Scheduled ||
                                    t.Status == TaskOccurrenceStatus.InProgress ||
                                    t.Status == TaskOccurrenceStatus.Returned)
                        .OrderBy(t => t.DueDate)
                        .Take(5)
                        .Select(t => new
                        {
                            t.Id,
                            t.IdempotencyKey,
                            t.Title,
                            t.TargetName,
                            t.TargetType,
                            t.GradeName,
                            t.SubjectName,
                            t.DueDate,
                            t.Status,
                            t.Priority
                        })
                        .ToListAsync(ct)
                    : [];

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

            bool filterPrincipalTier = !isPlatformAdmin && !isOwner && (isPrincipal || _tenantContext.HasRole(SystemRole.AcademicHead)) &&
                                       !isSeniorCoordinator && !isHod;
            bool filterTier1 = !isPlatformAdmin && !isOwner && !isPrincipal && !_tenantContext.HasRole(SystemRole.AcademicHead) &&
                               (isSeniorCoordinator || isHod);

            var instAgg = (await instanceScopeQuery
                .GroupBy(_ => 1)
                .Select(g => new
                {
                    PendingReviews = g.Count(a =>
                        (a.Status == AssessmentStatus.Submitted || a.Status == AssessmentStatus.UnderReview) &&
                        (!filterPrincipalTier || a.RequiredApprovalTiers <= 1 || a.CurrentApprovalTier >= 2) &&
                        (!filterTier1 || a.RequiredApprovalTiers <= 1 || a.CurrentApprovalTier == 1)),
                    ApprovedAssessments = g.Count(a => a.Status == AssessmentStatus.Approved)
                })
                .ToListAsync(ct))
                .FirstOrDefault();

            var taskAgg = (await taskScopeQuery
                .GroupBy(_ => 1)
                .Select(g => new
                {
                    OverdueTasks = g.Count(t => t.DueDate < today &&
                                                t.Status != TaskOccurrenceStatus.Approved &&
                                                t.Status != TaskOccurrenceStatus.Cancelled &&
                                                t.Status != TaskOccurrenceStatus.Submitted &&
                                                t.Status != TaskOccurrenceStatus.UnderReview),
                    SubmittedTasks = g.Count(t => t.Status == TaskOccurrenceStatus.Submitted || t.Status == TaskOccurrenceStatus.UnderReview)
                })
                .ToListAsync(ct))
                .FirstOrDefault();

            principalMetrics = new PrincipalDashboardMetricsDto(
                instAgg?.PendingReviews ?? 0,
                taskAgg?.OverdueTasks ?? 0,
                taskAgg?.SubmittedTasks ?? 0,
                instAgg?.ApprovedAssessments ?? 0
            );

            // Fetch recent assessment activity
            var recentInstances = await instanceScopeQuery
                .Where(a => a.Status != AssessmentStatus.Draft)
                .OrderByDescending(a => a.LastModifiedAtUtc ?? a.SubmittedAtUtc ?? a.CreatedAtUtc)
                .Take(5)
                .Select(a => new
                {
                    a.Id,
                    TaskTitle = a.TaskOccurrence != null ? a.TaskOccurrence.Title : null,
                    TemplateName = a.TaskOccurrence != null && a.TaskOccurrence.TemplateVersion != null && a.TaskOccurrence.TemplateVersion.Template != null
                        ? a.TaskOccurrence.TemplateVersion.Template.Name
                        : null,
                    AssigneeName = a.TaskOccurrence != null ? a.TaskOccurrence.AssigneeName : null,
                    a.TargetDisplayName,
                    a.Status,
                    a.NormalizedPercentage,
                    a.LastModifiedAtUtc,
                    a.SubmittedAtUtc,
                    a.CreatedAtUtc
                })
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
                var actor = a.AssigneeName ?? "Coordinator";
                var title = a.TaskTitle ?? a.TemplateName ?? "Assessment";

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
