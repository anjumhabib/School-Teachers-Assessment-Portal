using System.Linq.Expressions;
using EduScope.Application.Common.Helpers;
using EduScope.Application.Common.Interfaces;
using EduScope.Application.Interfaces;
using EduScope.Contracts.Common;
using EduScope.Contracts.Reports;
using EduScope.Domain.Entities.Assessments;
using EduScope.Domain.Entities.Quality;
using EduScope.Domain.Entities.Tasks;
using EduScope.Domain.Enums;
using EduScope.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace EduScope.Infrastructure.Services;

public class ReportingService : IReportingService
{
    private readonly EduScopeDbContext _context;
    private readonly ICurrentTenantContext _tenantContext;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public ReportingService(
        EduScopeDbContext context,
        ICurrentTenantContext tenantContext,
        IHttpContextAccessor httpContextAccessor)
    {
        _context = context;
        _tenantContext = tenantContext;
        _httpContextAccessor = httpContextAccessor;
    }

    private ReportingScopeResolver CreateResolver() =>
        new(_context, _tenantContext, _httpContextAccessor);

    public async Task<ReportFilterMetadataDto> GetFilterMetadataAsync(CancellationToken ct = default)
    {
        var scope = await CreateResolver().ResolveAsync(ct);
        return await GetFilterMetadataCoreAsync(scope, ct);
    }

    internal async Task<ReportFilterMetadataDto> GetFilterMetadataCoreAsync(
        ReportingScopeContext scope,
        CancellationToken ct = default)
    {

        if (scope.IsPlatformAdmin && scope.RequiresSupportContext)
        {
            return new ReportFilterMetadataDto
            {
                RequiresSupportContext = true,
                SupportContextMessage = "Select an organization or school support context before viewing school reports.",
                RoleDisplay = scope.RoleDisplay,
                DefaultDateFrom = SchoolDateTimeHelper.GetLocalToday().AddDays(-SchoolDateTimeHelper.GetLocalToday().Day + 1),
                DefaultDateTo = SchoolDateTimeHelper.GetLocalToday()
            };
        }

        var availableReports = BuildAvailableReports(scope);
        var defaultTz = ResolvePrimaryTimeZone(scope);
        var localToday = SchoolDateTimeHelper.GetLocalToday(defaultTz);
        var monthStart = new DateTime(localToday.Year, localToday.Month, 1);

        var metadata = new ReportFilterMetadataDto
        {
            RequiresSupportContext = false,
            RoleDisplay = scope.RoleDisplay,
            DefaultReportKey = availableReports.FirstOrDefault()?.Key ?? ReportTypes.AssessmentSummary,
            DefaultDateFrom = monthStart,
            DefaultDateTo = localToday,
            SchoolTimeZoneId = defaultTz,
            AvailableReports = availableReports,
            CanExportDocx = scope.CanExportDocx,
            CanExportPdf = scope.CanExportPdf,
            CanExportCsv = scope.CanExportCsv,
            Schools = scope.AuthorizedSchools
                .Select(s => new ReportLookupOptionDto { Id = s.Id, Name = s.Name, SecondaryLabel = s.Code })
                .ToList(),
            Branches = scope.AuthorizedBranches
                .Select(b => new ReportLookupOptionDto { Id = b.Id, Name = b.Name, ParentId = b.SchoolId, SecondaryLabel = b.Code })
                .ToList()
        };

        var branchIds = scope.AllowedBranchIds.ToList();
        if (branchIds.Count == 0)
            return metadata;

        // Academic sessions in authorized branches
        var sessions = await _context.AcademicSessions.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(s => s.TenantId == scope.TenantId && branchIds.Contains(s.BranchId) && !s.IsDeleted)
            .OrderByDescending(s => s.IsCurrent)
            .ThenByDescending(s => s.StartDate)
            .Select(s => new ReportLookupOptionDto
            {
                Id = s.Id,
                Name = s.Name,
                ParentId = s.BranchId,
                IsCurrent = s.IsCurrent,
                StartDate = s.StartDate,
                EndDate = s.EndDate
            })
            .ToListAsync(ct);
        metadata.AcademicSessions = sessions;

        // Grades, Sections, Subjects only needed for roles that can view Assessment/Coordinator/Observation/Student reports
        if (scope.HasSupervisoryOrOversightAccess || scope.IsCoordinatorOnly)
        {
            var gradesQuery = _context.GradeClasses.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(g => g.TenantId == scope.TenantId && branchIds.Contains(g.BranchId) && !g.IsDeleted);

            var grades = await gradesQuery
                .OrderBy(g => g.DisplayOrder)
                .ThenBy(g => g.Name)
                .Select(g => new ReportLookupOptionDto { Id = g.Id, Name = g.Name, ParentId = g.BranchId })
                .ToListAsync(ct);

            var sections = await _context.ClassSections.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(s => s.TenantId == scope.TenantId && branchIds.Contains(s.BranchId) && !s.IsDeleted)
                .OrderBy(s => s.SectionName)
                .Select(s => new ReportLookupOptionDto { Id = s.Id, Name = s.SectionName, ParentId = s.GradeClassId })
                .ToListAsync(ct);

            var subjects = await _context.SubjectMasters.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(s => s.TenantId == scope.TenantId && branchIds.Contains(s.BranchId) && !s.IsDeleted)
                .OrderBy(s => s.Name)
                .Select(s => new ReportLookupOptionDto { Id = s.Id, Name = s.Name, ParentId = s.BranchId, SecondaryLabel = s.Code })
                .ToListAsync(ct);

            // Narrow grade/subject dropdowns if user has granular grants (e.g., HOD restricted to English)
            if (scope.HasGranularAcademicConstraints)
            {
                var allowedGradeNames = scope.GrantConstraints
                    .Where(g => !string.IsNullOrEmpty(g.ScopedGradeLower))
                    .Select(g => g.ScopedGradeLower!)
                    .ToHashSet();
                var hasAnyUnrestrictedGrade = scope.GrantConstraints.Any(g => string.IsNullOrEmpty(g.ScopedGradeLower));
                if (!hasAnyUnrestrictedGrade && allowedGradeNames.Count > 0)
                {
                    grades = grades.Where(g => allowedGradeNames.Contains(g.Name.Trim().ToLowerInvariant())).ToList();
                    var allowedGradeIds = grades.Select(g => g.Id).ToHashSet();
                    sections = sections.Where(s => s.ParentId.HasValue && allowedGradeIds.Contains(s.ParentId.Value)).ToList();
                }

                var allowedSubjectNames = scope.GrantConstraints
                    .Where(g => !string.IsNullOrEmpty(g.ScopedSubjectLower))
                    .Select(g => g.ScopedSubjectLower!)
                    .ToHashSet();
                var hasAnyUnrestrictedSubject = scope.GrantConstraints.Any(g => string.IsNullOrEmpty(g.ScopedSubjectLower));
                if (!hasAnyUnrestrictedSubject && allowedSubjectNames.Count > 0)
                {
                    subjects = subjects.Where(s => allowedSubjectNames.Contains(s.Name.Trim().ToLowerInvariant())).ToList();
                }
            }

            metadata.Grades = grades;
            metadata.Sections = sections;
            metadata.Subjects = subjects;
        }

        // Staff lists restricted strictly to authorized scope
        var staffUsers = await _context.DomainUsers.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(u => !u.IsDeleted &&
                        u.TenantMemberships.Any(m => m.TenantId == scope.TenantId && !m.IsDeleted))
            .Select(u => new
            {
                u.Id,
                u.FullName,
                u.IsActive,
                PrimaryRole = u.TenantMemberships
                    .Where(m => m.TenantId == scope.TenantId && !m.IsDeleted)
                    .Select(m => m.PrimaryRole)
                    .FirstOrDefault(),
                BranchIds = u.ScopeGrants
                    .Where(g => g.TenantId == scope.TenantId && !g.IsDeleted && g.IsActive)
                    .Select(g => g.BranchId)
                    .ToList()
            })
            .OrderBy(u => u.FullName)
            .ToListAsync(ct);

        if (scope.IsCoordinatorOnly && !scope.HasSupervisoryOrOversightAccess)
        {
            metadata.Coordinators = staffUsers
                .Where(u => u.Id == scope.CurrentUserId)
                .Select(u => new ReportLookupOptionDto { Id = u.Id, Name = u.FullName })
                .ToList();
        }
        else if (scope.HasSupervisoryOrOversightAccess)
        {
            metadata.Coordinators = staffUsers
                .Where(u => (u.PrimaryRole == SystemRole.Coordinator ||
                             u.PrimaryRole == SystemRole.SeniorCoordinator ||
                             u.PrimaryRole == SystemRole.HOD) &&
                            (scope.IsOwnerOrOrgWide || u.BranchIds.Count == 0 || u.BranchIds.Any(b => scope.AllowedBranchIds.Contains(b))))
                .Select(u => new ReportLookupOptionDto
                {
                    Id = u.Id,
                    Name = u.IsActive ? u.FullName : $"{u.FullName} (Inactive)"
                })
                .ToList();
        }

        if (scope.IsTeacherOnly && !scope.HasSupervisoryOrOversightAccess)
        {
            metadata.Teachers = staffUsers
                .Where(u => u.Id == scope.CurrentUserId)
                .Select(u => new ReportLookupOptionDto { Id = u.Id, Name = u.FullName })
                .ToList();
        }
        else if (scope.HasSupervisoryOrOversightAccess)
        {
            metadata.Teachers = staffUsers
                .Where(u => u.PrimaryRole == SystemRole.Teacher &&
                            (scope.IsOwnerOrOrgWide || u.BranchIds.Count == 0 || u.BranchIds.Any(b => scope.AllowedBranchIds.Contains(b))))
                .Select(u => new ReportLookupOptionDto
                {
                    Id = u.Id,
                    Name = u.IsActive ? u.FullName : $"{u.FullName} (Inactive)"
                })
                .ToList();
        }

        if (!scope.HasSupervisoryOrOversightAccess)
        {
            metadata.StaffAssignees = staffUsers
                .Where(u => u.Id == scope.CurrentUserId)
                .Select(u => new ReportLookupOptionDto { Id = u.Id, Name = u.FullName })
                .ToList();
        }
        else
        {
            metadata.StaffAssignees = staffUsers
                .Where(u => scope.IsOwnerOrOrgWide || u.BranchIds.Count == 0 || u.BranchIds.Any(b => scope.AllowedBranchIds.Contains(b)))
                .Select(u => new ReportLookupOptionDto
                {
                    Id = u.Id,
                    Name = u.IsActive ? u.FullName : $"{u.FullName} (Inactive)"
                })
                .ToList();
        }

        return metadata;
    }

    // RPT-701-01: School Assessment Summary
    public Task<SchoolAssessmentSummaryReportDto> GetAssessmentSummaryAsync(
        ReportFilterRequest filter,
        CancellationToken ct = default)
        => GetAssessmentSummaryCoreAsync(filter, exportMaxRows: null, ct);

    internal Task<SchoolAssessmentSummaryReportDto> GetAssessmentSummaryForExportAsync(
        ReportFilterRequest filter,
        int maxRows,
        CancellationToken ct = default)
        => GetAssessmentSummaryCoreAsync(filter, exportMaxRows: maxRows, ct);

    private async Task<SchoolAssessmentSummaryReportDto> GetAssessmentSummaryCoreAsync(
        ReportFilterRequest filter,
        int? exportMaxRows,
        CancellationToken ct)
    {
        var scope = await ResolveAuthorizedScopeOrThrowAsync(ct);
        if (!scope.CanViewAssessmentSummary)
            throw new UnauthorizedAccessException("You are not authorized to view the School Assessment Summary report.");

        var normalized = await ValidateAndNormalizeFilterAsync(filter, scope, ct);
        var (occQuery, instQuery) = await BuildScopedAssessmentQueriesAsync(scope, normalized, targetTypeOverride: null, ct);

        bool hasInstanceNarrowingFilter = !string.IsNullOrWhiteSpace(normalized.Status) ||
                                          !string.IsNullOrWhiteSpace(normalized.Search);

        int scheduledTasksCount = 0;
        int cancelledTasksCount = 0;
        if (hasInstanceNarrowingFilter)
        {
            scheduledTasksCount = await instQuery.Select(a => a.TaskOccurrenceId).Distinct().CountAsync(ct);
        }
        else
        {
            var occCounts = (await occQuery
                .GroupBy(_ => 1)
                .Select(g => new
                {
                    Scheduled = g.Count(t => t.Status != TaskOccurrenceStatus.Cancelled),
                    Cancelled = g.Count(t => t.Status == TaskOccurrenceStatus.Cancelled)
                })
                .ToListAsync(ct))
                .FirstOrDefault();
            scheduledTasksCount = occCounts?.Scheduled ?? 0;
            cancelledTasksCount = occCounts?.Cancelled ?? 0;
        }

        var singleLocalToday = TryGetSingleBranchLocalToday(scope);

        var agg = (await instQuery
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Total = g.Count(),
                NotStarted = g.Count(a => a.Status == AssessmentStatus.Draft &&
                                          !a.Responses.Any() &&
                                          (a.EvaluatorRemarks == null || a.EvaluatorRemarks == "")),
                InProgress = g.Count(a => a.Status == AssessmentStatus.Draft &&
                                          (a.Responses.Any() || (a.EvaluatorRemarks != null && a.EvaluatorRemarks != ""))),
                AwaitingReview = g.Count(a => a.Status == AssessmentStatus.Submitted || a.Status == AssessmentStatus.UnderReview),
                Approved = g.Count(a => a.Status == AssessmentStatus.Approved),
                Returned = g.Count(a => a.Status == AssessmentStatus.Returned),
                ScoredCount = g.Count(a => a.Status == AssessmentStatus.Approved && a.NormalizedPercentage != null),
                ScoreSum = g.Where(a => a.Status == AssessmentStatus.Approved && a.NormalizedPercentage != null)
                            .Sum(a => a.NormalizedPercentage!.Value),
                Overdue = singleLocalToday.HasValue
                    ? g.Count(a => a.TaskOccurrence != null &&
                                   a.TaskOccurrence.Status != TaskOccurrenceStatus.Cancelled &&
                                   (a.Status == AssessmentStatus.Draft || a.Status == AssessmentStatus.Returned) &&
                                   a.TaskOccurrence.DueDate < singleLocalToday.Value)
                    : 0
            })
            .ToListAsync(ct))
            .FirstOrDefault();

        int overdueCount = singleLocalToday.HasValue
            ? (agg?.Overdue ?? 0)
            : (agg != null && agg.Total > 0
                ? await instQuery.CountAsync(BuildAssessmentOverdueExpression(scope), ct)
                : 0);

        int totalCount = agg?.Total ?? 0;
        int approvedCount = agg?.Approved ?? 0;

        // Sort & Page rows
        var sortedQuery = ApplyAssessmentSorting(instQuery, normalized.SortBy, normalized.SortDir);
        var paged = await ProjectAndPageAssessmentRowsAsync(sortedQuery, scope, normalized, includeDrillDown: !exportMaxRows.HasValue, exportMaxRows, ct, precomputedTotalCount: totalCount);

        return new SchoolAssessmentSummaryReportDto
        {
            Context = BuildContextInfo(
                ReportTypes.AssessmentSummary,
                "School Assessment Summary",
                "Cohort by Scheduled Date (school calendar date)",
                scope,
                normalized),
            Summary = new AssessmentSummaryKpisDto
            {
                ScheduledTasksCount = scheduledTasksCount,
                CancelledTasksCount = cancelledTasksCount,
                AssessmentCount = totalCount,
                NotStartedCount = agg?.NotStarted ?? 0,
                InProgressCount = agg?.InProgress ?? 0,
                AwaitingReviewCount = agg?.AwaitingReview ?? 0,
                ApprovedCount = approvedCount,
                ReturnedCount = agg?.Returned ?? 0,
                OverdueCount = overdueCount,
                CompletionRate = ReportingMetricsCalculator.ComputeCompletionRate(approvedCount, totalCount),
                ScoredAssessmentsCount = agg?.ScoredCount ?? 0,
                AverageApprovedScore = ReportingMetricsCalculator.ComputeWeightedAverageScore(agg?.ScoreSum ?? 0m, agg?.ScoredCount ?? 0)
            },
            Rows = paged
        };
    }

    // RPT-701-02: Coordinator Work Summary
    public Task<CoordinatorWorkloadReportDto> GetCoordinatorWorkloadAsync(
        ReportFilterRequest filter,
        CancellationToken ct = default)
        => GetCoordinatorWorkloadCoreAsync(filter, exportMaxRows: null, ct);

    internal Task<CoordinatorWorkloadReportDto> GetCoordinatorWorkloadForExportAsync(
        ReportFilterRequest filter,
        int maxRows,
        CancellationToken ct = default)
        => GetCoordinatorWorkloadCoreAsync(filter, exportMaxRows: maxRows, ct);

    internal Task<CoordinatorWorkloadReportDto> GetCoordinatorWorkloadForDashboardAsync(
        ReportingScopeContext scope,
        ReportFilterRequest normalized,
        ReportFilterRequest filter,
        CancellationToken ct = default)
        => GetCoordinatorWorkloadCoreAsync(filter, exportMaxRows: null, ct, scopeOverride: scope, normalizedOverride: normalized, forDashboard: true);

    private async Task<CoordinatorWorkloadReportDto> GetCoordinatorWorkloadCoreAsync(
        ReportFilterRequest filter,
        int? exportMaxRows,
        CancellationToken ct,
        ReportingScopeContext? scopeOverride = null,
        ReportFilterRequest? normalizedOverride = null,
        bool forDashboard = false)
    {
        var scope = scopeOverride ?? await ResolveAuthorizedScopeOrThrowAsync(ct);
        if (!scope.CanViewCoordinatorWorkload)
            throw new UnauthorizedAccessException("You are not authorized to view the Coordinator Work Summary report.");

        var normalized = normalizedOverride ?? await ValidateAndNormalizeFilterAsync(filter, scope, ct);

        // Enforce Coordinator own-work isolation
        if (scope.IsCoordinatorOnly && !scope.HasSupervisoryOrOversightAccess)
        {
            normalized.CoordinatorId = scope.CurrentUserId;
        }

        var (occQuery, instQuery) = await BuildScopedAssessmentQueriesAsync(scope, normalized, targetTypeOverride: null, ct);

        bool hasInstanceNarrowingFilter = !string.IsNullOrWhiteSpace(normalized.Status) ||
                                          !string.IsNullOrWhiteSpace(normalized.Search);

        // 1. Scheduled task count per coordinator
        var occByCoord = hasInstanceNarrowingFilter
            ? await instQuery
                .GroupBy(a => a.EvaluatorUserId)
                .Select(g => new { UserId = g.Key, TasksCount = g.Select(x => x.TaskOccurrenceId).Distinct().Count() })
                .ToDictionaryAsync(x => x.UserId, x => x.TasksCount, ct)
            : await occQuery
                .Where(t => t.Status != TaskOccurrenceStatus.Cancelled)
                .GroupBy(t => t.AssigneeUserId)
                .Select(g => new { UserId = g.Key, TasksCount = g.Count() })
                .ToDictionaryAsync(x => x.UserId, x => x.TasksCount, ct);

        // 2. Assessment instance status counts + overdue + turnaround + school/branch counts per coordinator
        var singleLocalToday = TryGetSingleBranchLocalToday(scope);
        var instStatsByBranch = await instQuery
            .GroupBy(a => new { a.EvaluatorUserId, a.SchoolId, a.BranchId })
            .Select(g => new
            {
                UserId = g.Key.EvaluatorUserId,
                g.Key.SchoolId,
                g.Key.BranchId,
                AssignedCount = g.Count(),
                NotStartedCount = g.Count(a => a.Status == AssessmentStatus.Draft &&
                                               !a.Responses.Any() &&
                                               (a.EvaluatorRemarks == null || a.EvaluatorRemarks == "")),
                InProgressCount = g.Count(a => a.Status == AssessmentStatus.Draft &&
                                               (a.Responses.Any() || (a.EvaluatorRemarks != null && a.EvaluatorRemarks != ""))),
                SubmittedCount = g.Count(a => a.Status == AssessmentStatus.Submitted || a.Status == AssessmentStatus.UnderReview),
                ApprovedCount = g.Count(a => a.Status == AssessmentStatus.Approved),
                ReturnedCount = g.Count(a => a.Status == AssessmentStatus.Returned),
                OverdueCount = singleLocalToday.HasValue
                    ? g.Count(a => a.TaskOccurrence != null &&
                                   a.TaskOccurrence.Status != TaskOccurrenceStatus.Cancelled &&
                                   (a.Status == AssessmentStatus.Draft || a.Status == AssessmentStatus.Returned) &&
                                   a.TaskOccurrence.DueDate < singleLocalToday.Value)
                    : 0,
                SubmittedWithTimesCount = !forDashboard
                    ? g.Count(a => a.SubmittedAtUtc != null && a.SubmittedAtUtc >= a.TaskOccurrence!.CreatedAtUtc)
                    : 0,
                TotalMinutes = !forDashboard
                    ? g.Where(a => a.SubmittedAtUtc != null && a.SubmittedAtUtc >= a.TaskOccurrence!.CreatedAtUtc)
                        .Sum(a => EF.Functions.DateDiffMinute(a.TaskOccurrence!.CreatedAtUtc, a.SubmittedAtUtc!.Value))
                    : 0
            })
            .ToListAsync(ct);

        var instStats = instStatsByBranch
            .GroupBy(x => x.UserId)
            .Select(g => new
            {
                UserId = g.Key,
                AssignedCount = g.Sum(x => x.AssignedCount),
                NotStartedCount = g.Sum(x => x.NotStartedCount),
                InProgressCount = g.Sum(x => x.InProgressCount),
                SubmittedCount = g.Sum(x => x.SubmittedCount),
                ApprovedCount = g.Sum(x => x.ApprovedCount),
                ReturnedCount = g.Sum(x => x.ReturnedCount),
                OverdueCount = g.Sum(x => x.OverdueCount),
                SubmittedWithTimesCount = g.Sum(x => x.SubmittedWithTimesCount),
                TotalMinutes = g.Sum(x => x.TotalMinutes)
            })
            .ToList();

        Dictionary<Guid, int>? multiTzOverdueByCoord = null;
        if (!singleLocalToday.HasValue)
        {
            var overduePred = BuildAssessmentOverdueExpression(scope);
            multiTzOverdueByCoord = await instQuery
                .Where(overduePred)
                .GroupBy(a => a.EvaluatorUserId)
                .Select(g => new { UserId = g.Key, OverdueCount = g.Count() })
                .ToDictionaryAsync(x => x.UserId, x => x.OverdueCount, ct);
        }

        // 4. Separate event-based approval & return decision counts from AssessmentApprovalHistories (skipped for dashboard)
        var historyEventsByCoord = new Dictionary<Guid, (int ReturnEvents, int ApprovalEvents)>();
        if (!forDashboard)
        {
            var eligibleInstIdsQuery = instQuery.Select(a => a.Id);
            historyEventsByCoord = await _context.AssessmentApprovalHistories.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(h => h.TenantId == scope.TenantId && eligibleInstIdsQuery.Contains(h.AssessmentInstanceId))
                .GroupBy(h => h.AssessmentInstance!.EvaluatorUserId)
                .Select(g => new
                {
                    UserId = g.Key,
                    ReturnEvents = g.Count(h => h.Decision == ApprovalDecision.Returned),
                    ApprovalEvents = g.Count(h => h.Decision == ApprovalDecision.Approved)
                })
                .ToDictionaryAsync(x => x.UserId, x => (x.ReturnEvents, x.ApprovalEvents), ct);
        }

        var coordBranchPairs = instStatsByBranch
            .Select(x => new { EvaluatorUserId = x.UserId, x.SchoolId, x.BranchId, Cnt = x.AssignedCount })
            .ToList();

        var allCoordIds = instStats.Select(x => x.UserId)
            .Union(occByCoord.Keys)
            .Distinct()
            .ToList();

        var userDetails = allCoordIds.Count > 0
            ? await _context.DomainUsers.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(u => allCoordIds.Contains(u.Id))
                .Select(u => new { u.Id, u.FullName, u.IsActive })
                .ToDictionaryAsync(u => u.Id, ct)
            : new Dictionary<Guid, dynamic>().ToDictionary(x => x.Key, x => new { Id = x.Key, FullName = string.Empty, IsActive = true });

        var branchPairCoordIds = coordBranchPairs.Select(p => p.EvaluatorUserId).ToHashSet();
        var missingFallbackIds = allCoordIds
            .Where(cid => !userDetails.TryGetValue(cid, out var ud) ||
                          string.IsNullOrWhiteSpace(ud.FullName) ||
                          !branchPairCoordIds.Contains(cid))
            .ToList();

        var occNamesFallback = missingFallbackIds.Count > 0
            ? await occQuery
                .Where(t => missingFallbackIds.Contains(t.AssigneeUserId))
                .GroupBy(t => t.AssigneeUserId)
                .Select(g => new { UserId = g.Key, Name = g.Select(x => x.AssigneeName).FirstOrDefault() ?? "Coordinator", SchoolId = g.Select(x => x.SchoolId).FirstOrDefault(), BranchId = g.Select(x => x.BranchId).FirstOrDefault() })
                .ToDictionaryAsync(x => x.UserId, ct)
            : new Dictionary<Guid, dynamic>().ToDictionary(x => x.Key, x => new { UserId = x.Key, Name = "Coordinator", SchoolId = Guid.Empty, BranchId = Guid.Empty });

        var schoolLookup = scope.AuthorizedSchools.ToDictionary(s => s.Id, s => s.Name);
        var branchLookup = scope.AuthorizedBranches.ToDictionary(b => b.Id, b => b.Name);
        var instStatsMap = instStats.ToDictionary(x => x.UserId);

        var allRows = new List<CoordinatorWorkloadRowDto>(allCoordIds.Count);
        double grandTotalTurnaroundHours = 0;
        int grandTurnaroundCount = 0;

        foreach (var cid in allCoordIds)
        {
            instStatsMap.TryGetValue(cid, out var st);
            occByCoord.TryGetValue(cid, out var tasksCount);
            int overdueCount = singleLocalToday.HasValue
                ? (st?.OverdueCount ?? 0)
                : (multiTzOverdueByCoord != null && multiTzOverdueByCoord.TryGetValue(cid, out var ov) ? ov : 0);
            historyEventsByCoord.TryGetValue(cid, out var hist);

            string name = userDetails.TryGetValue(cid, out var ud) ? ud.FullName : string.Empty;
            bool isActive = !userDetails.TryGetValue(cid, out var ud2) || ud2.IsActive;
            if (string.IsNullOrWhiteSpace(name) && occNamesFallback.TryGetValue(cid, out var fb))
                name = fb.Name;
            if (string.IsNullOrWhiteSpace(name))
                name = "Coordinator";

            var primaryPair = coordBranchPairs
                .Where(p => p.EvaluatorUserId == cid)
                .OrderByDescending(p => p.Cnt)
                .FirstOrDefault();

            Guid primarySchoolId = primaryPair?.SchoolId ?? (occNamesFallback.TryGetValue(cid, out var fbS) ? fbS.SchoolId : Guid.Empty);
            Guid primaryBranchId = primaryPair?.BranchId ?? (occNamesFallback.TryGetValue(cid, out var fbB) ? fbB.BranchId : Guid.Empty);

            int assigned = st?.AssignedCount ?? 0;
            int notStarted = st?.NotStartedCount ?? 0;
            int inProgress = st?.InProgressCount ?? 0;
            int submitted = st?.SubmittedCount ?? 0;
            int approved = st?.ApprovedCount ?? 0;
            int returned = st?.ReturnedCount ?? 0;
            int pending = notStarted + inProgress + returned;

            double? avgHours = null;
            if (st != null && st.SubmittedWithTimesCount > 0)
            {
                double hrs = st.TotalMinutes / 60.0;
                grandTotalTurnaroundHours += hrs;
                grandTurnaroundCount += st.SubmittedWithTimesCount;
                avgHours = hrs;
            }

            string? drillUrl = scope.IsCoordinatorOnly && !scope.HasSupervisoryOrOversightAccess
                ? "/tasks"
                : (scope.HasSupervisoryOrOversightAccess ? $"/tasks?assigneeUserId={cid}" : null);

            allRows.Add(new CoordinatorWorkloadRowDto
            {
                CoordinatorUserId = cid,
                CoordinatorName = name,
                IsActiveStaff = isActive,
                SchoolName = schoolLookup.TryGetValue(primarySchoolId, out var sn) ? sn : "School",
                BranchName = branchLookup.TryGetValue(primaryBranchId, out var bn) ? bn : "Campus",
                ScheduledTasksCount = tasksCount,
                AssignedAssessmentCount = assigned,
                NotStartedCount = notStarted,
                InProgressCount = inProgress,
                SubmittedAwaitingReviewCount = submitted,
                ApprovedCount = approved,
                CurrentlyReturnedCount = returned,
                PendingCount = pending,
                OverdueCount = overdueCount,
                ReturnDecisionEventsCount = hist.ReturnEvents,
                ApprovalDecisionEventsCount = hist.ApprovalEvents,
                CompletionRate = ReportingMetricsCalculator.ComputeCompletionRate(approved, assigned),
                AverageTurnaroundHours = avgHours.HasValue && st != null && st.SubmittedWithTimesCount > 0
                    ? ReportingMetricsCalculator.ComputeAverageTurnaroundHours(avgHours.Value, st.SubmittedWithTimesCount)
                    : null,
                DrillDownUrl = drillUrl
            });
        }

        // Totals across ALL matching coordinators (before pagination)
        int totalAssigned = allRows.Sum(r => r.AssignedAssessmentCount);
        int totalApproved = allRows.Sum(r => r.ApprovedCount);

        var totals = new CoordinatorWorkloadTotalsDto
        {
            CoordinatorsCount = allRows.Count,
            ScheduledTasksCount = allRows.Sum(r => r.ScheduledTasksCount),
            AssignedAssessmentCount = totalAssigned,
            NotStartedCount = allRows.Sum(r => r.NotStartedCount),
            InProgressCount = allRows.Sum(r => r.InProgressCount),
            SubmittedAwaitingReviewCount = allRows.Sum(r => r.SubmittedAwaitingReviewCount),
            ApprovedCount = totalApproved,
            CurrentlyReturnedCount = allRows.Sum(r => r.CurrentlyReturnedCount),
            PendingCount = allRows.Sum(r => r.PendingCount),
            OverdueCount = allRows.Sum(r => r.OverdueCount),
            ReturnDecisionEventsCount = allRows.Sum(r => r.ReturnDecisionEventsCount),
            ApprovalDecisionEventsCount = allRows.Sum(r => r.ApprovalDecisionEventsCount),
            CompletionRate = ReportingMetricsCalculator.ComputeCompletionRate(totalApproved, totalAssigned),
            AverageTurnaroundHours = ReportingMetricsCalculator.ComputeAverageTurnaroundHours(grandTotalTurnaroundHours, grandTurnaroundCount)
        };

        // Sort & Page
        IEnumerable<CoordinatorWorkloadRowDto> sorted = (normalized.SortBy?.ToLowerInvariant(), normalized.SortDir?.ToLowerInvariant()) switch
        {
            ("assigned", "asc") => allRows.OrderBy(r => r.AssignedAssessmentCount).ThenBy(r => r.CoordinatorName).ThenBy(r => r.CoordinatorUserId),
            ("assigned", _) => allRows.OrderByDescending(r => r.AssignedAssessmentCount).ThenBy(r => r.CoordinatorName).ThenBy(r => r.CoordinatorUserId),
            ("approved", "asc") => allRows.OrderBy(r => r.ApprovedCount).ThenBy(r => r.CoordinatorName).ThenBy(r => r.CoordinatorUserId),
            ("approved", _) => allRows.OrderByDescending(r => r.ApprovedCount).ThenBy(r => r.CoordinatorName).ThenBy(r => r.CoordinatorUserId),
            ("overdue", "asc") => allRows.OrderBy(r => r.OverdueCount).ThenBy(r => r.CoordinatorName).ThenBy(r => r.CoordinatorUserId),
            ("overdue", _) => allRows.OrderByDescending(r => r.OverdueCount).ThenBy(r => r.CoordinatorName).ThenBy(r => r.CoordinatorUserId),
            ("completion", "asc") => allRows.OrderBy(r => r.CompletionRate ?? -1m).ThenBy(r => r.CoordinatorName).ThenBy(r => r.CoordinatorUserId),
            ("completion", _) => allRows.OrderByDescending(r => r.CompletionRate ?? -1m).ThenBy(r => r.CoordinatorName).ThenBy(r => r.CoordinatorUserId),
            ("name", "desc") => allRows.OrderByDescending(r => r.CoordinatorName).ThenByDescending(r => r.CoordinatorUserId),
            _ => allRows.OrderBy(r => r.CoordinatorName).ThenBy(r => r.CoordinatorUserId)
        };

        var totalRows = allRows.Count;
        if (exportMaxRows.HasValue && totalRows > exportMaxRows.Value)
        {
            throw new InvalidOperationException(
                $"Export exceeds the maximum supported limit of {exportMaxRows.Value:N0} rows ({totalRows:N0} matching records). Please narrow your date range or filters and try again.");
        }

        var pagedItems = exportMaxRows.HasValue
            ? sorted.ToList()
            : sorted
                .Skip((normalized.PageNumber - 1) * normalized.PageSize)
                .Take(normalized.PageSize)
                .ToList();

        return new CoordinatorWorkloadReportDto
        {
            Context = BuildContextInfo(
                ReportTypes.CoordinatorWorkload,
                "Coordinator Work Summary",
                "Cohort by Scheduled Date (school calendar date)",
                scope,
                normalized),
            Summary = totals,
            Rows = new PagedResult<CoordinatorWorkloadRowDto>
            {
                Items = pagedItems,
                PageNumber = normalized.PageNumber,
                PageSize = normalized.PageSize,
                TotalCount = totalRows
            }
        };
    }

    // RPT-701-03: Teacher Observation Summary
    public Task<TeacherObservationReportDto> GetTeacherObservationsAsync(
        ReportFilterRequest filter,
        CancellationToken ct = default)
        => GetTeacherObservationsCoreAsync(filter, exportMaxRows: null, ct);

    internal Task<TeacherObservationReportDto> GetTeacherObservationsForExportAsync(
        ReportFilterRequest filter,
        int maxRows,
        CancellationToken ct = default)
        => GetTeacherObservationsCoreAsync(filter, exportMaxRows: maxRows, ct);

    private async Task<TeacherObservationReportDto> GetTeacherObservationsCoreAsync(
        ReportFilterRequest filter,
        int? exportMaxRows,
        CancellationToken ct)
    {
        var scope = await ResolveAuthorizedScopeOrThrowAsync(ct);
        if (!scope.CanViewTeacherObservations)
            throw new UnauthorizedAccessException("You are not authorized to view the Teacher Observation Summary report.");

        var normalized = await ValidateAndNormalizeFilterAsync(filter, scope, ct);
        bool isTeacherSelfView = scope.HasTeacherRole && !scope.HasSupervisoryOrOversightAccess;

        if (isTeacherSelfView)
        {
            normalized.TeacherId = scope.CurrentUserId;
        }

        var (_, instQuery) = await BuildScopedAssessmentQueriesAsync(
            scope,
            normalized,
            targetTypeOverride: AssessmentTargetType.Teacher,
            ct);

        // CRITICAL PRIVACY RULE: Teachers NEVER see unreleased or unapproved observations in counts or rows
        if (isTeacherSelfView)
        {
            instQuery = instQuery.Where(a =>
                a.TargetId == scope.CurrentUserId &&
                a.Status == AssessmentStatus.Approved &&
                a.IsReleased);
        }

        var agg = (await instQuery
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Total = g.Count(),
                AwaitingReview = g.Count(a => a.Status == AssessmentStatus.Submitted || a.Status == AssessmentStatus.UnderReview),
                Approved = g.Count(a => a.Status == AssessmentStatus.Approved),
                AwaitingRelease = g.Count(a => a.Status == AssessmentStatus.Approved && !a.IsReleased),
                Released = g.Count(a => a.Status == AssessmentStatus.Approved && a.IsReleased),
                Acknowledged = g.Count(a => a.Status == AssessmentStatus.Approved && a.IsReleased && a.AcknowledgedAtUtc != null),
                ReleasedNotAcknowledged = g.Count(a => a.Status == AssessmentStatus.Approved && a.IsReleased && a.AcknowledgedAtUtc == null),
                ScoredCount = g.Count(a => a.Status == AssessmentStatus.Approved && a.NormalizedPercentage != null),
                ScoreSum = g.Where(a => a.Status == AssessmentStatus.Approved && a.NormalizedPercentage != null)
                            .Sum(a => a.NormalizedPercentage!.Value)
            })
            .ToListAsync(ct))
            .FirstOrDefault();

        var sortedQuery = (normalized.SortBy?.ToLowerInvariant(), normalized.SortDir?.ToLowerInvariant()) switch
        {
            ("teacher", "desc") => instQuery.OrderByDescending(a => a.TargetDisplayName).ThenByDescending(a => a.Id),
            ("teacher", _) => instQuery.OrderBy(a => a.TargetDisplayName).ThenBy(a => a.Id),
            ("score", "asc") => instQuery.OrderBy(a => a.NormalizedPercentage).ThenBy(a => a.Id),
            ("score", _) => instQuery.OrderByDescending(a => a.NormalizedPercentage).ThenByDescending(a => a.Id),
            ("date", "asc") => instQuery.OrderBy(a => a.TaskOccurrence!.ScheduledDate).ThenBy(a => a.CreatedAtUtc).ThenBy(a => a.Id),
            _ => instQuery.OrderByDescending(a => a.TaskOccurrence!.ScheduledDate).ThenByDescending(a => a.CreatedAtUtc).ThenByDescending(a => a.Id)
        };

        int totalRows = agg?.Total ?? 0;
        if (exportMaxRows.HasValue && totalRows > exportMaxRows.Value)
        {
            throw new InvalidOperationException(
                $"Export exceeds the maximum supported limit of {exportMaxRows.Value:N0} rows ({totalRows:N0} matching records). Please narrow your date range or filters and try again.");
        }

        var pagedQuery = exportMaxRows.HasValue
            ? sortedQuery
            : sortedQuery.Skip((normalized.PageNumber - 1) * normalized.PageSize).Take(normalized.PageSize);

        var rawPage = await pagedQuery
            .Select(a => new
            {
                a.Id,
                a.TaskOccurrenceId,
                a.TargetId,
                a.TargetDisplayName,
                a.SchoolId,
                a.BranchId,
                GradeName = a.TaskOccurrence!.GradeName,
                SubjectName = a.TaskOccurrence.SubjectName,
                TemplateName = a.TemplateVersion != null && a.TemplateVersion.Template != null
                    ? a.TemplateVersion.Template.Name
                    : a.TaskOccurrence.Title,
                a.EvaluatorUserId,
                EvaluatorFallback = a.TaskOccurrence.AssigneeName,
                a.TaskOccurrence.ScheduledDate,
                a.Status,
                a.RequiredApprovalTiers,
                a.CurrentApprovalTier,
                a.NormalizedPercentage,
                a.IsReleased,
                a.ReleasedAtUtc,
                a.AcknowledgedAtUtc
            })
            .ToListAsync(ct);

        var schoolLookup = scope.AuthorizedSchools.ToDictionary(s => s.Id, s => s.Name);
        var branchLookup = scope.AuthorizedBranches.ToDictionary(b => b.Id, b => b.Name);

        var evalIds = rawPage.Select(r => r.EvaluatorUserId).Distinct().ToList();
        var teacherIds = rawPage.Select(r => r.TargetId).Distinct().ToList();
        var userIds = evalIds.Union(teacherIds).Distinct().ToList();
        var userNames = userIds.Count > 0
            ? await _context.DomainUsers.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(u => userIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.FullName, ct)
            : new Dictionary<Guid, string>();

        var rows = rawPage.Select(r =>
        {
            string teacherName = userNames.TryGetValue(r.TargetId, out var tn) && !string.IsNullOrWhiteSpace(tn)
                ? tn
                : r.TargetDisplayName;
            string evalName = userNames.TryGetValue(r.EvaluatorUserId, out var en) && !string.IsNullOrWhiteSpace(en)
                ? en
                : (string.IsNullOrWhiteSpace(r.EvaluatorFallback) ? "Coordinator" : r.EvaluatorFallback);

            string statusLabel = r.Status switch
            {
                AssessmentStatus.Approved when r.IsReleased && r.AcknowledgedAtUtc.HasValue => "Released & Acknowledged",
                AssessmentStatus.Approved when r.IsReleased => "Released (Awaiting Acknowledgement)",
                AssessmentStatus.Approved => "Approved (Awaiting Release)",
                AssessmentStatus.Submitted or AssessmentStatus.UnderReview when r.RequiredApprovalTiers == 2 && r.CurrentApprovalTier == 1 => "Awaiting Tier 1 Review",
                AssessmentStatus.Submitted or AssessmentStatus.UnderReview when r.RequiredApprovalTiers == 2 && r.CurrentApprovalTier == 2 => "Awaiting Principal Approval",
                AssessmentStatus.Submitted or AssessmentStatus.UnderReview => "Awaiting Review",
                AssessmentStatus.Returned => "Returned",
                _ => "In Progress"
            };

            string? drillUrl = null;
            if (r.Status == AssessmentStatus.Approved && (scope.HasSupervisoryOrOversightAccess || r.IsReleased))
            {
                drillUrl = $"/observations/{r.Id}";
            }
            else if (scope.HasSupervisoryOrOversightAccess)
            {
                drillUrl = $"/tasks/{r.TaskOccurrenceId}?instanceId={r.Id}";
            }

            return new TeacherObservationReportRowDto
            {
                AssessmentInstanceId = r.Id,
                TaskOccurrenceId = r.TaskOccurrenceId,
                TeacherUserId = r.TargetId,
                TeacherName = teacherName,
                SchoolName = schoolLookup.TryGetValue(r.SchoolId, out var sn) ? sn : "School",
                BranchName = branchLookup.TryGetValue(r.BranchId, out var bn) ? bn : "Campus",
                GradeName = r.GradeName,
                SubjectName = r.SubjectName,
                TemplateName = r.TemplateName,
                EvaluatorName = evalName,
                ScheduledDate = r.ScheduledDate,
                Status = r.Status.ToString(),
                StatusLabel = statusLabel,
                NormalizedPercentage = r.Status == AssessmentStatus.Approved ? r.NormalizedPercentage : null,
                IsReleased = r.IsReleased,
                ReleasedAtUtc = r.ReleasedAtUtc, // Never fabricated if historical null
                IsAcknowledged = r.AcknowledgedAtUtc.HasValue,
                AcknowledgedAtUtc = r.AcknowledgedAtUtc,
                DrillDownUrl = drillUrl
            };
        }).ToList();

        return new TeacherObservationReportDto
        {
            Context = BuildContextInfo(
                ReportTypes.TeacherObservations,
                isTeacherSelfView ? "My Released Observations Summary" : "Teacher Observation Summary",
                "Cohort by Scheduled Date (school calendar date)",
                scope,
                normalized),
            Summary = new TeacherObservationKpisDto
            {
                TotalObservationsCount = agg?.Total ?? 0,
                AwaitingReviewCount = isTeacherSelfView ? 0 : (agg?.AwaitingReview ?? 0),
                ApprovedCount = agg?.Approved ?? 0,
                AwaitingReleaseCount = isTeacherSelfView ? 0 : (agg?.AwaitingRelease ?? 0),
                ReleasedCount = agg?.Released ?? 0,
                AcknowledgedCount = agg?.Acknowledged ?? 0,
                ReleasedNotAcknowledgedCount = agg?.ReleasedNotAcknowledged ?? 0,
                ScoredObservationsCount = agg?.ScoredCount ?? 0,
                AverageApprovedScore = ReportingMetricsCalculator.ComputeWeightedAverageScore(agg?.ScoreSum ?? 0m, agg?.ScoredCount ?? 0),
                IsTeacherSelfView = isTeacherSelfView
            },
            Rows = new PagedResult<TeacherObservationReportRowDto>
            {
                Items = rows,
                PageNumber = normalized.PageNumber,
                PageSize = normalized.PageSize,
                TotalCount = totalRows
            }
        };
    }

    // RPT-701-04: Student Assessment Summary
    public Task<StudentAssessmentReportDto> GetStudentAssessmentsAsync(
        ReportFilterRequest filter,
        CancellationToken ct = default)
        => GetStudentAssessmentsCoreAsync(filter, exportMaxRows: null, ct);

    internal Task<StudentAssessmentReportDto> GetStudentAssessmentsForExportAsync(
        ReportFilterRequest filter,
        int maxRows,
        CancellationToken ct = default)
        => GetStudentAssessmentsCoreAsync(filter, exportMaxRows: maxRows, ct);

    internal Task<StudentAssessmentReportDto> GetStudentAssessmentsForDashboardAsync(
        ReportingScopeContext scope,
        ReportFilterRequest normalized,
        ReportFilterRequest filter,
        CancellationToken ct = default)
        => GetStudentAssessmentsCoreAsync(filter, exportMaxRows: null, ct, scopeOverride: scope, normalizedOverride: normalized, includeRows: false);

    private async Task<StudentAssessmentReportDto> GetStudentAssessmentsCoreAsync(
        ReportFilterRequest filter,
        int? exportMaxRows,
        CancellationToken ct,
        ReportingScopeContext? scopeOverride = null,
        ReportFilterRequest? normalizedOverride = null,
        bool includeRows = true)
    {
        var scope = scopeOverride ?? await ResolveAuthorizedScopeOrThrowAsync(ct);
        if (!scope.CanViewStudentAssessments)
            throw new UnauthorizedAccessException("You are not authorized to view the Student Assessment Summary report.");

        var normalized = normalizedOverride ?? await ValidateAndNormalizeFilterAsync(filter, scope, ct);
        var (occQuery, instQuery) = await BuildScopedAssessmentQueriesAsync(
            scope,
            normalized,
            targetTypeOverride: AssessmentTargetType.Student,
            ct);

        bool hasInstanceNarrowingFilter = !string.IsNullOrWhiteSpace(normalized.Status) ||
                                          !string.IsNullOrWhiteSpace(normalized.Search);

        int scheduledTasksCount = hasInstanceNarrowingFilter
            ? await instQuery.Select(a => a.TaskOccurrenceId).Distinct().CountAsync(ct)
            : await occQuery.Where(t => t.Status != TaskOccurrenceStatus.Cancelled).CountAsync(ct);

        var singleLocalToday = TryGetSingleBranchLocalToday(scope);

        int distinctStudentsAssessed = await instQuery
            .Where(a => a.TargetId != Guid.Empty &&
                        (_context.Students.IgnoreQueryFilters().Any(s => s.Id == a.TargetId) ||
                         !a.TargetDisplayName.Contains("Roster")))
            .Select(a => a.TargetId)
            .Distinct()
            .CountAsync(ct);

        // Grade/Section breakdown in SQL (without joining responses) — also yields overall summary totals
        var rawBreakdown = await instQuery
            .GroupBy(a => new
            {
                a.SchoolId,
                a.BranchId,
                GradeName = a.TaskOccurrence!.GradeName,
                SectionId = a.ClassSectionId ?? a.TaskOccurrence.ClassSectionId
            })
            .Select(g => new
            {
                g.Key.SchoolId,
                g.Key.BranchId,
                g.Key.GradeName,
                g.Key.SectionId,
                ScheduledTasksCount = g.Select(x => x.TaskOccurrenceId).Distinct().Count(),
                AssessmentCount = g.Count(),
                DraftOrInProgress = g.Count(x => x.Status == AssessmentStatus.Draft),
                ApprovedCount = g.Count(x => x.Status == AssessmentStatus.Approved),
                AwaitingReviewCount = g.Count(x => x.Status == AssessmentStatus.Submitted || x.Status == AssessmentStatus.UnderReview),
                ReturnedCount = g.Count(x => x.Status == AssessmentStatus.Returned),
                ScoredCount = g.Count(x => x.Status == AssessmentStatus.Approved && x.NormalizedPercentage != null),
                ScoreSum = g.Where(x => x.Status == AssessmentStatus.Approved && x.NormalizedPercentage != null)
                            .Sum(x => x.NormalizedPercentage!.Value),
                OverdueCount = singleLocalToday.HasValue
                    ? g.Count(x => x.TaskOccurrence != null &&
                                   x.TaskOccurrence.Status != TaskOccurrenceStatus.Cancelled &&
                                   (x.Status == AssessmentStatus.Draft || x.Status == AssessmentStatus.Returned) &&
                                   x.TaskOccurrence.DueDate < singleLocalToday.Value)
                    : 0
            })
            .ToListAsync(ct);

        var agg = rawBreakdown.Count > 0
            ? new
            {
                AssessmentCount = rawBreakdown.Sum(x => x.AssessmentCount),
                DraftOrInProgress = rawBreakdown.Sum(x => x.DraftOrInProgress),
                AwaitingReview = rawBreakdown.Sum(x => x.AwaitingReviewCount),
                Approved = rawBreakdown.Sum(x => x.ApprovedCount),
                Returned = rawBreakdown.Sum(x => x.ReturnedCount),
                ScoredCount = rawBreakdown.Sum(x => x.ScoredCount),
                ScoreSum = rawBreakdown.Sum(x => x.ScoreSum),
                Overdue = rawBreakdown.Sum(x => x.OverdueCount)
            }
            : null;

        int overdueCount = singleLocalToday.HasValue
            ? (agg?.Overdue ?? 0)
            : (agg != null && agg.AssessmentCount > 0
                ? await instQuery.CountAsync(BuildAssessmentOverdueExpression(scope), ct)
                : 0);

        var distinctStudentsPerGroup = await instQuery
            .Where(a => a.TargetId != Guid.Empty &&
                        (_context.Students.IgnoreQueryFilters().Any(s => s.Id == a.TargetId) ||
                         !a.TargetDisplayName.Contains("Roster")))
            .Select(a => new
            {
                a.SchoolId,
                a.BranchId,
                GradeName = a.TaskOccurrence!.GradeName,
                SectionId = a.ClassSectionId ?? a.TaskOccurrence.ClassSectionId,
                a.TargetId
            })
            .Distinct()
            .GroupBy(x => new { x.SchoolId, x.BranchId, x.GradeName, x.SectionId })
            .Select(g => new { g.Key.SchoolId, g.Key.BranchId, g.Key.GradeName, g.Key.SectionId, DistinctCount = g.Count() })
            .ToListAsync(ct);

        Dictionary<(Guid SchoolId, Guid BranchId, string GradeName, Guid? SectionId), int>? overdueMap = null;
        if (!singleLocalToday.HasValue)
        {
            var overduePerGroup = await instQuery
                .Where(BuildAssessmentOverdueExpression(scope))
                .GroupBy(a => new
                {
                    a.SchoolId,
                    a.BranchId,
                    GradeName = a.TaskOccurrence!.GradeName,
                    SectionId = a.ClassSectionId ?? a.TaskOccurrence.ClassSectionId
                })
                .Select(g => new { g.Key.SchoolId, g.Key.BranchId, g.Key.GradeName, g.Key.SectionId, OverdueCount = g.Count() })
                .ToListAsync(ct);
            overdueMap = overduePerGroup.ToDictionary(
                x => (x.SchoolId, x.BranchId, x.GradeName ?? string.Empty, x.SectionId),
                x => x.OverdueCount);
        }

        var sectionIds = rawBreakdown.Where(b => b.SectionId.HasValue).Select(b => b.SectionId!.Value).Distinct().ToList();
        var sectionLookup = sectionIds.Count > 0
            ? await _context.ClassSections.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(s => sectionIds.Contains(s.Id))
                .ToDictionaryAsync(s => s.Id, s => s.SectionName, ct)
            : new Dictionary<Guid, string>();

        var schoolLookup = scope.AuthorizedSchools.ToDictionary(s => s.Id, s => s.Name);
        var branchLookup = scope.AuthorizedBranches.ToDictionary(b => b.Id, b => b.Name);

        var distinctMap = distinctStudentsPerGroup.ToDictionary(
            x => (x.SchoolId, x.BranchId, x.GradeName ?? string.Empty, x.SectionId),
            x => x.DistinctCount);

        var breakdown = rawBreakdown
            .Select(b =>
            {
                var key = (b.SchoolId, b.BranchId, b.GradeName ?? string.Empty, b.SectionId);
                distinctMap.TryGetValue(key, out var distStu);
                int ovd = singleLocalToday.HasValue
                    ? b.OverdueCount
                    : (overdueMap != null && overdueMap.TryGetValue(key, out var mOvd) ? mOvd : 0);
                string secName = b.SectionId.HasValue && sectionLookup.TryGetValue(b.SectionId.Value, out var sn)
                    ? sn
                    : "-";

                return new StudentGradeSectionSummaryDto
                {
                    SchoolName = schoolLookup.TryGetValue(b.SchoolId, out var scn) ? scn : "School",
                    BranchName = branchLookup.TryGetValue(b.BranchId, out var bn) ? bn : "Campus",
                    GradeName = string.IsNullOrWhiteSpace(b.GradeName) ? "Unspecified Grade" : b.GradeName,
                    SectionName = secName,
                    ScheduledTasksCount = b.ScheduledTasksCount,
                    DistinctStudentsAssessed = distStu,
                    AssessmentCount = b.AssessmentCount,
                    ApprovedCount = b.ApprovedCount,
                    AwaitingReviewCount = b.AwaitingReviewCount,
                    ReturnedCount = b.ReturnedCount,
                    OverdueCount = ovd,
                    CompletionRate = ReportingMetricsCalculator.ComputeCompletionRate(b.ApprovedCount, b.AssessmentCount),
                    ScoredAssessmentsCount = b.ScoredCount,
                    AverageApprovedScore = ReportingMetricsCalculator.ComputeWeightedAverageScore(b.ScoreSum, b.ScoredCount)
                };
            })
            .OrderBy(b => b.SchoolName)
            .ThenBy(b => b.GradeName)
            .ThenBy(b => b.SectionName)
            .ToList();

        PagedResult<AssessmentSummaryRowDto> pagedRows;
        if (includeRows)
        {
            var sortedQuery = ApplyAssessmentSorting(instQuery, normalized.SortBy, normalized.SortDir);
            pagedRows = await ProjectAndPageAssessmentRowsAsync(sortedQuery, scope, normalized, includeDrillDown: !exportMaxRows.HasValue, exportMaxRows, ct, precomputedTotalCount: agg?.AssessmentCount ?? 0);
        }
        else
        {
            pagedRows = new PagedResult<AssessmentSummaryRowDto>
            {
                Items = Array.Empty<AssessmentSummaryRowDto>(),
                TotalCount = agg?.AssessmentCount ?? 0,
                PageNumber = normalized.PageNumber,
                PageSize = normalized.PageSize
            };
        }

        var studentRows = new PagedResult<StudentAssessmentReportRowDto>
        {
            PageNumber = pagedRows.PageNumber,
            PageSize = pagedRows.PageSize,
            TotalCount = pagedRows.TotalCount,
            Items = pagedRows.Items.Select(r => new StudentAssessmentReportRowDto
            {
                AssessmentInstanceId = r.AssessmentInstanceId,
                TaskOccurrenceId = r.TaskOccurrenceId,
                StudentId = r.TargetId,
                StudentDisplayName = r.TargetDisplayName,
                SchoolName = r.SchoolName,
                BranchName = r.BranchName,
                AcademicSessionName = r.AcademicSessionName,
                GradeName = r.GradeName,
                SectionName = r.SectionName,
                SubjectName = r.SubjectName,
                TemplateName = r.TemplateName,
                EvaluatorName = r.EvaluatorName,
                ScheduledDate = r.ScheduledDate,
                DueDate = r.DueDate,
                Status = r.Status,
                StatusLabel = r.StatusLabel,
                IsOverdue = r.IsOverdue,
                NormalizedPercentage = r.NormalizedPercentage,
                ApprovedAtUtc = r.ApprovedAtUtc,
                DrillDownUrl = r.DrillDownUrl
            }).ToList()
        };

        int totalAssessmentCount = agg?.AssessmentCount ?? 0;
        int approvedCount = agg?.Approved ?? 0;

        return new StudentAssessmentReportDto
        {
            Context = BuildContextInfo(
                ReportTypes.StudentAssessments,
                "Student Assessment Summary",
                "Cohort by Scheduled Date (school calendar date)",
                scope,
                normalized),
            Summary = new StudentAssessmentKpisDto
            {
                ScheduledTasksCount = scheduledTasksCount,
                DistinctStudentsAssessed = distinctStudentsAssessed,
                AssessmentCount = totalAssessmentCount,
                DraftOrInProgressCount = agg?.DraftOrInProgress ?? 0,
                AwaitingReviewCount = agg?.AwaitingReview ?? 0,
                ApprovedCount = approvedCount,
                ReturnedCount = agg?.Returned ?? 0,
                OverdueCount = overdueCount,
                CompletionRate = ReportingMetricsCalculator.ComputeCompletionRate(approvedCount, totalAssessmentCount),
                ScoredAssessmentsCount = agg?.ScoredCount ?? 0,
                AverageApprovedScore = ReportingMetricsCalculator.ComputeWeightedAverageScore(agg?.ScoreSum ?? 0m, agg?.ScoredCount ?? 0)
            },
            GradeSectionBreakdown = breakdown,
            Rows = studentRows
        };
    }

    // RPT-701-05: Corrective Actions Summary
    public Task<CorrectiveActionReportDto> GetCorrectiveActionsAsync(
        ReportFilterRequest filter,
        CancellationToken ct = default)
        => GetCorrectiveActionsCoreAsync(filter, exportMaxRows: null, ct);

    internal Task<CorrectiveActionReportDto> GetCorrectiveActionsForExportAsync(
        ReportFilterRequest filter,
        int maxRows,
        CancellationToken ct = default)
        => GetCorrectiveActionsCoreAsync(filter, exportMaxRows: maxRows, ct);

    private async Task<CorrectiveActionReportDto> GetCorrectiveActionsCoreAsync(
        ReportFilterRequest filter,
        int? exportMaxRows,
        CancellationToken ct)
    {
        var scope = await ResolveAuthorizedScopeOrThrowAsync(ct);
        if (!scope.CanViewCorrectiveActions)
            throw new UnauthorizedAccessException("You are not authorized to view the Corrective Actions Summary report.");

        var normalized = await ValidateAndNormalizeFilterAsync(filter, scope, ct);
        bool ownOnly = !scope.HasSupervisoryOrOversightAccess;

        if (ownOnly)
        {
            normalized.AssignedToUserId = scope.CurrentUserId;
        }

        var query = _context.CorrectiveActions.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(a => !a.IsDeleted &&
                        a.TenantId == scope.TenantId &&
                        scope.AllowedSchoolIds.Contains(a.SchoolId) &&
                        scope.AllowedBranchIds.Contains(a.BranchId));

        if (ownOnly)
        {
            // Enforce Phase 6.3 Teacher observation release isolation
            query = query.Where(a =>
                a.AssignedToUserId == scope.CurrentUserId &&
                (a.AssessmentInstanceId == null ||
                 a.AssessmentInstance!.TargetType != AssessmentTargetType.Teacher ||
                 a.AssessmentInstance!.TargetId != scope.CurrentUserId ||
                 a.AssessmentInstance!.IsReleased));
        }

        if (normalized.SchoolId.HasValue)
            query = query.Where(a => a.SchoolId == normalized.SchoolId.Value);

        if (normalized.BranchId.HasValue)
            query = query.Where(a => a.BranchId == normalized.BranchId.Value);

        if (normalized.AssignedToUserId.HasValue)
            query = query.Where(a => a.AssignedToUserId == normalized.AssignedToUserId.Value);

        if (!string.IsNullOrWhiteSpace(normalized.TargetType) &&
            !string.Equals(normalized.TargetType, "All", StringComparison.OrdinalIgnoreCase) &&
            Enum.TryParse<AssessmentTargetType>(normalized.TargetType.Trim(), true, out var parsedSourceType))
        {
            query = query.Where(a => a.AssessmentInstance != null && a.AssessmentInstance.TargetType == parsedSourceType);
        }

        if (!string.IsNullOrWhiteSpace(normalized.Priority) &&
            Enum.TryParse<ActionPriority>(normalized.Priority.Trim(), true, out var parsedPriority))
        {
            query = query.Where(a => a.Priority == parsedPriority);
        }

        if (normalized.DateFrom.HasValue)
        {
            var from = normalized.DateFrom.Value.Date;
            query = query.Where(a => a.DueDate >= from);
        }

        if (normalized.DateTo.HasValue)
        {
            var toExcl = normalized.DateTo.Value.Date.AddDays(1);
            query = query.Where(a => a.DueDate < toExcl);
        }

        var overduePred = BuildCorrectiveActionOverdueExpression(scope);

        if (!string.IsNullOrWhiteSpace(normalized.Status))
        {
            var st = normalized.Status.Trim().ToLowerInvariant();
            query = st switch
            {
                "open" => query.Where(a => a.Status == ActionStatus.Open),
                "inprogress" or "in_progress" => query.Where(a => a.Status == ActionStatus.InProgress),
                "awaitingverification" or "awaiting_verification" or "underreview" => query.Where(a => a.Status == ActionStatus.UnderReview),
                "returned" or "returnedforwork" or "returned_for_work" => query.Where(a => a.Status == ActionStatus.ReturnedForWork),
                "closed" or "completed" => query.Where(a => a.Status == ActionStatus.Closed || a.Status == ActionStatus.Resolved),
                "cancelled" => query.Where(a => a.Status == ActionStatus.Cancelled),
                "overdue" => query.Where(overduePred),
                "closedlate" or "closed_late" => query.Where(a => (a.Status == ActionStatus.Closed || a.Status == ActionStatus.Resolved) && a.WasClosedLate),
                _ => query
            };
        }

        if (!string.IsNullOrWhiteSpace(normalized.Search))
        {
            var term = normalized.Search.Trim();
            query = query.Where(a =>
                a.Title.Contains(term) ||
                a.AssignedToName.Contains(term) ||
                a.CreatedByName.Contains(term));
        }

        var singleLocalToday = TryGetSingleBranchLocalToday(scope);

        var agg = (await query
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Total = g.Count(),
                Open = g.Count(a => a.Status == ActionStatus.Open),
                InProgress = g.Count(a => a.Status == ActionStatus.InProgress),
                AwaitingVerification = g.Count(a => a.Status == ActionStatus.UnderReview),
                ReturnedForWork = g.Count(a => a.Status == ActionStatus.ReturnedForWork),
                Closed = g.Count(a => a.Status == ActionStatus.Closed || a.Status == ActionStatus.Resolved),
                Cancelled = g.Count(a => a.Status == ActionStatus.Cancelled),
                ClosedLate = g.Count(a => (a.Status == ActionStatus.Closed || a.Status == ActionStatus.Resolved) && a.WasClosedLate),
                OverdueOpen = singleLocalToday.HasValue
                    ? g.Count(a => a.Status != ActionStatus.Closed &&
                                   a.Status != ActionStatus.Resolved &&
                                   a.Status != ActionStatus.Cancelled &&
                                   a.DueDate < singleLocalToday.Value)
                    : 0
            })
            .ToListAsync(ct))
            .FirstOrDefault();

        int overdueOpenCount = singleLocalToday.HasValue
            ? (agg?.OverdueOpen ?? 0)
            : (agg != null && agg.Total > 0
                ? await query.CountAsync(overduePred, ct)
                : 0);

        int totalActions = agg?.Total ?? 0;
        int cancelled = agg?.Cancelled ?? 0;
        int closed = agg?.Closed ?? 0;
        int eligibleForClosure = Math.Max(0, totalActions - cancelled);

        if (exportMaxRows.HasValue && totalActions > exportMaxRows.Value)
        {
            throw new InvalidOperationException(
                $"Export exceeds the maximum supported limit of {exportMaxRows.Value:N0} rows ({totalActions:N0} matching records). Please narrow your date range or filters and try again.");
        }

        IQueryable<CorrectiveAction> sorted = (normalized.SortBy?.ToLowerInvariant(), normalized.SortDir?.ToLowerInvariant()) switch
        {
            ("priority", "asc") => query.OrderBy(a => a.Priority).ThenBy(a => a.DueDate).ThenBy(a => a.Id),
            ("priority", _) => query.OrderByDescending(a => a.Priority).ThenBy(a => a.DueDate).ThenBy(a => a.Id),
            ("status", "desc") => query.OrderByDescending(a => a.Status).ThenBy(a => a.DueDate).ThenBy(a => a.Id),
            ("status", _) => query.OrderBy(a => a.Status).ThenBy(a => a.DueDate).ThenBy(a => a.Id),
            ("duedate", "desc") => query.OrderByDescending(a => a.DueDate).ThenByDescending(a => a.Priority).ThenBy(a => a.Id),
            _ => query.OrderBy(a => a.Status == ActionStatus.Closed || a.Status == ActionStatus.Resolved || a.Status == ActionStatus.Cancelled ? 1 : 0)
                      .ThenBy(a => a.DueDate)
                      .ThenByDescending(a => a.Priority)
                      .ThenBy(a => a.Id)
        };

        var pagedActionsQuery = exportMaxRows.HasValue
            ? sorted
            : sorted.Skip((normalized.PageNumber - 1) * normalized.PageSize).Take(normalized.PageSize);

        var rawPage = await pagedActionsQuery
            .Select(a => new
            {
                a.Id,
                a.Title,
                a.SchoolId,
                a.BranchId,
                a.AssignedToUserId,
                a.AssignedToName,
                a.CreatedByName,
                a.Priority,
                a.Status,
                a.DueDate,
                a.WasClosedLate,
                a.CreatedAtUtc,
                a.ClosedAtUtc,
                SourceTargetType = a.AssessmentInstance != null ? (AssessmentTargetType?)a.AssessmentInstance.TargetType : null,
                SourceTargetId = a.AssessmentInstance != null ? (Guid?)a.AssessmentInstance.TargetId : null,
                SourceIsReleased = a.AssessmentInstance != null && a.AssessmentInstance.IsReleased,
                SourceTaskTitle = a.AssessmentInstance != null && a.AssessmentInstance.TaskOccurrence != null
                    ? a.AssessmentInstance.TaskOccurrence.Title
                    : a.LinkedItemReference
            })
            .ToListAsync(ct);

        var schoolLookup = scope.AuthorizedSchools.ToDictionary(s => s.Id, s => s.Name);
        var branchLookup = scope.AuthorizedBranches.ToDictionary(b => b.Id, b => b.Name);
        var branchTodayMap = BuildBranchLocalTodayMap(scope);

        var rows = rawPage.Select(r =>
        {
            var localToday = branchTodayMap.TryGetValue(r.BranchId, out var dt) ? dt : SchoolDateTimeHelper.GetLocalToday();
            bool isOverdue = ReportingMetricsCalculator.IsCorrectiveActionOverdue(r.Status, r.DueDate, localToday);

            // Never leak unreleased observation title
            bool hideSourceTitle = !scope.HasSupervisoryOrOversightAccess &&
                                   r.SourceTargetType == AssessmentTargetType.Teacher &&
                                   !r.SourceIsReleased;

            return new CorrectiveActionReportRowDto
            {
                Id = r.Id,
                Title = r.Title,
                SchoolName = schoolLookup.TryGetValue(r.SchoolId, out var sn) ? sn : "School",
                BranchName = branchLookup.TryGetValue(r.BranchId, out var bn) ? bn : "Campus",
                AssignedToUserId = r.AssignedToUserId,
                AssignedToName = r.AssignedToName,
                CreatedByName = r.CreatedByName,
                Priority = r.Priority.ToString(),
                Status = r.Status.ToString(),
                StatusLabel = r.Status switch
                {
                    ActionStatus.Open => "Open",
                    ActionStatus.InProgress => "In Progress",
                    ActionStatus.UnderReview => "Awaiting Verification",
                    ActionStatus.ReturnedForWork => "Returned for More Work",
                    ActionStatus.Closed or ActionStatus.Resolved => "Completed",
                    ActionStatus.Cancelled => "Cancelled",
                    _ => r.Status.ToString()
                },
                DueDate = r.DueDate.Date,
                IsOverdue = isOverdue,
                WasClosedLate = r.WasClosedLate,
                CreatedAtUtc = r.CreatedAtUtc,
                ClosedAtUtc = r.ClosedAtUtc,
                SourceAssessmentType = hideSourceTitle ? null : r.SourceTargetType?.ToString(),
                SourceAssessmentTitle = hideSourceTitle ? null : r.SourceTaskTitle,
                DrillDownUrl = $"/corrective-actions/{r.Id}"
            };
        }).ToList();

        return new CorrectiveActionReportDto
        {
            Context = BuildContextInfo(
                ReportTypes.CorrectiveActions,
                "Corrective Actions Summary",
                "Action Due Date (school calendar date)",
                scope,
                normalized),
            Summary = new CorrectiveActionReportKpisDto
            {
                TotalActionsCount = totalActions,
                OpenCount = agg?.Open ?? 0,
                InProgressCount = agg?.InProgress ?? 0,
                AwaitingVerificationCount = agg?.AwaitingVerification ?? 0,
                ReturnedForWorkCount = agg?.ReturnedForWork ?? 0,
                ClosedCount = closed,
                CancelledCount = cancelled,
                OverdueOpenCount = overdueOpenCount,
                ClosedLateCount = agg?.ClosedLate ?? 0,
                EligibleForClosureCount = eligibleForClosure,
                ClosureRate = ReportingMetricsCalculator.ComputeCompletionRate(closed, eligibleForClosure)
            },
            Rows = new PagedResult<CorrectiveActionReportRowDto>
            {
                Items = rows,
                PageNumber = normalized.PageNumber,
                PageSize = normalized.PageSize,
                TotalCount = totalActions
            }
        };
    }

    // RPT-701-06: Organization / Multi-School Comparison
    public Task<SchoolComparisonReportDto> GetSchoolComparisonAsync(
        ReportFilterRequest filter,
        CancellationToken ct = default)
        => GetSchoolComparisonCoreAsync(filter, exportMaxRows: null, ct);

    internal Task<SchoolComparisonReportDto> GetSchoolComparisonForExportAsync(
        ReportFilterRequest filter,
        int maxRows,
        CancellationToken ct = default)
        => GetSchoolComparisonCoreAsync(filter, exportMaxRows: maxRows, ct);

    internal Task<SchoolComparisonReportDto> GetSchoolComparisonForDashboardAsync(
        ReportingScopeContext scope,
        ReportFilterRequest normalized,
        ReportFilterRequest filter,
        CancellationToken ct = default)
        => GetSchoolComparisonCoreAsync(filter, exportMaxRows: null, ct, scopeOverride: scope, normalizedOverride: normalized);

    private async Task<SchoolComparisonReportDto> GetSchoolComparisonCoreAsync(
        ReportFilterRequest filter,
        int? exportMaxRows,
        CancellationToken ct,
        ReportingScopeContext? scopeOverride = null,
        ReportFilterRequest? normalizedOverride = null)
    {
        var scope = scopeOverride ?? await ResolveAuthorizedScopeOrThrowAsync(ct);
        if (!scope.CanViewSchoolComparison)
            throw new UnauthorizedAccessException("You are not authorized to view the Organization / Multi-School Comparison report.");

        var normalized = normalizedOverride ?? await ValidateAndNormalizeFilterAsync(filter, scope, ct);

        var schoolsToCompare = scope.AuthorizedSchools
            .Where(s => !normalized.SchoolId.HasValue || s.Id == normalized.SchoolId.Value)
            .OrderBy(s => s.Name)
            .ToList();

        var schoolIds = schoolsToCompare.Select(s => s.Id).ToList();
        var branchCounts = scope.AuthorizedBranches
            .Where(b => schoolIds.Contains(b.SchoolId) && (!normalized.BranchId.HasValue || b.Id == normalized.BranchId.Value))
            .GroupBy(b => b.SchoolId)
            .ToDictionary(g => g.Key, g => g.Count());

        var (occQuery, instQuery) = await BuildScopedAssessmentQueriesAsync(scope, normalized, targetTypeOverride: null, ct);

        var scheduledBySchool = await occQuery
            .Where(t => t.Status != TaskOccurrenceStatus.Cancelled && schoolIds.Contains(t.SchoolId))
            .GroupBy(t => t.SchoolId)
            .Select(g => new { SchoolId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.SchoolId, x => x.Count, ct);

        var singleLocalToday = TryGetSingleBranchLocalToday(scope);

        var instBySchool = await instQuery
            .Where(a => schoolIds.Contains(a.SchoolId))
            .GroupBy(a => a.SchoolId)
            .Select(g => new
            {
                SchoolId = g.Key,
                AssessmentCount = g.Count(),
                ApprovedCount = g.Count(a => a.Status == AssessmentStatus.Approved),
                ScoredCount = g.Count(a => a.Status == AssessmentStatus.Approved && a.NormalizedPercentage != null),
                ScoreSum = g.Where(a => a.Status == AssessmentStatus.Approved && a.NormalizedPercentage != null)
                            .Sum(a => a.NormalizedPercentage!.Value),
                ApprovedTeacherObs = g.Count(a => a.TargetType == AssessmentTargetType.Teacher && a.Status == AssessmentStatus.Approved),
                ReleasedTeacherObs = g.Count(a => a.TargetType == AssessmentTargetType.Teacher && a.Status == AssessmentStatus.Approved && a.IsReleased),
                OverdueCount = singleLocalToday.HasValue
                    ? g.Count(a => a.TaskOccurrence != null &&
                                   a.TaskOccurrence.Status != TaskOccurrenceStatus.Cancelled &&
                                   (a.Status == AssessmentStatus.Draft || a.Status == AssessmentStatus.Returned) &&
                                   a.TaskOccurrence.DueDate < singleLocalToday.Value)
                    : 0
            })
            .ToDictionaryAsync(x => x.SchoolId, ct);

        Dictionary<Guid, int>? multiTzOverdueInstBySchool = null;
        if (!singleLocalToday.HasValue)
        {
            var overduePred = BuildAssessmentOverdueExpression(scope);
            multiTzOverdueInstBySchool = await instQuery
                .Where(a => schoolIds.Contains(a.SchoolId))
                .Where(overduePred)
                .GroupBy(a => a.SchoolId)
                .Select(g => new { SchoolId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.SchoolId, x => x.Count, ct);
        }

        // Corrective actions per school (scoped by CreatedAtUtc within school-local UTC window if date range supplied)
        var caQuery = _context.CorrectiveActions.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(a => !a.IsDeleted &&
                        a.TenantId == scope.TenantId &&
                        schoolIds.Contains(a.SchoolId) &&
                        scope.AllowedBranchIds.Contains(a.BranchId));

        if (normalized.BranchId.HasValue)
            caQuery = caQuery.Where(a => a.BranchId == normalized.BranchId.Value);

        if (normalized.DateFrom.HasValue || normalized.DateTo.HasValue)
        {
            var tz = ResolvePrimaryTimeZone(scope);
            var (startUtc, endUtcExcl) = ReportingMetricsCalculator.ResolveInclusiveUtcRange(
                normalized.DateFrom, normalized.DateTo, tz);
            if (startUtc.HasValue)
                caQuery = caQuery.Where(a => a.CreatedAtUtc >= startUtc.Value);
            if (endUtcExcl.HasValue)
                caQuery = caQuery.Where(a => a.CreatedAtUtc < endUtcExcl.Value);
        }

        var caBySchool = await caQuery
            .GroupBy(a => a.SchoolId)
            .Select(g => new
            {
                SchoolId = g.Key,
                OpenCount = g.Count(a => a.Status != ActionStatus.Closed && a.Status != ActionStatus.Resolved && a.Status != ActionStatus.Cancelled),
                OverdueCount = singleLocalToday.HasValue
                    ? g.Count(a => a.Status != ActionStatus.Closed &&
                                   a.Status != ActionStatus.Resolved &&
                                   a.Status != ActionStatus.Cancelled &&
                                   a.DueDate < singleLocalToday.Value)
                    : 0
            })
            .ToDictionaryAsync(x => x.SchoolId, ct);

        Dictionary<Guid, int>? multiTzOverdueCaBySchool = null;
        if (!singleLocalToday.HasValue)
        {
            var caOverduePred = BuildCorrectiveActionOverdueExpression(scope);
            multiTzOverdueCaBySchool = await caQuery
                .Where(caOverduePred)
                .GroupBy(a => a.SchoolId)
                .Select(g => new { SchoolId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.SchoolId, x => x.Count, ct);
        }

        var dateQuerySuffix = BuildDateQuerySuffix(normalized);

        var rows = schoolsToCompare.Select(s =>
        {
            branchCounts.TryGetValue(s.Id, out var bCount);
            scheduledBySchool.TryGetValue(s.Id, out var schedCount);
            instBySchool.TryGetValue(s.Id, out var inst);
            int ovdAssess = singleLocalToday.HasValue
                ? (inst?.OverdueCount ?? 0)
                : (multiTzOverdueInstBySchool != null && multiTzOverdueInstBySchool.TryGetValue(s.Id, out var oa) ? oa : 0);
            caBySchool.TryGetValue(s.Id, out var caAgg);
            int openCa = caAgg?.OpenCount ?? 0;
            int ovdCa = singleLocalToday.HasValue
                ? (caAgg?.OverdueCount ?? 0)
                : (multiTzOverdueCaBySchool != null && multiTzOverdueCaBySchool.TryGetValue(s.Id, out var oca) ? oca : 0);

            int assessmentCount = inst?.AssessmentCount ?? 0;
            int approvedCount = inst?.ApprovedCount ?? 0;
            int scoredCount = inst?.ScoredCount ?? 0;
            decimal scoreSum = inst?.ScoreSum ?? 0m;

            return new SchoolComparisonRowDto
            {
                SchoolId = s.Id,
                SchoolName = s.Name,
                SchoolCode = s.Code,
                BranchCount = bCount,
                ScheduledTasksCount = schedCount,
                AssessmentCount = assessmentCount,
                ApprovedCount = approvedCount,
                CompletionRate = ReportingMetricsCalculator.ComputeCompletionRate(approvedCount, assessmentCount),
                ScoredAssessmentsCount = scoredCount,
                ScoreSum = scoreSum,
                AverageApprovedScore = ReportingMetricsCalculator.ComputeWeightedAverageScore(scoreSum, scoredCount),
                OverdueAssessmentsCount = ovdAssess,
                ApprovedTeacherObservationsCount = inst?.ApprovedTeacherObs ?? 0,
                ReleasedTeacherObservationsCount = inst?.ReleasedTeacherObs ?? 0,
                OpenCorrectiveActionsCount = openCa,
                OverdueCorrectiveActionsCount = ovdCa,
                DrillDownUrl = $"/reports?report={ReportTypes.AssessmentSummary}&schoolId={s.Id}{dateQuerySuffix}"
            };
        }).ToList();

        // Sort comparison rows
        rows = (normalized.SortBy?.ToLowerInvariant(), normalized.SortDir?.ToLowerInvariant()) switch
        {
            ("assessments", "asc") => rows.OrderBy(r => r.AssessmentCount).ToList(),
            ("assessments", _) => rows.OrderByDescending(r => r.AssessmentCount).ToList(),
            ("completion", "asc") => rows.OrderBy(r => r.CompletionRate ?? -1m).ToList(),
            ("completion", _) => rows.OrderByDescending(r => r.CompletionRate ?? -1m).ToList(),
            ("score", "asc") => rows.OrderBy(r => r.AverageApprovedScore ?? -1m).ToList(),
            ("score", _) => rows.OrderByDescending(r => r.AverageApprovedScore ?? -1m).ToList(),
            ("overdue", "asc") => rows.OrderBy(r => r.OverdueAssessmentsCount).ToList(),
            ("overdue", _) => rows.OrderByDescending(r => r.OverdueAssessmentsCount).ToList(),
            ("actions", "asc") => rows.OrderBy(r => r.OpenCorrectiveActionsCount).ToList(),
            ("actions", _) => rows.OrderByDescending(r => r.OpenCorrectiveActionsCount).ToList(),
            ("name", "desc") => rows.OrderByDescending(r => r.SchoolName).ToList(),
            _ => rows.OrderBy(r => r.SchoolName).ToList()
        };

        int totalAssessments = rows.Sum(r => r.AssessmentCount);
        int totalApproved = rows.Sum(r => r.ApprovedCount);
        int totalScored = rows.Sum(r => r.ScoredAssessmentsCount);
        decimal totalScoreSum = rows.Sum(r => r.ScoreSum);

        return new SchoolComparisonReportDto
        {
            Context = BuildContextInfo(
                ReportTypes.SchoolComparison,
                "Organization & School Comparison",
                "Assessments by Scheduled Date; Actions by Created Date (school-local timezone)",
                scope,
                normalized),
            Summary = new SchoolComparisonTotalsDto
            {
                TotalSchoolsCount = rows.Count,
                TotalBranchesCount = rows.Sum(r => r.BranchCount),
                TotalScheduledTasksCount = rows.Sum(r => r.ScheduledTasksCount),
                TotalAssessmentsCount = totalAssessments,
                TotalApprovedCount = totalApproved,
                TotalOverdueAssessmentsCount = rows.Sum(r => r.OverdueAssessmentsCount),
                OverallCompletionRate = ReportingMetricsCalculator.ComputeCompletionRate(totalApproved, totalAssessments),
                TotalScoredAssessmentsCount = totalScored,
                OverallAverageApprovedScore = ReportingMetricsCalculator.ComputeWeightedAverageScore(totalScoreSum, totalScored),
                TotalApprovedTeacherObservationsCount = rows.Sum(r => r.ApprovedTeacherObservationsCount),
                TotalReleasedTeacherObservationsCount = rows.Sum(r => r.ReleasedTeacherObservationsCount),
                TotalOpenCorrectiveActionsCount = rows.Sum(r => r.OpenCorrectiveActionsCount),
                TotalOverdueCorrectiveActionsCount = rows.Sum(r => r.OverdueCorrectiveActionsCount)
            },
            Schools = rows
        };
    }

    internal async Task<ReportingScopeContext> ResolveAuthorizedScopeOrThrowAsync(CancellationToken ct)
    {
        var scope = await CreateResolver().ResolveAsync(ct);
        if (scope.IsPlatformAdmin && scope.RequiresSupportContext)
        {
            throw new UnauthorizedAccessException("Platform Administrator reporting requires an explicit tenant or school support context.");
        }
        return scope;
    }

    internal async Task<ReportFilterRequest> ValidateAndNormalizeFilterAsync(
        ReportFilterRequest? raw,
        ReportingScopeContext scope,
        CancellationToken ct)
    {
        var filter = raw ?? new ReportFilterRequest();
        ReportingMetricsCalculator.ValidateDateRange(filter.DateFrom, filter.DateTo);

        if (filter.SchoolId.HasValue)
        {
            var school = await _context.Schools.IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == filter.SchoolId.Value && !s.IsDeleted, ct);
            if (school == null || school.TenantId != scope.TenantId || !scope.AllowedSchoolIds.Contains(school.Id))
                throw new UnauthorizedAccessException("You are not authorized to access reports for the selected school.");
        }

        if (filter.BranchId.HasValue)
        {
            var branch = await _context.Branches.IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(b => b.Id == filter.BranchId.Value && !b.IsDeleted, ct);
            if (branch == null || branch.TenantId != scope.TenantId || !scope.AllowedBranchIds.Contains(branch.Id))
                throw new UnauthorizedAccessException("You are not authorized to access reports for the selected campus.");

            if (filter.SchoolId.HasValue && branch.SchoolId != filter.SchoolId.Value)
                throw new InvalidOperationException("The selected campus does not belong to the selected school.");
        }

        if (filter.AcademicSessionId.HasValue)
        {
            var session = await _context.AcademicSessions.IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == filter.AcademicSessionId.Value && !s.IsDeleted, ct);
            if (session == null)
                throw new InvalidOperationException("The selected academic session was not found.");
            if (session.TenantId != scope.TenantId || !scope.AllowedBranchIds.Contains(session.BranchId))
                throw new UnauthorizedAccessException("The selected academic session is outside your authorized scope.");
        }

        if (filter.GradeClassId.HasValue)
        {
            var grade = await _context.GradeClasses.IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(g => g.Id == filter.GradeClassId.Value && !g.IsDeleted, ct);
            if (grade == null || grade.TenantId != scope.TenantId || !scope.AllowedBranchIds.Contains(grade.BranchId))
                throw new UnauthorizedAccessException("The selected grade is outside your authorized scope.");
        }

        if (filter.ClassSectionId.HasValue)
        {
            var section = await _context.ClassSections.IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == filter.ClassSectionId.Value && !s.IsDeleted, ct);
            if (section == null || section.TenantId != scope.TenantId || !scope.AllowedBranchIds.Contains(section.BranchId))
                throw new UnauthorizedAccessException("The selected section is outside your authorized scope.");
        }

        if (filter.SubjectId.HasValue)
        {
            var subject = await _context.SubjectMasters.IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == filter.SubjectId.Value && !s.IsDeleted, ct);
            if (subject == null || subject.TenantId != scope.TenantId || !scope.AllowedBranchIds.Contains(subject.BranchId))
                throw new UnauthorizedAccessException("The selected subject is outside your authorized scope.");
        }

        if (filter.CoordinatorId.HasValue)
        {
            if (scope.IsCoordinatorOnly && !scope.HasSupervisoryOrOversightAccess && filter.CoordinatorId.Value != scope.CurrentUserId)
                throw new UnauthorizedAccessException("Coordinators can only view their own workload summary.");

            await EnsureUserBelongsToTenantAsync(filter.CoordinatorId.Value, scope.TenantId, "coordinator", ct);
        }

        if (filter.TeacherId.HasValue)
        {
            if (scope.IsTeacherOnly && !scope.HasSupervisoryOrOversightAccess && filter.TeacherId.Value != scope.CurrentUserId)
                throw new UnauthorizedAccessException("Teachers can only view their own released observation summary.");

            await EnsureUserBelongsToTenantAsync(filter.TeacherId.Value, scope.TenantId, "teacher", ct);
        }

        if (filter.AssignedToUserId.HasValue)
        {
            if (!scope.HasSupervisoryOrOversightAccess && filter.AssignedToUserId.Value != scope.CurrentUserId)
                throw new UnauthorizedAccessException("You can only view corrective actions assigned to you.");

            await EnsureUserBelongsToTenantAsync(filter.AssignedToUserId.Value, scope.TenantId, "staff member", ct);
        }

        return new ReportFilterRequest
        {
            DateFrom = filter.DateFrom?.Date,
            DateTo = filter.DateTo?.Date,
            AcademicSessionId = filter.AcademicSessionId,
            SchoolId = filter.SchoolId,
            BranchId = filter.BranchId,
            GradeClassId = filter.GradeClassId,
            ClassSectionId = filter.ClassSectionId,
            SubjectId = filter.SubjectId,
            TargetType = filter.TargetType?.Trim(),
            Status = filter.Status?.Trim(),
            CoordinatorId = filter.CoordinatorId,
            TeacherId = filter.TeacherId,
            AssignedToUserId = filter.AssignedToUserId,
            Priority = filter.Priority?.Trim(),
            Search = string.IsNullOrWhiteSpace(filter.Search) ? null : filter.Search.Trim().Length > 100 ? filter.Search.Trim()[..100] : filter.Search.Trim(),
            SortBy = filter.SortBy?.Trim(),
            SortDir = filter.SortDir?.Trim(),
            PageNumber = Math.Max(1, filter.PageNumber),
            PageSize = Math.Clamp(filter.PageSize <= 0 ? 25 : filter.PageSize, 1, 100)
        };
    }

    private async Task EnsureUserBelongsToTenantAsync(Guid userId, Guid tenantId, string label, CancellationToken ct)
    {
        bool inTenant = await _context.UserTenantMemberships.IgnoreQueryFilters()
            .AsNoTracking()
            .AnyAsync(m => m.UserId == userId && m.TenantId == tenantId && !m.IsDeleted, ct);

        if (!inTenant)
        {
            inTenant = await _context.UserScopeGrants.IgnoreQueryFilters()
                .AsNoTracking()
                .AnyAsync(g => g.UserId == userId && g.TenantId == tenantId && !g.IsDeleted, ct);
        }

        if (!inTenant)
            throw new UnauthorizedAccessException($"The selected {label} does not belong to your organization.");
    }

    internal async Task<(IQueryable<TaskOccurrence> Occurrences, IQueryable<AssessmentInstance> Instances)> BuildScopedAssessmentQueriesAsync(
        ReportingScopeContext scope,
        ReportFilterRequest filter,
        AssessmentTargetType? targetTypeOverride,
        CancellationToken ct)
    {
        var occQuery = _context.TaskOccurrences.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(t => !t.IsDeleted &&
                        t.TenantId == scope.TenantId &&
                        scope.AllowedSchoolIds.Contains(t.SchoolId) &&
                        scope.AllowedBranchIds.Contains(t.BranchId));

        var instQuery = _context.AssessmentInstances.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(a => !a.IsDeleted &&
                        a.TenantId == scope.TenantId &&
                        scope.AllowedSchoolIds.Contains(a.SchoolId) &&
                        scope.AllowedBranchIds.Contains(a.BranchId) &&
                        a.TaskOccurrence != null &&
                        !a.TaskOccurrence.IsDeleted &&
                        a.TaskOccurrence.Status != TaskOccurrenceStatus.Cancelled);

        // Exclude invalid unexpanded student roster placeholders
        instQuery = instQuery.Where(a => !(
            a.TargetType == AssessmentTargetType.Student &&
            a.Status == AssessmentStatus.Draft &&
            !a.Responses.Any() &&
            (a.EvaluatorRemarks == null || a.EvaluatorRemarks == "") &&
            (a.TargetDisplayName.EndsWith("- Roster") ||
             a.TargetDisplayName.EndsWith(" Roster") ||
             (a.TaskOccurrence!.GradeClassId != null && a.TargetId == a.TaskOccurrence.GradeClassId))));

        // Granular UserScopeGrant filtering (SeniorCoordinator / HOD)
        if (scope.HasGranularAcademicConstraints)
        {
            var occGrantPred = BuildOccurrenceGrantExpression(scope.GrantConstraints);
            var instGrantPred = BuildInstanceGrantExpression(scope.GrantConstraints);
            occQuery = occQuery.Where(occGrantPred);
            instQuery = instQuery.Where(instGrantPred);
        }

        // Standard filters
        if (filter.SchoolId.HasValue)
        {
            occQuery = occQuery.Where(t => t.SchoolId == filter.SchoolId.Value);
            instQuery = instQuery.Where(a => a.SchoolId == filter.SchoolId.Value);
        }

        if (filter.BranchId.HasValue)
        {
            occQuery = occQuery.Where(t => t.BranchId == filter.BranchId.Value);
            instQuery = instQuery.Where(a => a.BranchId == filter.BranchId.Value);
        }

        if (filter.AcademicSessionId.HasValue)
        {
            occQuery = occQuery.Where(t => t.AcademicSessionId == filter.AcademicSessionId.Value);
            instQuery = instQuery.Where(a =>
                (a.AcademicSessionId ?? a.TaskOccurrence!.AcademicSessionId) == filter.AcademicSessionId.Value);
        }

        if (filter.DateFrom.HasValue)
        {
            var from = filter.DateFrom.Value.Date;
            occQuery = occQuery.Where(t => t.ScheduledDate >= from);
            instQuery = instQuery.Where(a => a.TaskOccurrence!.ScheduledDate >= from);
        }

        if (filter.DateTo.HasValue)
        {
            var toExcl = filter.DateTo.Value.Date.AddDays(1);
            occQuery = occQuery.Where(t => t.ScheduledDate < toExcl);
            instQuery = instQuery.Where(a => a.TaskOccurrence!.ScheduledDate < toExcl);
        }

        if (filter.GradeClassId.HasValue)
        {
            var gradeName = await _context.GradeClasses.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(g => g.Id == filter.GradeClassId.Value)
                .Select(g => g.Name)
                .FirstOrDefaultAsync(ct) ?? string.Empty;
            var gradeLower = gradeName.Trim().ToLowerInvariant();
            var gradePrefix = gradeLower + "-";

            occQuery = occQuery.Where(t => t.GradeClassId == filter.GradeClassId.Value ||
                                           (!string.IsNullOrEmpty(gradeLower) &&
                                            (t.GradeName.ToLower() == gradeLower || t.GradeName.ToLower().StartsWith(gradePrefix))));
            instQuery = instQuery.Where(a => a.TaskOccurrence!.GradeClassId == filter.GradeClassId.Value ||
                                             (!string.IsNullOrEmpty(gradeLower) &&
                                              (a.TaskOccurrence.GradeName.ToLower() == gradeLower || a.TaskOccurrence.GradeName.ToLower().StartsWith(gradePrefix))));
        }

        if (filter.ClassSectionId.HasValue)
        {
            occQuery = occQuery.Where(t => t.ClassSectionId == filter.ClassSectionId.Value);
            instQuery = instQuery.Where(a => (a.ClassSectionId ?? a.TaskOccurrence!.ClassSectionId) == filter.ClassSectionId.Value);
        }

        if (filter.SubjectId.HasValue)
        {
            var subjectName = await _context.SubjectMasters.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(s => s.Id == filter.SubjectId.Value)
                .Select(s => s.Name)
                .FirstOrDefaultAsync(ct) ?? string.Empty;
            var subjLower = subjectName.Trim().ToLowerInvariant();

            occQuery = occQuery.Where(t => t.SubjectId == filter.SubjectId.Value ||
                                           (!string.IsNullOrEmpty(subjLower) && t.SubjectName.ToLower() == subjLower));
            instQuery = instQuery.Where(a => (a.SubjectId ?? a.TaskOccurrence!.SubjectId) == filter.SubjectId.Value ||
                                             (!string.IsNullOrEmpty(subjLower) && a.TaskOccurrence!.SubjectName.ToLower() == subjLower));
        }

        if (targetTypeOverride.HasValue)
        {
            var tt = targetTypeOverride.Value;
            occQuery = occQuery.Where(t => t.TargetType == tt);
            instQuery = instQuery.Where(a => a.TargetType == tt);
        }
        else if (!string.IsNullOrWhiteSpace(filter.TargetType) &&
                 !string.Equals(filter.TargetType, "All", StringComparison.OrdinalIgnoreCase) &&
                 Enum.TryParse<AssessmentTargetType>(filter.TargetType, true, out var parsedTargetType))
        {
            occQuery = occQuery.Where(t => t.TargetType == parsedTargetType);
            instQuery = instQuery.Where(a => a.TargetType == parsedTargetType);
        }

        if (filter.CoordinatorId.HasValue)
        {
            occQuery = occQuery.Where(t => t.AssigneeUserId == filter.CoordinatorId.Value);
            instQuery = instQuery.Where(a => a.EvaluatorUserId == filter.CoordinatorId.Value);
        }

        if (filter.TeacherId.HasValue)
        {
            occQuery = occQuery.Where(t => t.TargetType == AssessmentTargetType.Teacher && t.TargetId == filter.TeacherId.Value);
            instQuery = instQuery.Where(a => a.TargetType == AssessmentTargetType.Teacher && a.TargetId == filter.TeacherId.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.Status))
        {
            var st = filter.Status.Trim().ToLowerInvariant();
            var overduePred = BuildAssessmentOverdueExpression(scope);

            instQuery = st switch
            {
                "notstarted" or "not_started" => instQuery.Where(a =>
                    a.Status == AssessmentStatus.Draft &&
                    !a.Responses.Any() &&
                    (a.EvaluatorRemarks == null || a.EvaluatorRemarks == "")),
                "inprogress" or "in_progress" or "draft" => instQuery.Where(a =>
                    a.Status == AssessmentStatus.Draft &&
                    (a.Responses.Any() || (a.EvaluatorRemarks != null && a.EvaluatorRemarks != ""))),
                "awaitingreview" or "awaiting_review" or "submitted" => instQuery.Where(a =>
                    a.Status == AssessmentStatus.Submitted || a.Status == AssessmentStatus.UnderReview),
                "approved" => instQuery.Where(a => a.Status == AssessmentStatus.Approved),
                "returned" => instQuery.Where(a => a.Status == AssessmentStatus.Returned),
                "overdue" => instQuery.Where(overduePred),
                "awaitingrelease" or "awaiting_release" => instQuery.Where(a => a.Status == AssessmentStatus.Approved && !a.IsReleased),
                "released" => instQuery.Where(a => a.Status == AssessmentStatus.Approved && a.IsReleased),
                "acknowledged" => instQuery.Where(a => a.Status == AssessmentStatus.Approved && a.IsReleased && a.AcknowledgedAtUtc != null),
                "notacknowledged" or "not_acknowledged" => instQuery.Where(a => a.Status == AssessmentStatus.Approved && a.IsReleased && a.AcknowledgedAtUtc == null),
                _ => instQuery
            };
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim();
            instQuery = instQuery.Where(a =>
                a.TargetDisplayName.Contains(term) ||
                a.TaskOccurrence!.Title.Contains(term) ||
                a.TaskOccurrence.AssigneeName.Contains(term) ||
                a.TaskOccurrence.GradeName.Contains(term) ||
                a.TaskOccurrence.SubjectName.Contains(term));
        }

        return (occQuery, instQuery);
    }

    private static IQueryable<AssessmentInstance> ApplyAssessmentSorting(
        IQueryable<AssessmentInstance> query,
        string? sortBy,
        string? sortDir)
    {
        bool asc = string.Equals(sortDir, "asc", StringComparison.OrdinalIgnoreCase);
        return sortBy?.ToLowerInvariant() switch
        {
            "target" or "student" => asc ? query.OrderBy(a => a.TargetDisplayName).ThenBy(a => a.Id) : query.OrderByDescending(a => a.TargetDisplayName).ThenByDescending(a => a.Id),
            "status" => asc ? query.OrderBy(a => a.Status).ThenBy(a => a.Id) : query.OrderByDescending(a => a.Status).ThenByDescending(a => a.Id),
            "score" => asc ? query.OrderBy(a => a.NormalizedPercentage).ThenBy(a => a.Id) : query.OrderByDescending(a => a.NormalizedPercentage).ThenByDescending(a => a.Id),
            "duedate" => asc ? query.OrderBy(a => a.TaskOccurrence!.DueDate).ThenBy(a => a.Id) : query.OrderByDescending(a => a.TaskOccurrence!.DueDate).ThenByDescending(a => a.Id),
            _ => asc
                ? query.OrderBy(a => a.TaskOccurrence!.ScheduledDate).ThenBy(a => a.CreatedAtUtc).ThenBy(a => a.Id)
                : query.OrderByDescending(a => a.TaskOccurrence!.ScheduledDate).ThenByDescending(a => a.CreatedAtUtc).ThenByDescending(a => a.Id)
        };
    }

    private async Task<PagedResult<AssessmentSummaryRowDto>> ProjectAndPageAssessmentRowsAsync(
        IQueryable<AssessmentInstance> sortedQuery,
        ReportingScopeContext scope,
        ReportFilterRequest filter,
        bool includeDrillDown,
        int? exportMaxRows,
        CancellationToken ct,
        int? precomputedTotalCount = null)
    {
        int totalCount = precomputedTotalCount ?? await sortedQuery.CountAsync(ct);
        if (exportMaxRows.HasValue && totalCount > exportMaxRows.Value)
        {
            throw new InvalidOperationException(
                $"Export exceeds the maximum supported limit of {exportMaxRows.Value:N0} rows ({totalCount:N0} matching records). Please narrow your date range or filters and try again.");
        }

        var pagedQuery = exportMaxRows.HasValue
            ? sortedQuery
            : sortedQuery.Skip((filter.PageNumber - 1) * filter.PageSize).Take(filter.PageSize);

        var rawPage = await pagedQuery
            .Select(a => new
            {
                a.Id,
                a.TaskOccurrenceId,
                TaskTitle = a.TaskOccurrence!.Title,
                TemplateName = a.TemplateVersion != null && a.TemplateVersion.Template != null
                    ? a.TemplateVersion.Template.Name
                    : a.TaskOccurrence.Title,
                a.TargetId,
                a.TargetType,
                a.TargetDisplayName,
                a.SchoolId,
                a.BranchId,
                AcademicSessionId = a.AcademicSessionId ?? a.TaskOccurrence.AcademicSessionId,
                a.TaskOccurrence.GradeName,
                SectionId = a.ClassSectionId ?? a.TaskOccurrence.ClassSectionId,
                a.TaskOccurrence.SubjectName,
                a.EvaluatorUserId,
                EvaluatorFallback = a.TaskOccurrence.AssigneeName,
                a.TaskOccurrence.ScheduledDate,
                a.TaskOccurrence.DueDate,
                OccurrenceStatus = a.TaskOccurrence.Status,
                a.Status,
                a.RequiredApprovalTiers,
                a.CurrentApprovalTier,
                HasSavedResponses = a.Responses.Any() || (a.EvaluatorRemarks != null && a.EvaluatorRemarks != ""),
                a.NormalizedPercentage,
                a.SubmittedAtUtc,
                a.ApprovedAtUtc,
                a.IsReleased
            })
            .ToListAsync(ct);

        var evalIds = rawPage.Select(r => r.EvaluatorUserId).Distinct().ToList();
        var sectionIds = rawPage.Where(r => r.SectionId.HasValue).Select(r => r.SectionId!.Value).Distinct().ToList();
        var sessionIds = rawPage.Where(r => r.AcademicSessionId.HasValue).Select(r => r.AcademicSessionId!.Value).Distinct().ToList();

        var evalNames = evalIds.Count > 0
            ? await _context.DomainUsers.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(u => evalIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.FullName, ct)
            : new Dictionary<Guid, string>();

        var sectionNames = sectionIds.Count > 0
            ? await _context.ClassSections.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(s => sectionIds.Contains(s.Id))
                .ToDictionaryAsync(s => s.Id, s => s.SectionName, ct)
            : new Dictionary<Guid, string>();

        var sessionNames = sessionIds.Count > 0
            ? await _context.AcademicSessions.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(s => sessionIds.Contains(s.Id))
                .ToDictionaryAsync(s => s.Id, s => s.Name, ct)
            : new Dictionary<Guid, string>();

        var schoolLookup = scope.AuthorizedSchools.ToDictionary(s => s.Id, s => s.Name);
        var branchLookup = scope.AuthorizedBranches.ToDictionary(b => b.Id, b => b.Name);
        var branchTodayMap = BuildBranchLocalTodayMap(scope);

        var rows = rawPage.Select(r =>
        {
            var localToday = branchTodayMap.TryGetValue(r.BranchId, out var dt) ? dt : SchoolDateTimeHelper.GetLocalToday();
            bool isOverdue = ReportingMetricsCalculator.IsAssessmentOverdue(r.Status, r.OccurrenceStatus, r.DueDate, localToday);

            string statusLabel = r.Status switch
            {
                AssessmentStatus.Draft when r.HasSavedResponses => "In Progress",
                AssessmentStatus.Draft => "Not Started",
                AssessmentStatus.Submitted or AssessmentStatus.UnderReview when r.RequiredApprovalTiers == 2 && r.CurrentApprovalTier == 1 => "Awaiting Tier 1 Review",
                AssessmentStatus.Submitted or AssessmentStatus.UnderReview when r.RequiredApprovalTiers == 2 && r.CurrentApprovalTier == 2 => "Awaiting Principal Approval",
                AssessmentStatus.Submitted or AssessmentStatus.UnderReview => "Awaiting Review",
                AssessmentStatus.Approved => "Approved",
                AssessmentStatus.Returned => "Returned",
                _ => r.Status.ToString()
            };

            string? drillUrl = null;
            if (includeDrillDown)
            {
                if (r.TargetType == AssessmentTargetType.Teacher &&
                    r.Status == AssessmentStatus.Approved &&
                    (scope.HasSupervisoryOrOversightAccess || (scope.CurrentUserId == r.TargetId && r.IsReleased)))
                {
                    drillUrl = $"/observations/{r.Id}";
                }
                else if (scope.HasSupervisoryOrOversightAccess || r.EvaluatorUserId == scope.CurrentUserId)
                {
                    drillUrl = $"/tasks/{r.TaskOccurrenceId}?instanceId={r.Id}";
                }
            }

            return new AssessmentSummaryRowDto
            {
                AssessmentInstanceId = r.Id,
                TaskOccurrenceId = r.TaskOccurrenceId,
                TaskTitle = r.TaskTitle,
                TemplateName = r.TemplateName,
                TargetId = r.TargetId,
                TargetType = r.TargetType.ToString(),
                TargetDisplayName = r.TargetDisplayName,
                SchoolId = r.SchoolId,
                SchoolName = schoolLookup.TryGetValue(r.SchoolId, out var sn) ? sn : "School",
                BranchId = r.BranchId,
                BranchName = branchLookup.TryGetValue(r.BranchId, out var bn) ? bn : "Campus",
                AcademicSessionName = r.AcademicSessionId.HasValue && sessionNames.TryGetValue(r.AcademicSessionId.Value, out var sesName)
                    ? sesName
                    : "Unassigned",
                GradeName = r.GradeName,
                SectionName = r.SectionId.HasValue && sectionNames.TryGetValue(r.SectionId.Value, out var secN) ? secN : "-",
                SubjectName = r.SubjectName,
                EvaluatorUserId = r.EvaluatorUserId,
                EvaluatorName = evalNames.TryGetValue(r.EvaluatorUserId, out var en) && !string.IsNullOrWhiteSpace(en)
                    ? en
                    : (string.IsNullOrWhiteSpace(r.EvaluatorFallback) ? "Coordinator" : r.EvaluatorFallback),
                ScheduledDate = r.ScheduledDate,
                DueDate = r.DueDate,
                Status = r.Status.ToString(),
                StatusLabel = statusLabel,
                IsOverdue = isOverdue,
                NormalizedPercentage = r.Status == AssessmentStatus.Approved ? r.NormalizedPercentage : null,
                SubmittedAtUtc = r.SubmittedAtUtc,
                ApprovedAtUtc = r.ApprovedAtUtc,
                DrillDownUrl = drillUrl
            };
        }).ToList();

        return new PagedResult<AssessmentSummaryRowDto>
        {
            Items = rows,
            PageNumber = filter.PageNumber,
            PageSize = filter.PageSize,
            TotalCount = totalCount
        };
    }

    internal static Dictionary<Guid, DateTime> BuildBranchLocalTodayMap(ReportingScopeContext scope)
    {
        return scope.AuthorizedBranches.ToDictionary(
            b => b.Id,
            b => SchoolDateTimeHelper.GetLocalToday(ReportingScopeResolver.ResolveBranchTimeZone(b.TimeZoneId)));
    }

    internal static DateTime? TryGetSingleBranchLocalToday(ReportingScopeContext scope)
    {
        var branchTodayMap = BuildBranchLocalTodayMap(scope);
        var distinctDates = branchTodayMap.Values.Distinct().ToList();
        return distinctDates.Count <= 1
            ? distinctDates.FirstOrDefault(SchoolDateTimeHelper.GetLocalToday())
            : null;
    }

    internal static Expression<Func<AssessmentInstance, bool>> BuildAssessmentOverdueExpression(ReportingScopeContext scope)
    {
        var branchTodayMap = BuildBranchLocalTodayMap(scope);
        var distinctDates = branchTodayMap.Values.Distinct().ToList();

        if (distinctDates.Count <= 1)
        {
            var localToday = distinctDates.FirstOrDefault(SchoolDateTimeHelper.GetLocalToday());
            return a =>
                a.TaskOccurrence != null &&
                a.TaskOccurrence.Status != TaskOccurrenceStatus.Cancelled &&
                (a.Status == AssessmentStatus.Draft || a.Status == AssessmentStatus.Returned) &&
                a.TaskOccurrence.DueDate < localToday;
        }

        // Multi-timezone branches: compose branch-timezone-specific OR predicate in SQL
        var param = Expression.Parameter(typeof(AssessmentInstance), "a");
        var occProp = Expression.Property(param, nameof(AssessmentInstance.TaskOccurrence));
        var dueDateProp = Expression.Property(occProp, nameof(TaskOccurrence.DueDate));
        var branchIdProp = Expression.Property(param, nameof(AssessmentInstance.BranchId));
        var statusProp = Expression.Property(param, nameof(AssessmentInstance.Status));
        var occStatusProp = Expression.Property(occProp, nameof(TaskOccurrence.Status));

        Expression? dateOrBranch = null;
        foreach (var grp in branchTodayMap.GroupBy(kv => kv.Value))
        {
            var ids = grp.Select(g => g.Key).ToList();
            var idsConst = Expression.Constant(ids);
            var containsCall = Expression.Call(idsConst, typeof(List<Guid>).GetMethod(nameof(List<Guid>.Contains))!, branchIdProp);
            var dueBefore = Expression.LessThan(dueDateProp, Expression.Constant(grp.Key));
            var part = Expression.AndAlso(containsCall, dueBefore);
            dateOrBranch = dateOrBranch == null ? part : Expression.OrElse(dateOrBranch, part);
        }

        var notCancelled = Expression.NotEqual(occStatusProp, Expression.Constant(TaskOccurrenceStatus.Cancelled));
        var isDraftOrReturned = Expression.OrElse(
            Expression.Equal(statusProp, Expression.Constant(AssessmentStatus.Draft)),
            Expression.Equal(statusProp, Expression.Constant(AssessmentStatus.Returned)));

        var body = Expression.AndAlso(
            Expression.AndAlso(notCancelled, isDraftOrReturned),
            dateOrBranch ?? Expression.Constant(false));

        return Expression.Lambda<Func<AssessmentInstance, bool>>(body, param);
    }

    internal static Expression<Func<CorrectiveAction, bool>> BuildCorrectiveActionOverdueExpression(ReportingScopeContext scope)
    {
        var branchTodayMap = BuildBranchLocalTodayMap(scope);
        var distinctDates = branchTodayMap.Values.Distinct().ToList();

        if (distinctDates.Count <= 1)
        {
            var localToday = distinctDates.FirstOrDefault(SchoolDateTimeHelper.GetLocalToday());
            return a =>
                a.Status != ActionStatus.Closed &&
                a.Status != ActionStatus.Resolved &&
                a.Status != ActionStatus.Cancelled &&
                a.DueDate < localToday;
        }

        var param = Expression.Parameter(typeof(CorrectiveAction), "a");
        var dueDateProp = Expression.Property(param, nameof(CorrectiveAction.DueDate));
        var branchIdProp = Expression.Property(param, nameof(CorrectiveAction.BranchId));
        var statusProp = Expression.Property(param, nameof(CorrectiveAction.Status));

        Expression? dateOrBranch = null;
        foreach (var grp in branchTodayMap.GroupBy(kv => kv.Value))
        {
            var ids = grp.Select(g => g.Key).ToList();
            var idsConst = Expression.Constant(ids);
            var containsCall = Expression.Call(idsConst, typeof(List<Guid>).GetMethod(nameof(List<Guid>.Contains))!, branchIdProp);
            var dueBefore = Expression.LessThan(dueDateProp, Expression.Constant(grp.Key));
            var part = Expression.AndAlso(containsCall, dueBefore);
            dateOrBranch = dateOrBranch == null ? part : Expression.OrElse(dateOrBranch, part);
        }

        var notTerminal = Expression.AndAlso(
            Expression.AndAlso(
                Expression.NotEqual(statusProp, Expression.Constant(ActionStatus.Closed)),
                Expression.NotEqual(statusProp, Expression.Constant(ActionStatus.Resolved))),
            Expression.NotEqual(statusProp, Expression.Constant(ActionStatus.Cancelled)));

        var body = Expression.AndAlso(notTerminal, dateOrBranch ?? Expression.Constant(false));
        return Expression.Lambda<Func<CorrectiveAction, bool>>(body, param);
    }

    private static Expression<Func<TaskOccurrence, bool>> BuildOccurrenceGrantExpression(List<ReportingGrantConstraint> grants)
    {
        var param = Expression.Parameter(typeof(TaskOccurrence), "t");
        Expression? unionBody = null;

        foreach (var g in grants)
        {
            Expression branchMatch = Expression.Equal(
                Expression.Property(param, nameof(TaskOccurrence.BranchId)),
                Expression.Constant(g.BranchId));

            if (g.IsUnrestrictedInBranch)
            {
                unionBody = unionBody == null ? branchMatch : Expression.OrElse(unionBody, branchMatch);
                continue;
            }

            var cond = branchMatch;

            if (!string.IsNullOrEmpty(g.ScopedSubjectLower))
            {
                var subjIdProp = Expression.Property(param, nameof(TaskOccurrence.SubjectId));
                var subjNameProp = Expression.Property(param, nameof(TaskOccurrence.SubjectName));
                var toLowerCall = Expression.Call(subjNameProp, typeof(string).GetMethod(nameof(string.ToLower), Type.EmptyTypes)!);
                Expression nameMatch = Expression.Equal(toLowerCall, Expression.Constant(g.ScopedSubjectLower));

                if (g.MatchingSubjectIds.Count > 0)
                {
                    var hasVal = Expression.Property(subjIdProp, nameof(Nullable<Guid>.HasValue));
                    var val = Expression.Property(subjIdProp, nameof(Nullable<Guid>.Value));
                    var idMatch = Expression.AndAlso(hasVal,
                        Expression.Call(Expression.Constant(g.MatchingSubjectIds), typeof(List<Guid>).GetMethod(nameof(List<Guid>.Contains))!, val));
                    cond = Expression.AndAlso(cond, Expression.OrElse(idMatch, nameMatch));
                }
                else
                {
                    cond = Expression.AndAlso(cond, nameMatch);
                }
            }

            if (!string.IsNullOrEmpty(g.ScopedGradeLower))
            {
                var gradeIdProp = Expression.Property(param, nameof(TaskOccurrence.GradeClassId));
                var gradeNameProp = Expression.Property(param, nameof(TaskOccurrence.GradeName));
                var toLowerCall = Expression.Call(gradeNameProp, typeof(string).GetMethod(nameof(string.ToLower), Type.EmptyTypes)!);
                var exactMatch = Expression.Equal(toLowerCall, Expression.Constant(g.ScopedGradeLower));
                var prefixMatch = Expression.Call(toLowerCall, typeof(string).GetMethod(nameof(string.StartsWith), new[] { typeof(string) })!, Expression.Constant(g.ScopedGradeLower + "-"));
                Expression nameMatch = Expression.OrElse(exactMatch, prefixMatch);

                if (g.MatchingGradeIds.Count > 0)
                {
                    var hasVal = Expression.Property(gradeIdProp, nameof(Nullable<Guid>.HasValue));
                    var val = Expression.Property(gradeIdProp, nameof(Nullable<Guid>.Value));
                    var idMatch = Expression.AndAlso(hasVal,
                        Expression.Call(Expression.Constant(g.MatchingGradeIds), typeof(List<Guid>).GetMethod(nameof(List<Guid>.Contains))!, val));
                    cond = Expression.AndAlso(cond, Expression.OrElse(idMatch, nameMatch));
                }
                else
                {
                    cond = Expression.AndAlso(cond, nameMatch);
                }
            }

            if (!string.IsNullOrEmpty(g.ScopedSectionLower) && g.MatchingSectionIds.Count > 0)
            {
                var secIdProp = Expression.Property(param, nameof(TaskOccurrence.ClassSectionId));
                var hasVal = Expression.Property(secIdProp, nameof(Nullable<Guid>.HasValue));
                var val = Expression.Property(secIdProp, nameof(Nullable<Guid>.Value));
                var idMatch = Expression.AndAlso(hasVal,
                    Expression.Call(Expression.Constant(g.MatchingSectionIds), typeof(List<Guid>).GetMethod(nameof(List<Guid>.Contains))!, val));
                cond = Expression.AndAlso(cond, idMatch);
            }

            unionBody = unionBody == null ? cond : Expression.OrElse(unionBody, cond);
        }

        return Expression.Lambda<Func<TaskOccurrence, bool>>(unionBody ?? Expression.Constant(false), param);
    }

    private static Expression<Func<AssessmentInstance, bool>> BuildInstanceGrantExpression(List<ReportingGrantConstraint> grants)
    {
        var param = Expression.Parameter(typeof(AssessmentInstance), "a");
        var occProp = Expression.Property(param, nameof(AssessmentInstance.TaskOccurrence));
        Expression? unionBody = null;

        foreach (var g in grants)
        {
            Expression branchMatch = Expression.Equal(
                Expression.Property(param, nameof(AssessmentInstance.BranchId)),
                Expression.Constant(g.BranchId));

            if (g.IsUnrestrictedInBranch)
            {
                unionBody = unionBody == null ? branchMatch : Expression.OrElse(unionBody, branchMatch);
                continue;
            }

            var cond = branchMatch;

            if (!string.IsNullOrEmpty(g.ScopedSubjectLower))
            {
                var instSubjId = Expression.Property(param, nameof(AssessmentInstance.SubjectId));
                var occSubjId = Expression.Property(occProp, nameof(TaskOccurrence.SubjectId));
                var occSubjName = Expression.Property(occProp, nameof(TaskOccurrence.SubjectName));
                var toLowerCall = Expression.Call(occSubjName, typeof(string).GetMethod(nameof(string.ToLower), Type.EmptyTypes)!);
                Expression nameMatch = Expression.Equal(toLowerCall, Expression.Constant(g.ScopedSubjectLower));

                if (g.MatchingSubjectIds.Count > 0)
                {
                    var idsConst = Expression.Constant(g.MatchingSubjectIds);
                    var containsMethod = typeof(List<Guid>).GetMethod(nameof(List<Guid>.Contains))!;

                    var instIdMatch = Expression.AndAlso(
                        Expression.Property(instSubjId, nameof(Nullable<Guid>.HasValue)),
                        Expression.Call(idsConst, containsMethod, Expression.Property(instSubjId, nameof(Nullable<Guid>.Value))));
                    var occIdMatch = Expression.AndAlso(
                        Expression.Property(occSubjId, nameof(Nullable<Guid>.HasValue)),
                        Expression.Call(idsConst, containsMethod, Expression.Property(occSubjId, nameof(Nullable<Guid>.Value))));

                    cond = Expression.AndAlso(cond, Expression.OrElse(Expression.OrElse(instIdMatch, occIdMatch), nameMatch));
                }
                else
                {
                    cond = Expression.AndAlso(cond, nameMatch);
                }
            }

            if (!string.IsNullOrEmpty(g.ScopedGradeLower))
            {
                var gradeIdProp = Expression.Property(occProp, nameof(TaskOccurrence.GradeClassId));
                var gradeNameProp = Expression.Property(occProp, nameof(TaskOccurrence.GradeName));
                var toLowerCall = Expression.Call(gradeNameProp, typeof(string).GetMethod(nameof(string.ToLower), Type.EmptyTypes)!);
                var exactMatch = Expression.Equal(toLowerCall, Expression.Constant(g.ScopedGradeLower));
                var prefixMatch = Expression.Call(toLowerCall, typeof(string).GetMethod(nameof(string.StartsWith), new[] { typeof(string) })!, Expression.Constant(g.ScopedGradeLower + "-"));
                Expression nameMatch = Expression.OrElse(exactMatch, prefixMatch);

                if (g.MatchingGradeIds.Count > 0)
                {
                    var hasVal = Expression.Property(gradeIdProp, nameof(Nullable<Guid>.HasValue));
                    var val = Expression.Property(gradeIdProp, nameof(Nullable<Guid>.Value));
                    var idMatch = Expression.AndAlso(hasVal,
                        Expression.Call(Expression.Constant(g.MatchingGradeIds), typeof(List<Guid>).GetMethod(nameof(List<Guid>.Contains))!, val));
                    cond = Expression.AndAlso(cond, Expression.OrElse(idMatch, nameMatch));
                }
                else
                {
                    cond = Expression.AndAlso(cond, nameMatch);
                }
            }

            if (!string.IsNullOrEmpty(g.ScopedSectionLower) && g.MatchingSectionIds.Count > 0)
            {
                var instSecId = Expression.Property(param, nameof(AssessmentInstance.ClassSectionId));
                var occSecId = Expression.Property(occProp, nameof(TaskOccurrence.ClassSectionId));
                var idsConst = Expression.Constant(g.MatchingSectionIds);
                var containsMethod = typeof(List<Guid>).GetMethod(nameof(List<Guid>.Contains))!;

                var instSecMatch = Expression.AndAlso(
                    Expression.Property(instSecId, nameof(Nullable<Guid>.HasValue)),
                    Expression.Call(idsConst, containsMethod, Expression.Property(instSecId, nameof(Nullable<Guid>.Value))));
                var occSecMatch = Expression.AndAlso(
                    Expression.Property(occSecId, nameof(Nullable<Guid>.HasValue)),
                    Expression.Call(idsConst, containsMethod, Expression.Property(occSecId, nameof(Nullable<Guid>.Value))));

                cond = Expression.AndAlso(cond, Expression.OrElse(instSecMatch, occSecMatch));
            }

            unionBody = unionBody == null ? cond : Expression.OrElse(unionBody, cond);
        }

        return Expression.Lambda<Func<AssessmentInstance, bool>>(unionBody ?? Expression.Constant(false), param);
    }

    private static List<ReportDefinitionDto> BuildAvailableReports(ReportingScopeContext scope)
    {
        var list = new List<ReportDefinitionDto>();

        if (scope.CanViewSchoolComparison && (scope.IsOwnerOrOrgWide || (scope.IsPlatformAdmin && scope.AuthorizedSchools.Count > 1)))
        {
            list.Add(new ReportDefinitionDto
            {
                Key = ReportTypes.SchoolComparison,
                Title = "School Comparison",
                Description = "Compare assessment completion, average approved scores, observations, and corrective actions across authorized schools."
            });
        }

        if (scope.CanViewAssessmentSummary)
        {
            list.Add(new ReportDefinitionDto
            {
                Key = ReportTypes.AssessmentSummary,
                Title = "Assessment Summary",
                Description = "Track scheduled tasks, individual assessment statuses, overdue counts, completion rate, and average approved scores."
            });
        }

        if (scope.CanViewCoordinatorWorkload)
        {
            list.Add(new ReportDefinitionDto
            {
                Key = ReportTypes.CoordinatorWorkload,
                Title = "Coordinator Work Summary",
                Description = "Review assigned workload, submitted, approved, returned, pending, overdue, and completion rates per coordinator."
            });
        }

        if (scope.CanViewTeacherObservations)
        {
            list.Add(new ReportDefinitionDto
            {
                Key = ReportTypes.TeacherObservations,
                Title = "Teacher Observations",
                Description = scope.HasTeacherRole && !scope.HasSupervisoryOrOversightAccess
                    ? "View your released classroom observations, average scores, and acknowledgement status."
                    : "Monitor teacher observation approvals, release status, acknowledgements, and average approved scores."
            });
        }

        if (scope.CanViewStudentAssessments)
        {
            list.Add(new ReportDefinitionDto
            {
                Key = ReportTypes.StudentAssessments,
                Title = "Student Assessments",
                Description = "Analyze distinct assessed students versus individual assessments by grade, section, and subject."
            });
        }

        if (scope.CanViewCorrectiveActions)
        {
            list.Add(new ReportDefinitionDto
            {
                Key = ReportTypes.CorrectiveActions,
                Title = "Improvement Actions",
                Description = "Track open, in-progress, awaiting verification, returned, closed, overdue, and closed-late corrective actions."
            });
        }

        if (scope.CanViewSchoolComparison && !list.Any(r => r.Key == ReportTypes.SchoolComparison))
        {
            list.Add(new ReportDefinitionDto
            {
                Key = ReportTypes.SchoolComparison,
                Title = "School Comparison",
                Description = "View school-level benchmark totals and completion metrics within your authorized school scope."
            });
        }

        return list;
    }

    private static ReportContextInfoDto BuildContextInfo(
        string key,
        string title,
        string dateBasisLabel,
        ReportingScopeContext scope,
        ReportFilterRequest filter)
    {
        var tzId = ResolvePrimaryTimeZone(scope);
        var tz = SchoolDateTimeHelper.ResolveTimeZone(tzId);
        var nowUtc = DateTime.UtcNow;
        var nowLocal = TimeZoneInfo.ConvertTimeFromUtc(nowUtc, tz);

        string scopeSummary;
        if (filter.BranchId.HasValue)
        {
            var br = scope.AuthorizedBranches.FirstOrDefault(b => b.Id == filter.BranchId.Value);
            var sc = br != null ? scope.AuthorizedSchools.FirstOrDefault(s => s.Id == br.SchoolId) : null;
            scopeSummary = br != null ? $"{sc?.Name ?? "School"} · {br.Name}" : "Selected Campus";
        }
        else if (filter.SchoolId.HasValue)
        {
            var sc = scope.AuthorizedSchools.FirstOrDefault(s => s.Id == filter.SchoolId.Value);
            scopeSummary = sc != null ? $"{sc.Name} (All Authorized Campuses)" : "Selected School";
        }
        else if (scope.IsCoordinatorOnly && !scope.HasSupervisoryOrOversightAccess)
        {
            scopeSummary = "My Assigned Workload Only";
        }
        else if (scope.IsTeacherOnly && !scope.HasSupervisoryOrOversightAccess)
        {
            scopeSummary = "My Released Records Only";
        }
        else if (scope.AuthorizedSchools.Count == 1)
        {
            scopeSummary = scope.AuthorizedBranches.Count == 1
                ? $"{scope.AuthorizedSchools[0].Name} · {scope.AuthorizedBranches[0].Name}"
                : $"{scope.AuthorizedSchools[0].Name} ({scope.AuthorizedBranches.Count} Campuses)";
        }
        else
        {
            scopeSummary = $"{scope.AuthorizedSchools.Count} Authorized Schools ({scope.AuthorizedBranches.Count} Campuses)";
        }

        string periodSummary = (filter.DateFrom, filter.DateTo) switch
        {
            ({ } f, { } t) => $"{f:MMM d, yyyy} – {t:MMM d, yyyy}",
            ({ } f, null) => $"From {f:MMM d, yyyy}",
            (null, { } t) => $"Up to {t:MMM d, yyyy}",
            _ => "All Dates"
        };

        return new ReportContextInfoDto
        {
            ReportKey = key,
            ReportTitle = title,
            DateBasisLabel = dateBasisLabel,
            ScopeSummary = scopeSummary,
            PeriodSummary = periodSummary,
            SchoolTimeZoneId = tzId,
            GeneratedAtUtc = nowUtc,
            GeneratedAtLocal = nowLocal,
            IsReadOnly = true
        };
    }

    internal static string ResolvePrimaryTimeZone(ReportingScopeContext scope)
    {
        var tz = scope.AuthorizedBranches.FirstOrDefault()?.TimeZoneId;
        return ReportingScopeResolver.ResolveBranchTimeZone(tz);
    }

    private static string BuildDateQuerySuffix(ReportFilterRequest filter)
    {
        var parts = new List<string>();
        if (filter.DateFrom.HasValue) parts.Add($"dateFrom={filter.DateFrom.Value:yyyy-MM-dd}");
        if (filter.DateTo.HasValue) parts.Add($"dateTo={filter.DateTo.Value:yyyy-MM-dd}");
        return parts.Count > 0 ? "&" + string.Join("&", parts) : string.Empty;
    }
}
