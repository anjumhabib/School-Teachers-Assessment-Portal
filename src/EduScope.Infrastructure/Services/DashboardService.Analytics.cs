using EduScope.Application.Common.Helpers;
using EduScope.Contracts.Dashboard;
using EduScope.Contracts.Reports;
using EduScope.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace EduScope.Infrastructure.Services;

public partial class DashboardService
{
    public async Task<DashboardAnalyticsDto> GetDashboardAnalyticsAsync(
        DashboardAnalyticsFilterRequest? filter = null,
        CancellationToken ct = default)
    {
        var scope = await _reportingService.ResolveAuthorizedScopeOrThrowAsync(ct);

        var rawFilter = filter ?? new DashboardAnalyticsFilterRequest();
        var granularity = DashboardAnalyticsCalculator.NormalizeGranularity(rawFilter.Granularity);

        var reportFilter = new ReportFilterRequest
        {
            DateFrom = rawFilter.DateFrom,
            DateTo = rawFilter.DateTo,
            AcademicSessionId = rawFilter.AcademicSessionId,
            SchoolId = rawFilter.SchoolId,
            BranchId = rawFilter.BranchId,
            GradeClassId = rawFilter.GradeClassId,
            ClassSectionId = rawFilter.ClassSectionId,
            SubjectId = rawFilter.SubjectId,
            CoordinatorId = rawFilter.CoordinatorId,
            TeacherId = rawFilter.TeacherId,
            PageNumber = 1,
            PageSize = 50
        };

        // Validate tenant, school, branch, session, grade, section, subject, coordinator, teacher, date range
        var normalized = await _reportingService.ValidateAndNormalizeFilterAsync(reportFilter, scope, ct);
        EnforceAnalyticsRoleAndGrantFilters(scope, normalized);

        bool isTeacherOnly = scope.IsTeacherOnly && !scope.HasSupervisoryOrOversightAccess;
        bool isCoordinatorOnly = scope.IsCoordinatorOnly && !scope.HasSupervisoryOrOversightAccess;
        bool isSupervisorOrOversight = scope.HasSupervisoryOrOversightAccess;
        bool isManagementViewer = string.Equals(scope.RoleDisplay, "Management Viewer", StringComparison.OrdinalIgnoreCase);

        if (isCoordinatorOnly)
        {
            normalized.CoordinatorId = scope.CurrentUserId;
        }
        else if (isTeacherOnly)
        {
            normalized.TeacherId = scope.CurrentUserId;
            normalized.AssignedToUserId = scope.CurrentUserId;
        }

        string dashboardMode = ResolveDashboardMode(scope, isManagementViewer);
        bool isReadOnly = scope.IsSchoolAdminOversight ||
                          scope.IsPlatformAdmin ||
                          scope.IsOwnerOrOrgWide ||
                          isManagementViewer;

        var reportMeta = await _reportingService.GetFilterMetadataCoreAsync(scope, ct);
        var tzId = ReportingService.ResolvePrimaryTimeZone(scope);
        var tz = SchoolDateTimeHelper.ResolveTimeZone(tzId);
        var nowUtc = DateTime.UtcNow;
        var nowLocal = TimeZoneInfo.ConvertTimeFromUtc(nowUtc, tz);
        var localToday = nowLocal.Date;

        var (schoolName, branchName, scopeSummary) = ResolveScopeDisplay(scope, normalized);
        var sessionSummary = ResolveSessionSummary(normalized.AcademicSessionId, reportMeta.AcademicSessions);
        var periodSummary = FormatPeriodSummary(normalized.DateFrom, normalized.DateTo);

        var metadata = BuildDashboardMetadata(scope, reportMeta, isTeacherOnly);

        var dto = new DashboardAnalyticsDto
        {
            Context = new DashboardAnalyticsContextDto
            {
                RoleDisplay = scope.RoleDisplay,
                DashboardMode = dashboardMode,
                SchoolName = schoolName,
                BranchName = branchName,
                ScopeSummary = scopeSummary,
                PeriodSummary = periodSummary,
                SessionSummary = sessionSummary,
                SchoolTimeZoneId = tzId,
                GeneratedAtUtc = nowUtc,
                GeneratedAtLocal = nowLocal,
                LastUpdatedDisplay = nowLocal.ToString("MMM d, yyyy h:mm:ss tt"),
                Granularity = granularity,
                IsReadOnly = isReadOnly,
                RequiresSupportContext = false,
                FreshnessNote = "Fresh on-demand SQL snapshot (School Local Time)",
                CachePolicy = "private, no-store"
            },
            AppliedFilter = new DashboardAppliedFilterDto
            {
                DateFrom = normalized.DateFrom,
                DateTo = normalized.DateTo,
                AcademicSessionId = normalized.AcademicSessionId,
                SchoolId = normalized.SchoolId,
                BranchId = normalized.BranchId,
                GradeClassId = normalized.GradeClassId,
                ClassSectionId = normalized.ClassSectionId,
                SubjectId = normalized.SubjectId,
                CoordinatorId = normalized.CoordinatorId,
                TeacherId = normalized.TeacherId,
                Granularity = granularity
            },
            Metadata = metadata
        };

        // 1. Corrective Actions (all roles in scope, enforcing Teacher/Coordinator own + release privacy)
        dto.CorrectiveActions = await BuildCorrectiveActionsAnalyticsAsync(scope, normalized, isSupervisorOrOversight, ct);

        // 2. Teacher Forms Progress (supervisors/oversight and teachers)
        if (isSupervisorOrOversight || isTeacherOnly)
        {
            dto.TeacherFormsProgress = await BuildTeacherFormsAnalyticsAsync(scope, normalized, isTeacherOnly, localToday, ct);
        }

        // 3. Teacher Observations (supervisors/oversight and teachers)
        if (scope.CanViewTeacherObservations)
        {
            dto.TeacherObservations = await BuildTeacherObservationAnalyticsAsync(
                scope, normalized, isTeacherOnly, granularity, localToday, tz, ct);
        }

        int actionablePendingReviewsCount = 0;

        // 4. Assessment Status Distribution, Completion Trend & Coordinator Comparison (never shown to Teacher-only)
        if (!isTeacherOnly)
        {
            var (occQuery, instQuery) = await _reportingService.BuildScopedAssessmentQueriesAsync(
                scope, normalized, targetTypeOverride: null, ct);

            var (statusDist, minScheduledDate, maxScheduledDate, precomputedPendingReviews) = await BuildStatusDistributionAsync(
                scope, normalized, occQuery, instQuery, isCoordinatorOnly, isSupervisorOrOversight, ct);
            dto.AssessmentStatusDistribution = statusDist;
            actionablePendingReviewsCount = precomputedPendingReviews;

            dto.CompletionTrend = await BuildCompletionTrendAsync(
                scope, normalized, occQuery, instQuery, granularity, localToday, tz, minScheduledDate, maxScheduledDate, ct);

            dto.CoordinatorComparison = await BuildCoordinatorAnalyticsAsync(
                scope, normalized, isCoordinatorOnly, ct);
        }

        // 5. Student Progress (supervisors/oversight only)
        if (scope.CanViewStudentAssessments)
        {
            dto.StudentProgress = await BuildStudentProgressAsync(scope, normalized, ct);
        }

        // 6. School Comparison (Owner, Principal, scoped ManagementViewer, PlatformAdmin with support context)
        if (scope.CanViewSchoolComparison)
        {
            dto.SchoolComparison = await BuildSchoolComparisonAsync(scope, normalized, ct);
        }

        // 8. Role-tailored KPI cards, Needs Attention, and Recent Activity
        dto.Kpis = BuildRoleKpiCards(dto, scope, normalized, dashboardMode, actionablePendingReviewsCount);
        dto.NeedsAttention = await BuildNeedsAttentionAsync(dto, scope, normalized, dashboardMode, actionablePendingReviewsCount, localToday, ct);
        dto.RecentActivity = await BuildRecentActivityAsync(scope, normalized, isTeacherOnly, isCoordinatorOnly, ct);

        return dto;
    }

    private static string ResolveDashboardMode(ReportingScopeContext scope, bool isManagementViewer)
    {
        if (scope.IsPlatformAdmin) return "PlatformAdmin";
        if (isManagementViewer) return "ManagementViewer";
        if (scope.IsOwnerOrOrgWide) return "Owner";
        if (scope.IsPrincipalScope) return "Principal";
        if (scope.IsBranchSupervisorScope) return "BranchSupervisor";
        if (scope.IsSchoolAdminOversight) return "SchoolAdmin";
        if (scope.IsCoordinatorOnly) return "Coordinator";
        if (scope.IsTeacherOnly) return "Teacher";
        return "Principal";
    }

    private static void EnforceAnalyticsRoleAndGrantFilters(
        ReportingScopeContext scope,
        ReportFilterRequest normalized)
    {
        bool isTeacherOnly = scope.IsTeacherOnly && !scope.HasSupervisoryOrOversightAccess;
        bool isCoordinatorOnly = scope.IsCoordinatorOnly && !scope.HasSupervisoryOrOversightAccess;

        if (isTeacherOnly)
        {
            if (normalized.CoordinatorId.HasValue ||
                normalized.GradeClassId.HasValue ||
                normalized.ClassSectionId.HasValue ||
                normalized.SubjectId.HasValue)
            {
                throw new UnauthorizedAccessException("Teachers can only view their own assigned forms, released observations, and improvement actions.");
            }
        }

        if (isCoordinatorOnly && normalized.TeacherId.HasValue)
        {
            throw new UnauthorizedAccessException("Coordinators cannot query teacher-level observation analytics outside supervisory scope.");
        }

        if (scope.HasGranularAcademicConstraints)
        {
            if (normalized.GradeClassId.HasValue)
            {
                bool allowed = scope.GrantConstraints.Any(g =>
                    g.IsUnrestrictedInBranch ||
                    string.IsNullOrEmpty(g.ScopedGradeLower) ||
                    g.MatchingGradeIds.Contains(normalized.GradeClassId.Value));
                if (!allowed)
                    throw new UnauthorizedAccessException("The selected grade is outside your authorized scope.");
            }

            if (normalized.ClassSectionId.HasValue)
            {
                bool allowed = scope.GrantConstraints.Any(g =>
                    g.IsUnrestrictedInBranch ||
                    string.IsNullOrEmpty(g.ScopedSectionLower) ||
                    g.MatchingSectionIds.Contains(normalized.ClassSectionId.Value));
                if (!allowed)
                    throw new UnauthorizedAccessException("The selected section is outside your authorized scope.");
            }

            if (normalized.SubjectId.HasValue)
            {
                bool allowed = scope.GrantConstraints.Any(g =>
                    g.IsUnrestrictedInBranch ||
                    string.IsNullOrEmpty(g.ScopedSubjectLower) ||
                    g.MatchingSubjectIds.Contains(normalized.SubjectId.Value));
                if (!allowed)
                    throw new UnauthorizedAccessException("The selected subject is outside your authorized scope.");
            }
        }
    }

    private static (string SchoolName, string BranchName, string ScopeSummary) ResolveScopeDisplay(
        ReportingScopeContext scope,
        ReportFilterRequest filter)
    {
        if (filter.BranchId.HasValue)
        {
            var br = scope.AuthorizedBranches.FirstOrDefault(b => b.Id == filter.BranchId.Value);
            var sc = br != null ? scope.AuthorizedSchools.FirstOrDefault(s => s.Id == br.SchoolId) : null;
            var sName = sc?.Name ?? "Selected School";
            var bName = br?.Name ?? "Selected Campus";
            return (sName, bName, $"{sName} · {bName}");
        }

        if (filter.SchoolId.HasValue)
        {
            var sc = scope.AuthorizedSchools.FirstOrDefault(s => s.Id == filter.SchoolId.Value);
            var sName = sc?.Name ?? "Selected School";
            var branchesForSchool = scope.AuthorizedBranches.Where(b => b.SchoolId == filter.SchoolId.Value).ToList();
            var bName = branchesForSchool.Count == 1 ? branchesForSchool[0].Name : $"{branchesForSchool.Count} Campuses";
            return (sName, bName, $"{sName} · {bName}");
        }

        if (scope.IsCoordinatorOnly && !scope.HasSupervisoryOrOversightAccess)
        {
            var sName = scope.AuthorizedSchools.FirstOrDefault()?.Name ?? "EduScope School";
            var bName = scope.AuthorizedBranches.Count == 1 ? scope.AuthorizedBranches[0].Name : "My Scope";
            return (sName, bName, "My Assigned Workload Only");
        }

        if (scope.IsTeacherOnly && !scope.HasSupervisoryOrOversightAccess)
        {
            var sName = scope.AuthorizedSchools.FirstOrDefault()?.Name ?? "EduScope School";
            var bName = scope.AuthorizedBranches.Count == 1 ? scope.AuthorizedBranches[0].Name : "My Scope";
            return (sName, bName, "My Personal Progress & Released Feedback");
        }

        if (scope.AuthorizedSchools.Count == 1)
        {
            var sName = scope.AuthorizedSchools[0].Name;
            var bName = scope.AuthorizedBranches.Count == 1
                ? scope.AuthorizedBranches[0].Name
                : $"{scope.AuthorizedBranches.Count} Campuses";
            return (sName, bName, $"{sName} · {bName}");
        }

        return (
            $"{scope.AuthorizedSchools.Count} Authorized Schools",
            $"{scope.AuthorizedBranches.Count} Campuses",
            $"{scope.AuthorizedSchools.Count} Authorized Schools ({scope.AuthorizedBranches.Count} Campuses)");
    }

    private static string ResolveSessionSummary(Guid? sessionId, List<ReportLookupOptionDto> sessions)
    {
        if (!sessionId.HasValue)
            return "All Sessions (incl. Unassigned historical)";

        var match = sessions.FirstOrDefault(s => s.Id == sessionId.Value);
        return match != null
            ? (match.IsCurrent ? $"{match.Name} (Current)" : match.Name)
            : "Selected Session";
    }

    private static string FormatPeriodSummary(DateTime? dateFrom, DateTime? dateTo)
    {
        return (dateFrom, dateTo) switch
        {
            ({ } f, { } t) => $"{f:MMM d, yyyy} – {t:MMM d, yyyy}",
            ({ } f, null) => $"From {f:MMM d, yyyy}",
            (null, { } t) => $"Up to {t:MMM d, yyyy}",
            _ => "All Dates"
        };
    }

    private static DashboardAnalyticsMetadataDto BuildDashboardMetadata(
        ReportingScopeContext scope,
        ReportFilterMetadataDto reportMeta,
        bool isTeacherOnly)
    {
        bool showSupervisorFilters = scope.HasSupervisoryOrOversightAccess && !isTeacherOnly;

        return new DashboardAnalyticsMetadataDto
        {
            DefaultDateFrom = reportMeta.DefaultDateFrom,
            DefaultDateTo = reportMeta.DefaultDateTo,
            SchoolTimeZoneId = reportMeta.SchoolTimeZoneId,
            ShowSchoolFilter = scope.AuthorizedSchools.Count > 1,
            ShowBranchFilter = scope.AuthorizedBranches.Count > 1,
            ShowSessionFilter = reportMeta.AcademicSessions.Count > 0,
            ShowGradeFilter = !isTeacherOnly && reportMeta.Grades.Count > 0,
            ShowSectionFilter = !isTeacherOnly && reportMeta.Sections.Count > 0,
            ShowSubjectFilter = !isTeacherOnly && reportMeta.Subjects.Count > 0,
            ShowCoordinatorFilter = showSupervisorFilters && reportMeta.Coordinators.Count > 1,
            ShowTeacherFilter = showSupervisorFilters && reportMeta.Teachers.Count > 1,
            Schools = reportMeta.Schools,
            Branches = reportMeta.Branches,
            AcademicSessions = reportMeta.AcademicSessions,
            Grades = isTeacherOnly ? new List<ReportLookupOptionDto>() : reportMeta.Grades,
            Sections = isTeacherOnly ? new List<ReportLookupOptionDto>() : reportMeta.Sections,
            Subjects = isTeacherOnly ? new List<ReportLookupOptionDto>() : reportMeta.Subjects,
            Coordinators = showSupervisorFilters ? reportMeta.Coordinators : new List<ReportLookupOptionDto>(),
            Teachers = showSupervisorFilters ? reportMeta.Teachers : new List<ReportLookupOptionDto>()
        };
    }

    private async Task<(DashboardStatusDistributionDto Distribution, DateTime? MinScheduledDate, DateTime? MaxScheduledDate, int ActionablePendingReviewsCount)> BuildStatusDistributionAsync(
        ReportingScopeContext scope,
        ReportFilterRequest normalized,
        IQueryable<Domain.Entities.Tasks.TaskOccurrence> occQuery,
        IQueryable<Domain.Entities.Assessments.AssessmentInstance> instQuery,
        bool isCoordinatorOnly,
        bool isSupervisorOrOversight,
        CancellationToken ct)
    {
        var occAgg = (await occQuery
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Scheduled = g.Count(t => t.Status != TaskOccurrenceStatus.Cancelled),
                Cancelled = g.Count(t => t.Status == TaskOccurrenceStatus.Cancelled)
            })
            .ToListAsync(ct))
            .FirstOrDefault();

        int scheduledTasksCount = occAgg?.Scheduled ?? 0;
        int cancelledTasksCount = occAgg?.Cancelled ?? 0;

        var singleLocalToday = ReportingService.TryGetSingleBranchLocalToday(scope);
        bool needBounds = !normalized.DateFrom.HasValue || !normalized.DateTo.HasValue;

        bool isPrincipalTier = _tenantContext.HasRole(SystemRole.Principal) ||
                               _tenantContext.HasRole(SystemRole.AcademicHead) ||
                               (_httpContextAccessor.HttpContext?.User?.IsInRole("VicePrincipal") == true);
        bool isTier1 = _tenantContext.HasRole(SystemRole.SeniorCoordinator) ||
                       _tenantContext.HasRole(SystemRole.HOD) ||
                       (_httpContextAccessor.HttpContext?.User?.IsInRole("HeadOfDepartment") == true);
        bool filterPrincipalTier = isSupervisorOrOversight && !scope.IsPlatformAdmin && !scope.IsOwnerOrOrgWide && isPrincipalTier && !isTier1;
        bool filterTier1 = isSupervisorOrOversight && !scope.IsPlatformAdmin && !scope.IsOwnerOrOrgWide && !isPrincipalTier && isTier1;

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
                Submitted = g.Count(a => a.Status == AssessmentStatus.Submitted),
                UnderReview = g.Count(a => a.Status == AssessmentStatus.UnderReview),
                Returned = g.Count(a => a.Status == AssessmentStatus.Returned),
                Approved = g.Count(a => a.Status == AssessmentStatus.Approved),
                ScoredCount = g.Count(a => a.Status == AssessmentStatus.Approved && a.NormalizedPercentage != null),
                ScoreSum = g.Where(a => a.Status == AssessmentStatus.Approved && a.NormalizedPercentage != null)
                            .Sum(a => a.NormalizedPercentage!.Value),
                Overdue = singleLocalToday.HasValue
                    ? g.Count(a => a.TaskOccurrence != null &&
                                   a.TaskOccurrence.Status != TaskOccurrenceStatus.Cancelled &&
                                   (a.Status == AssessmentStatus.Draft || a.Status == AssessmentStatus.Returned) &&
                                   a.TaskOccurrence.DueDate < singleLocalToday.Value)
                    : 0,
                ActionablePending = isSupervisorOrOversight
                    ? g.Count(a => (a.Status == AssessmentStatus.Submitted || a.Status == AssessmentStatus.UnderReview) &&
                                   (!filterPrincipalTier || a.RequiredApprovalTiers <= 1 || a.CurrentApprovalTier >= 2) &&
                                   (!filterTier1 || a.RequiredApprovalTiers <= 1 || a.CurrentApprovalTier == 1))
                    : 0,
                MinDate = needBounds ? g.Min(a => (DateTime?)a.TaskOccurrence!.ScheduledDate) : null,
                MaxDate = needBounds ? g.Max(a => (DateTime?)a.TaskOccurrence!.ScheduledDate) : null
            })
            .ToListAsync(ct))
            .FirstOrDefault();

        int overdueCount = singleLocalToday.HasValue
            ? (agg?.Overdue ?? 0)
            : (agg != null && agg.Total > 0
                ? await instQuery.CountAsync(ReportingService.BuildAssessmentOverdueExpression(scope), ct)
                : 0);

        int total = agg?.Total ?? 0;
        int notStarted = agg?.NotStarted ?? 0;
        int inProgress = agg?.InProgress ?? 0;
        int submitted = agg?.Submitted ?? 0;
        int underReview = agg?.UnderReview ?? 0;
        int returned = agg?.Returned ?? 0;
        int approved = agg?.Approved ?? 0;

        var filterQuery = DashboardAnalyticsCalculator.BuildDrillDownQuery(
            normalized.DateFrom, normalized.DateTo, normalized.AcademicSessionId,
            normalized.SchoolId, normalized.BranchId, normalized.GradeClassId,
            normalized.ClassSectionId, normalized.SubjectId);

        string BuildStatusUrl(string rptStatus, string coordTab)
        {
            if (isCoordinatorOnly)
                return $"/tasks?tab={coordTab}";

            var sep = string.IsNullOrEmpty(filterQuery) ? string.Empty : "&" + filterQuery;
            return $"/reports?report={ReportTypes.AssessmentSummary}&status={rptStatus}{sep}";
        }

        var segments = new List<DashboardChartSegmentDto>
        {
            new()
            {
                Key = "not_started",
                Label = "Not Started (Draft)",
                Count = notStarted,
                Percentage = DashboardAnalyticsCalculator.ComputeSharePercentage(notStarted, total),
                Color = "#94a3b8",
                DrillDownUrl = BuildStatusUrl("notstarted", "todo")
            },
            new()
            {
                Key = "in_progress",
                Label = "In Progress",
                Count = inProgress,
                Percentage = DashboardAnalyticsCalculator.ComputeSharePercentage(inProgress, total),
                Color = "#f59e0b",
                DrillDownUrl = BuildStatusUrl("inprogress", "in-progress")
            },
            new()
            {
                Key = "submitted",
                Label = "Submitted — Awaiting Review",
                Count = submitted,
                Percentage = DashboardAnalyticsCalculator.ComputeSharePercentage(submitted, total),
                Color = "#2863e6",
                DrillDownUrl = isCoordinatorOnly ? "/tasks?tab=submitted" : "/reviews"
            },
            new()
            {
                Key = "under_review",
                Label = "Under Review — Awaiting Final Approval",
                Count = underReview,
                Percentage = DashboardAnalyticsCalculator.ComputeSharePercentage(underReview, total),
                Color = "#7556b7",
                DrillDownUrl = isCoordinatorOnly ? "/tasks?tab=submitted" : "/reviews"
            },
            new()
            {
                Key = "returned",
                Label = "Returned",
                Count = returned,
                Percentage = DashboardAnalyticsCalculator.ComputeSharePercentage(returned, total),
                Color = "#bf4351",
                DrillDownUrl = BuildStatusUrl("returned", "action-needed")
            },
            new()
            {
                Key = "approved",
                Label = "Finally Approved",
                Count = approved,
                Percentage = DashboardAnalyticsCalculator.ComputeSharePercentage(approved, total),
                Color = "#16866a",
                DrillDownUrl = BuildStatusUrl("approved", "approved")
            }
        };

        return (new DashboardStatusDistributionDto
        {
            Title = isCoordinatorOnly ? "My Assessment Status Distribution" : "Assessment Status Distribution",
            DateBasisLabel = "Cohort by Scheduled Date (school calendar date)",
            GrainLabel = "Individual Assessment Instances (parent TaskOccurrences shown separately)",
            ScheduledTasksCount = scheduledTasksCount,
            CancelledTasksCount = cancelledTasksCount,
            TotalAssessmentsCount = total,
            NotStartedCount = notStarted,
            InProgressCount = inProgress,
            SubmittedCount = submitted,
            UnderReviewCount = underReview,
            ReturnedCount = returned,
            ApprovedCount = approved,
            OverdueCount = overdueCount,
            CompletionRate = ReportingMetricsCalculator.ComputeCompletionRate(approved, total),
            AverageApprovedScore = ReportingMetricsCalculator.ComputeWeightedAverageScore(agg?.ScoreSum ?? 0m, agg?.ScoredCount ?? 0),
            ScoredAssessmentsCount = agg?.ScoredCount ?? 0,
            Segments = segments
        }, agg?.MinDate, agg?.MaxDate, agg?.ActionablePending ?? 0);
    }

    private async Task<DashboardTrendChartDto> BuildCompletionTrendAsync(
        ReportingScopeContext scope,
        ReportFilterRequest normalized,
        IQueryable<Domain.Entities.Tasks.TaskOccurrence> occQuery,
        IQueryable<Domain.Entities.Assessments.AssessmentInstance> instQuery,
        string granularity,
        DateTime localToday,
        TimeZoneInfo tz,
        DateTime? precomputedMinDate,
        DateTime? precomputedMaxDate,
        CancellationToken ct)
    {
        // Determine effective bucket window
        DateTime windowStart;
        DateTime windowEnd;
        if (normalized.DateFrom.HasValue && normalized.DateTo.HasValue)
        {
            windowStart = normalized.DateFrom.Value.Date;
            windowEnd = normalized.DateTo.Value.Date;
        }
        else
        {
            if (precomputedMinDate == null || precomputedMaxDate == null)
            {
                windowStart = normalized.DateFrom?.Date ?? new DateTime(localToday.Year, localToday.Month, 1).AddMonths(-5);
                windowEnd = normalized.DateTo?.Date ?? localToday;
            }
            else
            {
                windowStart = normalized.DateFrom?.Date ?? precomputedMinDate.Value.Date;
                windowEnd = normalized.DateTo?.Date ?? (precomputedMaxDate.Value.Date > localToday ? precomputedMaxDate.Value.Date : localToday);
            }
        }

        var bucketDefs = DashboardAnalyticsCalculator.GenerateDateBuckets(windowStart, windowEnd, granularity);
        if (bucketDefs.Count == 0)
        {
            return new DashboardTrendChartDto { Granularity = granularity };
        }

        var minBound = bucketDefs[0].PeriodStart;
        var maxBoundExcl = bucketDefs[^1].PeriodEnd.AddDays(1);

        var occByDay = await occQuery
            .Where(t => t.Status != TaskOccurrenceStatus.Cancelled &&
                        t.ScheduledDate >= minBound &&
                        t.ScheduledDate < maxBoundExcl)
            .GroupBy(t => t.ScheduledDate.Date)
            .Select(g => new { Day = g.Key, TasksCount = g.Count() })
            .ToListAsync(ct);

        var instByDay = await instQuery
            .Where(a => a.TaskOccurrence!.ScheduledDate >= minBound &&
                        a.TaskOccurrence.ScheduledDate < maxBoundExcl)
            .GroupBy(a => a.TaskOccurrence!.ScheduledDate.Date)
            .Select(g => new
            {
                Day = g.Key,
                EligibleCount = g.Count(),
                ApprovedCount = g.Count(a => a.Status == AssessmentStatus.Approved),
                ScoredCount = g.Count(a => a.Status == AssessmentStatus.Approved && a.NormalizedPercentage != null),
                ScoreSum = g.Where(a => a.Status == AssessmentStatus.Approved && a.NormalizedPercentage != null)
                            .Sum(a => a.NormalizedPercentage!.Value)
            })
            .ToListAsync(ct);

        // Separate historical approval event dates from AssessmentApprovalHistory
        var (startUtc, endUtcExcl) = ReportingMetricsCalculator.ResolveInclusiveUtcRange(
            bucketDefs[0].PeriodStart, bucketDefs[^1].PeriodEnd, ReportingService.ResolvePrimaryTimeZone(scope));

        var eligibleIdsQuery = instQuery.Select(a => a.Id);
        var historyApprovalTimestamps = await _context.AssessmentApprovalHistories.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(h => h.TenantId == scope.TenantId &&
                        h.Decision == ApprovalDecision.Approved &&
                        h.NextStatus == AssessmentStatus.Approved &&
                        eligibleIdsQuery.Contains(h.AssessmentInstanceId) &&
                        (!startUtc.HasValue || h.DecidedAtUtc >= startUtc.Value) &&
                        (!endUtcExcl.HasValue || h.DecidedAtUtc < endUtcExcl.Value))
            .Select(h => h.DecidedAtUtc)
            .ToListAsync(ct);

        var occMap = new Dictionary<string, int>();
        foreach (var o in occByDay)
        {
            var key = DashboardAnalyticsCalculator.ResolveBucketKey(o.Day, granularity);
            occMap[key] = occMap.GetValueOrDefault(key) + o.TasksCount;
        }

        var instMap = new Dictionary<string, (int Eligible, int Approved, int Scored, decimal ScoreSum)>();
        foreach (var i in instByDay)
        {
            var key = DashboardAnalyticsCalculator.ResolveBucketKey(i.Day, granularity);
            instMap.TryGetValue(key, out var cur);
            instMap[key] = (cur.Eligible + i.EligibleCount, cur.Approved + i.ApprovedCount, cur.Scored + i.ScoredCount, cur.ScoreSum + i.ScoreSum);
        }

        var eventMap = new Dictionary<string, int>();
        foreach (var ts in historyApprovalTimestamps)
        {
            var localDay = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(ts, DateTimeKind.Utc), tz).Date;
            var key = DashboardAnalyticsCalculator.ResolveBucketKey(localDay, granularity);
            eventMap[key] = eventMap.GetValueOrDefault(key) + 1;
        }

        var points = bucketDefs.Select(b =>
        {
            occMap.TryGetValue(b.BucketKey, out var schedTasks);
            instMap.TryGetValue(b.BucketKey, out var instAgg);
            eventMap.TryGetValue(b.BucketKey, out var events);

            return new DashboardTrendPointDto
            {
                BucketKey = b.BucketKey,
                Label = b.Label,
                PeriodStart = b.PeriodStart,
                PeriodEnd = b.PeriodEnd,
                ScheduledTasksCount = schedTasks,
                EligibleAssessmentsCount = instAgg.Eligible,
                FinallyApprovedCount = instAgg.Approved,
                CompletionRate = ReportingMetricsCalculator.ComputeCompletionRate(instAgg.Approved, instAgg.Eligible),
                ScoredApprovedCount = instAgg.Scored,
                AverageApprovedScore = ReportingMetricsCalculator.ComputeWeightedAverageScore(instAgg.ScoreSum, instAgg.Scored),
                ApprovalEventsCount = events
            };
        }).ToList();

        return new DashboardTrendChartDto
        {
            Title = "Assessment Completion Trend",
            CohortDateBasisLabel = "ScheduledDate cohort (current final approval status of assessments scheduled in each period)",
            EventDateBasisLabel = "Approval decision events (AssessmentApprovalHistory approvals occurring in each period)",
            Granularity = granularity,
            Buckets = points
        };
    }

    private async Task<DashboardCoordinatorAnalyticsDto> BuildCoordinatorAnalyticsAsync(
        ReportingScopeContext scope,
        ReportFilterRequest normalized,
        bool isCoordinatorOnly,
        CancellationToken ct)
    {
        var coordFilter = new ReportFilterRequest
        {
            DateFrom = normalized.DateFrom,
            DateTo = normalized.DateTo,
            AcademicSessionId = normalized.AcademicSessionId,
            SchoolId = normalized.SchoolId,
            BranchId = normalized.BranchId,
            GradeClassId = normalized.GradeClassId,
            ClassSectionId = normalized.ClassSectionId,
            SubjectId = normalized.SubjectId,
            CoordinatorId = normalized.CoordinatorId,
            SortBy = "assigned",
            SortDir = "desc",
            PageNumber = 1,
            PageSize = 25
        };

        var report = await _reportingService.GetCoordinatorWorkloadForDashboardAsync(scope, normalized, coordFilter, ct);

        return new DashboardCoordinatorAnalyticsDto
        {
            Title = isCoordinatorOnly ? "My Workload Summary" : "Coordinator Workload Comparison",
            DateBasisLabel = report.Context.DateBasisLabel,
            GrainLabel = "Individual Assessment Instances per Coordinator",
            IsOwnOnly = isCoordinatorOnly,
            CoordinatorsCount = report.Summary.CoordinatorsCount,
            TotalScheduledTasksCount = report.Summary.ScheduledTasksCount,
            TotalAssessmentsCount = report.Summary.AssignedAssessmentCount,
            TotalSubmittedCount = report.Summary.SubmittedAwaitingReviewCount,
            TotalApprovedCount = report.Summary.ApprovedCount,
            TotalPendingCount = report.Summary.PendingCount,
            TotalReturnedCount = report.Summary.CurrentlyReturnedCount,
            TotalOverdueCount = report.Summary.OverdueCount,
            OverallCompletionRate = report.Summary.CompletionRate,
            Items = report.Rows.Items.Select(r => new DashboardCoordinatorBarDto
            {
                CoordinatorUserId = r.CoordinatorUserId,
                CoordinatorName = r.CoordinatorName,
                BranchName = r.BranchName,
                ScheduledTasksCount = r.ScheduledTasksCount,
                AssessmentCount = r.AssignedAssessmentCount,
                NotStartedCount = r.NotStartedCount,
                InProgressCount = r.InProgressCount,
                SubmittedAwaitingReviewCount = r.SubmittedAwaitingReviewCount,
                ApprovedCount = r.ApprovedCount,
                ReturnedCount = r.CurrentlyReturnedCount,
                PendingCount = r.PendingCount,
                OverdueCount = r.OverdueCount,
                CompletionRate = r.CompletionRate,
                DrillDownUrl = r.DrillDownUrl
            }).ToList()
        };
    }

    private async Task<DashboardTeacherObservationAnalyticsDto> BuildTeacherObservationAnalyticsAsync(
        ReportingScopeContext scope,
        ReportFilterRequest normalized,
        bool isTeacherSelfView,
        string granularity,
        DateTime localToday,
        TimeZoneInfo tz,
        CancellationToken ct)
    {
        var (_, instQuery) = await _reportingService.BuildScopedAssessmentQueriesAsync(
            scope, normalized, targetTypeOverride: AssessmentTargetType.Teacher, ct);

        if (isTeacherSelfView)
        {
            instQuery = instQuery.Where(a =>
                a.TargetId == scope.CurrentUserId &&
                a.Status == AssessmentStatus.Approved &&
                a.IsReleased);
        }

        bool needMinObsDate = !normalized.DateFrom.HasValue;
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
                            .Sum(a => a.NormalizedPercentage!.Value),
                MinScheduledDate = needMinObsDate ? g.Min(a => (DateTime?)a.TaskOccurrence!.ScheduledDate) : null
            })
            .ToListAsync(ct))
            .FirstOrDefault();

        int total = agg?.Total ?? 0;
        int awaitingReview = isTeacherSelfView ? 0 : (agg?.AwaitingReview ?? 0);
        int approved = agg?.Approved ?? 0;
        int awaitingRelease = isTeacherSelfView ? 0 : (agg?.AwaitingRelease ?? 0);
        int released = agg?.Released ?? 0;
        int acknowledged = agg?.Acknowledged ?? 0;
        int releasedNotAck = agg?.ReleasedNotAcknowledged ?? 0;

        var segments = isTeacherSelfView
            ? new List<DashboardChartSegmentDto>
            {
                new()
                {
                    Key = "acknowledged",
                    Label = "Acknowledged",
                    Count = acknowledged,
                    Percentage = DashboardAnalyticsCalculator.ComputeSharePercentage(acknowledged, released),
                    Color = "#16866a",
                    DrillDownUrl = "/observations?tab=acknowledged"
                },
                new()
                {
                    Key = "awaiting_ack",
                    Label = "Awaiting Acknowledgement",
                    Count = releasedNotAck,
                    Percentage = DashboardAnalyticsCalculator.ComputeSharePercentage(releasedNotAck, released),
                    Color = "#2863e6",
                    DrillDownUrl = "/observations?tab=awaiting_acknowledgement"
                }
            }
            : new List<DashboardChartSegmentDto>
            {
                new()
                {
                    Key = "awaiting_review",
                    Label = "Awaiting Review",
                    Count = awaitingReview,
                    Percentage = DashboardAnalyticsCalculator.ComputeSharePercentage(awaitingReview, total),
                    Color = "#7556b7",
                    DrillDownUrl = "/reviews?targetType=Teacher"
                },
                new()
                {
                    Key = "awaiting_release",
                    Label = "Approved — Awaiting Release",
                    Count = awaitingRelease,
                    Percentage = DashboardAnalyticsCalculator.ComputeSharePercentage(awaitingRelease, total),
                    Color = "#f59e0b",
                    DrillDownUrl = "/observations?tab=awaiting_release"
                },
                new()
                {
                    Key = "released_not_ack",
                    Label = "Released — Not Acknowledged",
                    Count = releasedNotAck,
                    Percentage = DashboardAnalyticsCalculator.ComputeSharePercentage(releasedNotAck, total),
                    Color = "#2863e6",
                    DrillDownUrl = "/observations?tab=released"
                },
                new()
                {
                    Key = "acknowledged",
                    Label = "Released & Acknowledged",
                    Count = acknowledged,
                    Percentage = DashboardAnalyticsCalculator.ComputeSharePercentage(acknowledged, total),
                    Color = "#16866a",
                    DrillDownUrl = "/observations?tab=acknowledged"
                }
            };

        // Observation Score Trend (cohort by ScheduledDate)
        DateTime winStart = normalized.DateFrom?.Date ?? new DateTime(localToday.Year, localToday.Month, 1).AddMonths(-5);
        DateTime winEnd = normalized.DateTo?.Date ?? localToday;
        if (!normalized.DateFrom.HasValue && agg?.MinScheduledDate != null && agg.MinScheduledDate.Value.Date < winStart)
        {
            winStart = agg.MinScheduledDate.Value.Date;
        }

        var bucketDefs = DashboardAnalyticsCalculator.GenerateDateBuckets(winStart, winEnd, granularity);
        var scoreTrend = new List<DashboardTrendPointDto>();
        if (bucketDefs.Count > 0)
        {
            var minB = bucketDefs[0].PeriodStart;
            var maxBExcl = bucketDefs[^1].PeriodEnd.AddDays(1);

            var obsByDay = await instQuery
                .Where(a => a.TaskOccurrence!.ScheduledDate >= minB && a.TaskOccurrence.ScheduledDate < maxBExcl)
                .GroupBy(a => a.TaskOccurrence!.ScheduledDate.Date)
                .Select(g => new
                {
                    Day = g.Key,
                    Total = g.Count(),
                    Approved = g.Count(a => a.Status == AssessmentStatus.Approved),
                    Scored = g.Count(a => a.Status == AssessmentStatus.Approved && a.NormalizedPercentage != null),
                    ScoreSum = g.Where(a => a.Status == AssessmentStatus.Approved && a.NormalizedPercentage != null)
                                .Sum(a => a.NormalizedPercentage!.Value)
                })
                .ToListAsync(ct);

            var obsMap = new Dictionary<string, (int Total, int Approved, int Scored, decimal Sum)>();
            foreach (var d in obsByDay)
            {
                var k = DashboardAnalyticsCalculator.ResolveBucketKey(d.Day, granularity);
                obsMap.TryGetValue(k, out var cur);
                obsMap[k] = (cur.Total + d.Total, cur.Approved + d.Approved, cur.Scored + d.Scored, cur.Sum + d.ScoreSum);
            }

            scoreTrend = bucketDefs.Select(b =>
            {
                obsMap.TryGetValue(b.BucketKey, out var aggB);
                return new DashboardTrendPointDto
                {
                    BucketKey = b.BucketKey,
                    Label = b.Label,
                    PeriodStart = b.PeriodStart,
                    PeriodEnd = b.PeriodEnd,
                    EligibleAssessmentsCount = aggB.Total,
                    FinallyApprovedCount = aggB.Approved,
                    CompletionRate = ReportingMetricsCalculator.ComputeCompletionRate(aggB.Approved, aggB.Total),
                    ScoredApprovedCount = aggB.Scored,
                    AverageApprovedScore = ReportingMetricsCalculator.ComputeWeightedAverageScore(aggB.Sum, aggB.Scored)
                };
            }).ToList();
        }

        return new DashboardTeacherObservationAnalyticsDto
        {
            Title = isTeacherSelfView ? "My Released Observation Feedback" : "Teacher Observation Quality",
            DateBasisLabel = "Cohort by Scheduled Date (school calendar date)",
            IsTeacherSelfView = isTeacherSelfView,
            TotalObservationsCount = total,
            AwaitingReviewCount = awaitingReview,
            ApprovedCount = approved,
            AwaitingReleaseCount = awaitingRelease,
            ReleasedCount = released,
            AcknowledgedCount = acknowledged,
            ReleasedNotAcknowledgedCount = releasedNotAck,
            ScoredObservationsCount = agg?.ScoredCount ?? 0,
            AverageApprovedScore = ReportingMetricsCalculator.ComputeWeightedAverageScore(agg?.ScoreSum ?? 0m, agg?.ScoredCount ?? 0),
            StatusSegments = segments,
            ScoreTrend = scoreTrend
        };
    }

    private async Task<DashboardStudentProgressDto> BuildStudentProgressAsync(
        ReportingScopeContext scope,
        ReportFilterRequest normalized,
        CancellationToken ct)
    {
        var stuFilter = new ReportFilterRequest
        {
            DateFrom = normalized.DateFrom,
            DateTo = normalized.DateTo,
            AcademicSessionId = normalized.AcademicSessionId,
            SchoolId = normalized.SchoolId,
            BranchId = normalized.BranchId,
            GradeClassId = normalized.GradeClassId,
            ClassSectionId = normalized.ClassSectionId,
            SubjectId = normalized.SubjectId,
            CoordinatorId = normalized.CoordinatorId,
            PageNumber = 1,
            PageSize = 10
        };

        var report = await _reportingService.GetStudentAssessmentsForDashboardAsync(scope, normalized, stuFilter, ct);
        var s = report.Summary;

        return new DashboardStudentProgressDto
        {
            Title = "Student Assessment Progress",
            DateBasisLabel = report.Context.DateBasisLabel,
            ScheduledTasksCount = s.ScheduledTasksCount,
            DistinctStudentsAssessed = s.DistinctStudentsAssessed,
            AssessmentCount = s.AssessmentCount,
            DraftOrInProgressCount = s.DraftOrInProgressCount,
            AwaitingReviewCount = s.AwaitingReviewCount,
            ApprovedCount = s.ApprovedCount,
            ReturnedCount = s.ReturnedCount,
            OverdueCount = s.OverdueCount,
            CompletionRate = s.CompletionRate,
            ScoredAssessmentsCount = s.ScoredAssessmentsCount,
            AverageApprovedScore = s.AverageApprovedScore,
            GradeSectionSummaries = report.GradeSectionBreakdown
        };
    }

    private async Task<DashboardCorrectiveActionAnalyticsDto> BuildCorrectiveActionsAnalyticsAsync(
        ReportingScopeContext scope,
        ReportFilterRequest normalized,
        bool isSupervisorOrOversight,
        CancellationToken ct)
    {
        var query = _context.CorrectiveActions.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(a => !a.IsDeleted &&
                        a.TenantId == scope.TenantId &&
                        scope.AllowedSchoolIds.Contains(a.SchoolId) &&
                        scope.AllowedBranchIds.Contains(a.BranchId));

        if (!isSupervisorOrOversight)
        {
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

        var singleLocalToday = ReportingService.TryGetSingleBranchLocalToday(scope);

        var grouped = await query
            .GroupBy(a => new { a.Priority, a.Status })
            .Select(g => new
            {
                g.Key.Priority,
                g.Key.Status,
                Count = g.Count(),
                ClosedLate = g.Count(a => (a.Status == ActionStatus.Closed || a.Status == ActionStatus.Resolved) && a.WasClosedLate),
                OverdueCount = singleLocalToday.HasValue
                    ? g.Count(a => a.Status != ActionStatus.Closed &&
                                   a.Status != ActionStatus.Resolved &&
                                   a.Status != ActionStatus.Cancelled &&
                                   a.DueDate < singleLocalToday.Value)
                    : 0
            })
            .ToListAsync(ct);

        Dictionary<ActionPriority, int> overdueByPriority;
        if (singleLocalToday.HasValue)
        {
            overdueByPriority = grouped
                .GroupBy(x => x.Priority)
                .ToDictionary(g => g.Key, g => g.Sum(x => x.OverdueCount));
        }
        else
        {
            var overduePred = ReportingService.BuildCorrectiveActionOverdueExpression(scope);
            overdueByPriority = await query
                .Where(overduePred)
                .GroupBy(a => a.Priority)
                .Select(g => new { Priority = g.Key, OverdueCount = g.Count() })
                .ToDictionaryAsync(x => x.Priority, x => x.OverdueCount, ct);
        }

        int total = grouped.Sum(x => x.Count);
        int open = grouped.Where(x => x.Status == ActionStatus.Open).Sum(x => x.Count);
        int inProgress = grouped.Where(x => x.Status == ActionStatus.InProgress).Sum(x => x.Count);
        int awaitingVerification = grouped.Where(x => x.Status == ActionStatus.UnderReview).Sum(x => x.Count);
        int returnedForWork = grouped.Where(x => x.Status == ActionStatus.ReturnedForWork).Sum(x => x.Count);
        int closed = grouped.Where(x => x.Status == ActionStatus.Closed || x.Status == ActionStatus.Resolved).Sum(x => x.Count);
        int cancelled = grouped.Where(x => x.Status == ActionStatus.Cancelled).Sum(x => x.Count);
        int closedLate = grouped.Sum(x => x.ClosedLate);
        int overdueOpen = overdueByPriority.Values.Sum();
        int eligibleForClosure = Math.Max(0, total - cancelled);

        var segments = new List<DashboardChartSegmentDto>
        {
            new()
            {
                Key = "open",
                Label = "Open",
                Count = open,
                Percentage = DashboardAnalyticsCalculator.ComputeSharePercentage(open, total),
                Color = "#b67812",
                DrillDownUrl = "/corrective-actions?tab=open"
            },
            new()
            {
                Key = "in_progress",
                Label = "In Progress",
                Count = inProgress,
                Percentage = DashboardAnalyticsCalculator.ComputeSharePercentage(inProgress, total),
                Color = "#2863e6",
                DrillDownUrl = "/corrective-actions?tab=inprogress"
            },
            new()
            {
                Key = "awaiting_verification",
                Label = "Awaiting Verification",
                Count = awaitingVerification,
                Percentage = DashboardAnalyticsCalculator.ComputeSharePercentage(awaitingVerification, total),
                Color = "#7556b7",
                DrillDownUrl = "/corrective-actions?tab=underreview"
            },
            new()
            {
                Key = "returned_for_work",
                Label = "Returned for More Work",
                Count = returnedForWork,
                Percentage = DashboardAnalyticsCalculator.ComputeSharePercentage(returnedForWork, total),
                Color = "#bf4351",
                DrillDownUrl = "/corrective-actions?tab=returnedforwork"
            },
            new()
            {
                Key = "closed",
                Label = "Closed",
                Count = closed,
                Percentage = DashboardAnalyticsCalculator.ComputeSharePercentage(closed, total),
                Color = "#16866a",
                DrillDownUrl = "/corrective-actions?tab=closed"
            }
        };

        var priorities = new[] { ActionPriority.Critical, ActionPriority.High, ActionPriority.Medium, ActionPriority.Low };
        var priorityRows = priorities.Select(p =>
        {
            var rows = grouped.Where(g => g.Priority == p).ToList();
            return new DashboardPriorityStatusDto
            {
                Priority = p.ToString(),
                TotalCount = rows.Sum(r => r.Count),
                OpenCount = rows.Where(r => r.Status == ActionStatus.Open).Sum(r => r.Count),
                InProgressCount = rows.Where(r => r.Status == ActionStatus.InProgress).Sum(r => r.Count),
                AwaitingVerificationCount = rows.Where(r => r.Status == ActionStatus.UnderReview).Sum(r => r.Count),
                ReturnedForWorkCount = rows.Where(r => r.Status == ActionStatus.ReturnedForWork).Sum(r => r.Count),
                ClosedCount = rows.Where(r => r.Status == ActionStatus.Closed || r.Status == ActionStatus.Resolved).Sum(r => r.Count),
                OverdueCount = overdueByPriority.GetValueOrDefault(p)
            };
        }).ToList();

        return new DashboardCorrectiveActionAnalyticsDto
        {
            Title = isSupervisorOrOversight ? "Corrective Actions" : "My Improvement Actions",
            DateBasisLabel = "Authoritative current state (Due Date in school calendar)",
            TotalActionsCount = total,
            OpenCount = open,
            InProgressCount = inProgress,
            AwaitingVerificationCount = awaitingVerification,
            ReturnedForWorkCount = returnedForWork,
            ClosedCount = closed,
            CancelledCount = cancelled,
            OverdueOpenCount = overdueOpen,
            ClosedLateCount = closedLate,
            EligibleForClosureCount = eligibleForClosure,
            ClosureRate = ReportingMetricsCalculator.ComputeCompletionRate(closed, eligibleForClosure),
            StatusSegments = segments,
            PriorityBreakdown = priorityRows
        };
    }

    private async Task<DashboardSchoolComparisonDto> BuildSchoolComparisonAsync(
        ReportingScopeContext scope,
        ReportFilterRequest normalized,
        CancellationToken ct)
    {
        var cmpFilter = new ReportFilterRequest
        {
            DateFrom = normalized.DateFrom,
            DateTo = normalized.DateTo,
            AcademicSessionId = normalized.AcademicSessionId,
            SchoolId = normalized.SchoolId,
            BranchId = normalized.BranchId,
            GradeClassId = normalized.GradeClassId,
            ClassSectionId = normalized.ClassSectionId,
            SubjectId = normalized.SubjectId,
            SortBy = "completion",
            SortDir = "desc"
        };

        var report = await _reportingService.GetSchoolComparisonForDashboardAsync(scope, normalized, cmpFilter, ct);
        var s = report.Summary;

        return new DashboardSchoolComparisonDto
        {
            Title = report.Schools.Count == 1 ? "School Performance Overview" : "Authorized School Comparison",
            DateBasisLabel = report.Context.DateBasisLabel,
            IsSingleSchool = report.Schools.Count == 1,
            HasSmallSampleWarning = report.Schools.Any(sc => sc.AssessmentCount > 0 && sc.AssessmentCount < 5),
            TotalSchoolsCount = s.TotalSchoolsCount,
            TotalBranchesCount = s.TotalBranchesCount,
            TotalScheduledTasksCount = s.TotalScheduledTasksCount,
            TotalAssessmentsCount = s.TotalAssessmentsCount,
            TotalApprovedCount = s.TotalApprovedCount,
            TotalOverdueAssessmentsCount = s.TotalOverdueAssessmentsCount,
            OverallCompletionRate = s.OverallCompletionRate,
            TotalScoredAssessmentsCount = s.TotalScoredAssessmentsCount,
            OverallAverageApprovedScore = s.OverallAverageApprovedScore,
            TotalApprovedTeacherObservationsCount = s.TotalApprovedTeacherObservationsCount,
            TotalReleasedTeacherObservationsCount = s.TotalReleasedTeacherObservationsCount,
            TotalOpenCorrectiveActionsCount = s.TotalOpenCorrectiveActionsCount,
            TotalOverdueCorrectiveActionsCount = s.TotalOverdueCorrectiveActionsCount,
            Schools = report.Schools
        };
    }

    private async Task<DashboardTeacherFormsAnalyticsDto> BuildTeacherFormsAnalyticsAsync(
        ReportingScopeContext scope,
        ReportFilterRequest normalized,
        bool isTeacherOnly,
        DateTime localToday,
        CancellationToken ct)
    {
        var query = _context.TeacherForms.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(f => !f.IsDeleted &&
                        f.TenantId == scope.TenantId &&
                        scope.AllowedSchoolIds.Contains(f.SchoolId) &&
                        scope.AllowedBranchIds.Contains(f.BranchId));

        if (isTeacherOnly)
        {
            query = query.Where(f => f.TeacherUserId == scope.CurrentUserId);
        }

        if (normalized.SchoolId.HasValue)
            query = query.Where(f => f.SchoolId == normalized.SchoolId.Value);

        if (normalized.BranchId.HasValue)
            query = query.Where(f => f.BranchId == normalized.BranchId.Value);

        if (normalized.AcademicSessionId.HasValue)
            query = query.Where(f => f.AcademicSessionId == normalized.AcademicSessionId.Value);

        if (normalized.GradeClassId.HasValue)
        {
            var gradeName = await _context.GradeClasses.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(g => g.Id == normalized.GradeClassId.Value)
                .Select(g => g.Name)
                .FirstOrDefaultAsync(ct) ?? string.Empty;
            var gradeLower = gradeName.Trim().ToLowerInvariant();
            if (!string.IsNullOrEmpty(gradeLower))
            {
                var gradePrefix = gradeLower + "-";
                query = query.Where(f => f.GradeName.ToLower() == gradeLower || f.GradeName.ToLower().StartsWith(gradePrefix));
            }
        }

        if (normalized.ClassSectionId.HasValue)
            query = query.Where(f => f.ClassSectionId == normalized.ClassSectionId.Value);

        if (normalized.SubjectId.HasValue)
            query = query.Where(f => f.SubjectId == normalized.SubjectId.Value);

        if (scope.HasGranularAcademicConstraints && !isTeacherOnly)
        {
            var allowedSubjects = scope.GrantConstraints
                .Where(g => !string.IsNullOrEmpty(g.ScopedSubjectLower))
                .Select(g => g.ScopedSubjectLower!)
                .ToList();
            var allowedSubjectIds = scope.GrantConstraints.SelectMany(g => g.MatchingSubjectIds).Distinct().ToList();
            bool hasUnrestricted = scope.GrantConstraints.Any(g => g.IsUnrestrictedInBranch);
            if (!hasUnrestricted && (allowedSubjects.Count > 0 || allowedSubjectIds.Count > 0))
            {
                query = query.Where(f =>
                    (f.SubjectId.HasValue && allowedSubjectIds.Contains(f.SubjectId.Value)) ||
                    allowedSubjects.Contains(f.SubjectName.ToLower()));
            }
        }

        if (normalized.TeacherId.HasValue)
            query = query.Where(f => f.TeacherUserId == normalized.TeacherId.Value);

        if (normalized.DateFrom.HasValue)
        {
            var from = normalized.DateFrom.Value.Date;
            query = query.Where(f => f.FormDate >= from);
        }

        if (normalized.DateTo.HasValue)
        {
            var toExcl = normalized.DateTo.Value.Date.AddDays(1);
            query = query.Where(f => f.FormDate < toExcl);
        }

        var agg = (await query
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Total = g.Count(),
                Draft = g.Count(f => f.Status == "Draft"),
                Submitted = g.Count(f => f.Status == "Submitted"),
                Reviewed = g.Count(f => f.Status == "Reviewed"),
                OverdueDraft = g.Count(f => f.Status == "Draft" && f.DueDate != null && f.DueDate < localToday)
            })
            .ToListAsync(ct))
            .FirstOrDefault();

        int total = agg?.Total ?? 0;
        int draft = agg?.Draft ?? 0;
        int submitted = agg?.Submitted ?? 0;
        int reviewed = agg?.Reviewed ?? 0;
        int overdueDraft = agg?.OverdueDraft ?? 0;

        var recent = await query
            .OrderBy(f => f.Status == "Draft" ? 0 : (f.Status == "Submitted" ? 1 : 2))
            .ThenBy(f => f.DueDate ?? DateTime.MaxValue)
            .ThenByDescending(f => f.CreatedAtUtc)
            .Take(6)
            .Select(f => new
            {
                f.Id,
                f.Title,
                f.TeacherName,
                f.GradeName,
                f.SubjectName,
                f.Status,
                f.DueDate
            })
            .ToListAsync(ct);

        var items = recent.Select(f =>
        {
            var gs = string.Join(" · ", new[] { f.GradeName, f.SubjectName }.Where(x => !string.IsNullOrWhiteSpace(x)));
            bool isOvd = f.Status == "Draft" && f.DueDate.HasValue && f.DueDate.Value.Date < localToday;
            string url = isTeacherOnly && f.Status == "Draft"
                ? $"/teacher-forms/{f.Id}/edit"
                : $"/teacher-forms/{f.Id}";

            return new DashboardTeacherFormItemDto
            {
                FormId = f.Id,
                Title = f.Title,
                TeacherName = f.TeacherName,
                GradeSubjectLabel = string.IsNullOrWhiteSpace(gs) ? "General" : gs,
                Status = f.Status,
                DueDate = f.DueDate,
                IsOverdue = isOvd,
                DrillDownUrl = url
            };
        }).ToList();

        return new DashboardTeacherFormsAnalyticsDto
        {
            Title = isTeacherOnly ? "My Assigned Forms" : "Teacher Forms Submission Progress",
            DateBasisLabel = "Form Date (school calendar date)",
            TotalFormsCount = total,
            DraftCount = draft,
            SubmittedCount = submitted,
            ReviewedCount = reviewed,
            OverdueDraftCount = overdueDraft,
            SubmissionRate = ReportingMetricsCalculator.ComputeCompletionRate(submitted + reviewed, total),
            HasStructuredSyllabusData = false,
            LimitationNote = "Structured curriculum-unit syllabus coverage percentages are deferred; metrics reflect Teacher Form assignment, submission, and review counts.",
            RecentItems = items
        };
    }

    private async Task<int> ComputeActionablePendingReviewsCountAsync(
        ReportingScopeContext scope,
        ReportFilterRequest normalized,
        CancellationToken ct)
    {
        var (_, instQuery) = await _reportingService.BuildScopedAssessmentQueriesAsync(
            scope, normalized, targetTypeOverride: null, ct);

        var pending = instQuery.Where(a => a.Status == AssessmentStatus.Submitted || a.Status == AssessmentStatus.UnderReview);

        bool isPrincipalTier = _tenantContext.HasRole(SystemRole.Principal) ||
                               _tenantContext.HasRole(SystemRole.AcademicHead) ||
                               (_httpContextAccessor.HttpContext?.User?.IsInRole("VicePrincipal") == true);
        bool isTier1 = _tenantContext.HasRole(SystemRole.SeniorCoordinator) ||
                       _tenantContext.HasRole(SystemRole.HOD) ||
                       (_httpContextAccessor.HttpContext?.User?.IsInRole("HeadOfDepartment") == true);

        if (!scope.IsPlatformAdmin && !scope.IsOwnerOrOrgWide && isPrincipalTier && !isTier1)
        {
            pending = pending.Where(a => a.RequiredApprovalTiers <= 1 || a.CurrentApprovalTier >= 2);
        }
        else if (!scope.IsPlatformAdmin && !scope.IsOwnerOrOrgWide && !isPrincipalTier && isTier1)
        {
            pending = pending.Where(a => a.RequiredApprovalTiers <= 1 || a.CurrentApprovalTier == 1);
        }

        return await pending.CountAsync(ct);
    }

    private static List<DashboardKpiCardDto> BuildRoleKpiCards(
        DashboardAnalyticsDto dto,
        ReportingScopeContext scope,
        ReportFilterRequest normalized,
        string dashboardMode,
        int actionablePendingReviews)
    {
        var cards = new List<DashboardKpiCardDto>();
        var filterQ = DashboardAnalyticsCalculator.BuildDrillDownQuery(
            normalized.DateFrom, normalized.DateTo, normalized.AcademicSessionId,
            normalized.SchoolId, normalized.BranchId, normalized.GradeClassId,
            normalized.ClassSectionId, normalized.SubjectId);

        string ReportUrl(string rpt, string? extraK = null, string? extraV = null)
        {
            var q = DashboardAnalyticsCalculator.BuildDrillDownQuery(
                normalized.DateFrom, normalized.DateTo, normalized.AcademicSessionId,
                normalized.SchoolId, normalized.BranchId, normalized.GradeClassId,
                normalized.ClassSectionId, normalized.SubjectId, extraK, extraV);
            return string.IsNullOrEmpty(q) ? $"/reports?report={rpt}" : $"/reports?report={rpt}&{q}";
        }

        if (dashboardMode == "Teacher")
        {
            var tf = dto.TeacherFormsProgress;
            var obs = dto.TeacherObservations;
            var ca = dto.CorrectiveActions;

            cards.Add(new DashboardKpiCardDto
            {
                Key = "forms_pending",
                Title = "Forms to Complete",
                ValueDisplay = (tf?.DraftCount ?? 0).ToString(),
                NumericValue = tf?.DraftCount ?? 0,
                Subtext = $"{tf?.TotalFormsCount ?? 0} assigned · {tf?.OverdueDraftCount ?? 0} overdue",
                Tone = (tf?.OverdueDraftCount ?? 0) > 0 ? "amber" : "blue",
                DrillDownUrl = "/teacher-forms?tab=assigned"
            });

            cards.Add(new DashboardKpiCardDto
            {
                Key = "obs_released",
                Title = "Released Feedback",
                ValueDisplay = (obs?.ReleasedCount ?? 0).ToString(),
                NumericValue = obs?.ReleasedCount ?? 0,
                Subtext = obs?.AverageApprovedScore.HasValue == true
                    ? $"Avg score: {obs.AverageApprovedScore.Value:0.##}% ({obs.ScoredObservationsCount} scored)"
                    : "Approved & released to you",
                Tone = "green",
                DrillDownUrl = "/observations?tab=all"
            });

            cards.Add(new DashboardKpiCardDto
            {
                Key = "obs_awaiting_ack",
                Title = "Awaiting Acknowledgement",
                ValueDisplay = (obs?.ReleasedNotAcknowledgedCount ?? 0).ToString(),
                NumericValue = obs?.ReleasedNotAcknowledgedCount ?? 0,
                Subtext = $"{obs?.AcknowledgedCount ?? 0} already acknowledged",
                Tone = (obs?.ReleasedNotAcknowledgedCount ?? 0) > 0 ? "amber" : "default",
                DrillDownUrl = "/observations?tab=awaiting_acknowledgement"
            });

            int openActions = (ca?.OpenCount ?? 0) + (ca?.InProgressCount ?? 0) + (ca?.ReturnedForWorkCount ?? 0);
            cards.Add(new DashboardKpiCardDto
            {
                Key = "my_actions",
                Title = "My Improvement Actions",
                ValueDisplay = openActions.ToString(),
                NumericValue = openActions,
                Subtext = $"{ca?.OverdueOpenCount ?? 0} overdue · {ca?.AwaitingVerificationCount ?? 0} awaiting review",
                Tone = (ca?.OverdueOpenCount ?? 0) > 0 ? "red" : "purple",
                DrillDownUrl = "/corrective-actions?tab=open"
            });

            return cards;
        }

        if (dashboardMode == "Coordinator")
        {
            var dist = dto.AssessmentStatusDistribution;
            var ca = dto.CorrectiveActions;
            int toDo = (dist?.NotStartedCount ?? 0) + (dist?.InProgressCount ?? 0);

            cards.Add(new DashboardKpiCardDto
            {
                Key = "coord_todo",
                Title = "My Active Work",
                ValueDisplay = toDo.ToString(),
                NumericValue = toDo,
                Subtext = $"{dist?.NotStartedCount ?? 0} not started · {dist?.InProgressCount ?? 0} in progress",
                Tone = "blue",
                DrillDownUrl = "/tasks?tab=todo"
            });

            cards.Add(new DashboardKpiCardDto
            {
                Key = "coord_returned",
                Title = "Returned for Correction",
                ValueDisplay = (dist?.ReturnedCount ?? 0).ToString(),
                NumericValue = dist?.ReturnedCount ?? 0,
                Subtext = "Needs revision & resubmission",
                Tone = (dist?.ReturnedCount ?? 0) > 0 ? "amber" : "default",
                DrillDownUrl = "/tasks?tab=action-needed"
            });

            cards.Add(new DashboardKpiCardDto
            {
                Key = "coord_overdue",
                Title = "Overdue Assessments",
                ValueDisplay = (dist?.OverdueCount ?? 0).ToString(),
                NumericValue = dist?.OverdueCount ?? 0,
                Subtext = $"{dist?.SubmittedCount + dist?.UnderReviewCount ?? 0} awaiting review",
                Tone = (dist?.OverdueCount ?? 0) > 0 ? "red" : "default",
                DrillDownUrl = "/tasks?tab=overdue"
            });

            cards.Add(new DashboardKpiCardDto
            {
                Key = "coord_completion",
                Title = "My Completion Rate",
                ValueDisplay = DashboardAnalyticsCalculator.FormatPercent(dist?.CompletionRate, 1),
                NumericValue = dist?.CompletionRate,
                Subtext = $"{dist?.ApprovedCount ?? 0} approved / {dist?.TotalAssessmentsCount ?? 0} eligible",
                Tone = "green",
                DrillDownUrl = "/tasks?tab=completed"
            });

            int openActions = (ca?.OpenCount ?? 0) + (ca?.InProgressCount ?? 0) + (ca?.ReturnedForWorkCount ?? 0);
            cards.Add(new DashboardKpiCardDto
            {
                Key = "coord_actions",
                Title = "My Improvement Actions",
                ValueDisplay = openActions.ToString(),
                NumericValue = openActions,
                Subtext = $"{ca?.OverdueOpenCount ?? 0} overdue · {ca?.ClosedCount ?? 0} closed",
                Tone = (ca?.OverdueOpenCount ?? 0) > 0 ? "red" : "purple",
                DrillDownUrl = "/corrective-actions"
            });

            return cards;
        }

        if (dashboardMode == "Owner")
        {
            var cmp = dto.SchoolComparison;
            var dist = dto.AssessmentStatusDistribution;
            var obs = dto.TeacherObservations;
            var ca = dto.CorrectiveActions;

            cards.Add(new DashboardKpiCardDto
            {
                Key = "owner_schools",
                Title = "Authorized Schools",
                ValueDisplay = (cmp?.TotalSchoolsCount ?? scope.AuthorizedSchools.Count).ToString(),
                NumericValue = cmp?.TotalSchoolsCount ?? scope.AuthorizedSchools.Count,
                Subtext = $"{cmp?.TotalBranchesCount ?? scope.AuthorizedBranches.Count} campus(es) · {dist?.TotalAssessmentsCount ?? 0} assessments",
                Tone = "default",
                DrillDownUrl = "/platform/organizations"
            });

            cards.Add(new DashboardKpiCardDto
            {
                Key = "owner_completion",
                Title = "Org Completion Rate",
                ValueDisplay = DashboardAnalyticsCalculator.FormatPercent(dist?.CompletionRate, 1),
                NumericValue = dist?.CompletionRate,
                Subtext = $"{dist?.ApprovedCount ?? 0} approved / {dist?.TotalAssessmentsCount ?? 0} eligible",
                Tone = "green",
                DrillDownUrl = ReportUrl(ReportTypes.SchoolComparison)
            });

            cards.Add(new DashboardKpiCardDto
            {
                Key = "owner_avg_score",
                Title = "Weighted Avg Score",
                ValueDisplay = DashboardAnalyticsCalculator.FormatPercent(dist?.AverageApprovedScore, 2),
                NumericValue = dist?.AverageApprovedScore,
                Subtext = $"{dist?.ScoredAssessmentsCount ?? 0} scored approved assessment(s)",
                Tone = "blue",
                DrillDownUrl = ReportUrl(ReportTypes.AssessmentSummary, "status", "approved")
            });

            cards.Add(new DashboardKpiCardDto
            {
                Key = "owner_overdue",
                Title = "Overdue Workload",
                ValueDisplay = (dist?.OverdueCount ?? 0).ToString(),
                NumericValue = dist?.OverdueCount ?? 0,
                Subtext = $"{ca?.OverdueOpenCount ?? 0} overdue corrective action(s)",
                Tone = (dist?.OverdueCount ?? 0) > 0 ? "red" : "default",
                DrillDownUrl = ReportUrl(ReportTypes.AssessmentSummary, "status", "overdue")
            });

            cards.Add(new DashboardKpiCardDto
            {
                Key = "owner_obs",
                Title = "Observation Quality",
                ValueDisplay = DashboardAnalyticsCalculator.FormatPercent(obs?.AverageApprovedScore, 2),
                NumericValue = obs?.AverageApprovedScore,
                Subtext = $"{obs?.ReleasedCount ?? 0} released · {obs?.AcknowledgedCount ?? 0} acknowledged",
                Tone = "purple",
                DrillDownUrl = ReportUrl(ReportTypes.TeacherObservations)
            });

            return cards;
        }

        // Principal / AcademicHead / BranchSupervisor / SchoolAdmin / ManagementViewer / PlatformAdmin(support)
        var sDist = dto.AssessmentStatusDistribution;
        var sObs = dto.TeacherObservations;
        var sCa = dto.CorrectiveActions;

        if (!dto.Context.IsReadOnly)
        {
            cards.Add(new DashboardKpiCardDto
            {
                Key = "pending_reviews",
                Title = "Pending Reviews",
                ValueDisplay = actionablePendingReviews.ToString(),
                NumericValue = actionablePendingReviews,
                Subtext = $"{(sDist?.SubmittedCount ?? 0) + (sDist?.UnderReviewCount ?? 0)} total awaiting sign-off",
                Tone = actionablePendingReviews > 0 ? "amber" : "default",
                DrillDownUrl = "/reviews"
            });
        }
        else
        {
            int awaitingSignoff = (sDist?.SubmittedCount ?? 0) + (sDist?.UnderReviewCount ?? 0);
            cards.Add(new DashboardKpiCardDto
            {
                Key = "awaiting_review",
                Title = "Awaiting Review",
                ValueDisplay = awaitingSignoff.ToString(),
                NumericValue = awaitingSignoff,
                Subtext = "Submitted or in Tier 2 review",
                Tone = "blue",
                DrillDownUrl = ReportUrl(ReportTypes.AssessmentSummary, "status", "awaitingreview")
            });
        }

        cards.Add(new DashboardKpiCardDto
        {
            Key = "completion_rate",
            Title = "Completion Rate",
            ValueDisplay = DashboardAnalyticsCalculator.FormatPercent(sDist?.CompletionRate, 1),
            NumericValue = sDist?.CompletionRate,
            Subtext = $"{sDist?.ApprovedCount ?? 0} approved / {sDist?.TotalAssessmentsCount ?? 0} eligible",
            Tone = "green",
            DrillDownUrl = ReportUrl(ReportTypes.AssessmentSummary, "status", "approved")
        });

        cards.Add(new DashboardKpiCardDto
        {
            Key = "avg_score",
            Title = "Avg Approved Score",
            ValueDisplay = DashboardAnalyticsCalculator.FormatPercent(sDist?.AverageApprovedScore, 2),
            NumericValue = sDist?.AverageApprovedScore,
            Subtext = $"{sDist?.ScoredAssessmentsCount ?? 0} scored approved assessment(s)",
            Tone = "blue",
            DrillDownUrl = ReportUrl(ReportTypes.AssessmentSummary, "status", "approved")
        });

        cards.Add(new DashboardKpiCardDto
        {
            Key = "overdue_assessments",
            Title = "Overdue Assessments",
            ValueDisplay = (sDist?.OverdueCount ?? 0).ToString(),
            NumericValue = sDist?.OverdueCount ?? 0,
            Subtext = $"{sDist?.ReturnedCount ?? 0} returned · {sDist?.ScheduledTasksCount ?? 0} tasks",
            Tone = (sDist?.OverdueCount ?? 0) > 0 ? "red" : "default",
            DrillDownUrl = ReportUrl(ReportTypes.AssessmentSummary, "status", "overdue")
        });

        cards.Add(new DashboardKpiCardDto
        {
            Key = "obs_release",
            Title = "Observation Feedback",
            ValueDisplay = $"{sObs?.ReleasedCount ?? 0} / {sObs?.ApprovedCount ?? 0}",
            NumericValue = sObs?.ReleasedCount ?? 0,
            Subtext = $"{sObs?.AwaitingReleaseCount ?? 0} awaiting release · {sObs?.AcknowledgedCount ?? 0} acknowledged",
            Tone = (sObs?.AwaitingReleaseCount ?? 0) > 0 ? "amber" : "purple",
            DrillDownUrl = "/observations"
        });

        int activeCa = (sCa?.OpenCount ?? 0) + (sCa?.InProgressCount ?? 0) + (sCa?.AwaitingVerificationCount ?? 0) + (sCa?.ReturnedForWorkCount ?? 0);
        cards.Add(new DashboardKpiCardDto
        {
            Key = "corrective_actions",
            Title = "Open Corrective Actions",
            ValueDisplay = activeCa.ToString(),
            NumericValue = activeCa,
            Subtext = $"{sCa?.OverdueOpenCount ?? 0} overdue · {sCa?.AwaitingVerificationCount ?? 0} to verify",
            Tone = (sCa?.OverdueOpenCount ?? 0) > 0 ? "red" : "default",
            DrillDownUrl = "/corrective-actions"
        });

        return cards;
    }

    private async Task<List<DashboardAttentionItemDto>> BuildNeedsAttentionAsync(
        DashboardAnalyticsDto dto,
        ReportingScopeContext scope,
        ReportFilterRequest normalized,
        string dashboardMode,
        int actionablePendingReviews,
        DateTime localToday,
        CancellationToken ct)
    {
        var items = new List<DashboardAttentionItemDto>();

        if (dashboardMode == "Teacher")
        {
            var tf = dto.TeacherFormsProgress;
            if (tf != null && tf.DraftCount > 0)
            {
                var firstDraft = tf.RecentItems.FirstOrDefault(i => i.Status == "Draft");
                items.Add(new DashboardAttentionItemDto
                {
                    Category = "Teacher Forms",
                    Title = $"{tf.DraftCount} form(s) awaiting your submission",
                    Detail = tf.OverdueDraftCount > 0
                        ? $"{tf.OverdueDraftCount} past due date — please complete and submit."
                        : "Save draft or submit completed declaration.",
                    Count = tf.DraftCount,
                    Tone = tf.OverdueDraftCount > 0 ? "red" : "amber",
                    DueLabel = tf.OverdueDraftCount > 0 ? $"{tf.OverdueDraftCount} overdue" : "Action needed",
                    ActionLabel = "Open Forms →",
                    DrillDownUrl = firstDraft?.DrillDownUrl ?? "/teacher-forms?tab=assigned"
                });
            }

            if (dto.TeacherObservations != null && dto.TeacherObservations.ReleasedNotAcknowledgedCount > 0)
            {
                items.Add(new DashboardAttentionItemDto
                {
                    Category = "Observation Feedback",
                    Title = $"{dto.TeacherObservations.ReleasedNotAcknowledgedCount} released observation(s) awaiting acknowledgement",
                    Detail = "Review observer feedback and add your optional reflection.",
                    Count = dto.TeacherObservations.ReleasedNotAcknowledgedCount,
                    Tone = "blue",
                    DueLabel = "Feedback ready",
                    ActionLabel = "View Feedback →",
                    DrillDownUrl = "/observations?tab=awaiting_acknowledgement"
                });
            }

            var ca = dto.CorrectiveActions;
            int myActiveCa = (ca?.OpenCount ?? 0) + (ca?.InProgressCount ?? 0) + (ca?.ReturnedForWorkCount ?? 0);
            if (myActiveCa > 0)
            {
                items.Add(new DashboardAttentionItemDto
                {
                    Category = "Improvement Actions",
                    Title = $"{myActiveCa} improvement action(s) assigned to you",
                    Detail = ca!.OverdueOpenCount > 0
                        ? $"{ca.OverdueOpenCount} overdue · {ca.ReturnedForWorkCount} returned for more work."
                        : "Add progress notes and submit for verification when complete.",
                    Count = myActiveCa,
                    Tone = ca.OverdueOpenCount > 0 || ca.ReturnedForWorkCount > 0 ? "red" : "amber",
                    DueLabel = ca.OverdueOpenCount > 0 ? $"{ca.OverdueOpenCount} overdue" : "In progress",
                    ActionLabel = "My Actions →",
                    DrillDownUrl = "/corrective-actions?tab=open"
                });
            }

            return items;
        }

        if (dashboardMode == "Coordinator")
        {
            var dist = dto.AssessmentStatusDistribution;
            if (dist != null && dist.ReturnedCount > 0)
            {
                items.Add(new DashboardAttentionItemDto
                {
                    Category = "Returned Assessments",
                    Title = $"{dist.ReturnedCount} assessment(s) returned for revision",
                    Detail = "Review supervisor return notes and resubmit.",
                    Count = dist.ReturnedCount,
                    Tone = "red",
                    DueLabel = "Needs correction",
                    ActionLabel = "Fix Returned →",
                    DrillDownUrl = "/tasks?tab=action-needed"
                });
            }

            if (dist != null && dist.OverdueCount > 0)
            {
                items.Add(new DashboardAttentionItemDto
                {
                    Category = "Overdue Work",
                    Title = $"{dist.OverdueCount} overdue assessment(s)",
                    Detail = "Scheduled due date has passed.",
                    Count = dist.OverdueCount,
                    Tone = "red",
                    DueLabel = "Overdue",
                    ActionLabel = "Open Overdue →",
                    DrillDownUrl = "/tasks?tab=overdue"
                });
            }

            int dueToday = await _context.TaskOccurrences.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(t => !t.IsDeleted &&
                            t.TenantId == scope.TenantId &&
                            t.AssigneeUserId == scope.CurrentUserId &&
                            t.DueDate.Date == localToday &&
                            (t.Status == TaskOccurrenceStatus.Scheduled ||
                             t.Status == TaskOccurrenceStatus.InProgress ||
                             t.Status == TaskOccurrenceStatus.Returned))
                .CountAsync(ct);

            if (dueToday > 0)
            {
                items.Add(new DashboardAttentionItemDto
                {
                    Category = "Due Today",
                    Title = $"{dueToday} task(s) due today",
                    Detail = "Targeted for completion on today's school calendar.",
                    Count = dueToday,
                    Tone = "amber",
                    DueLabel = "Due today",
                    ActionLabel = "View Today →",
                    DrillDownUrl = "/tasks?tab=today"
                });
            }

            var ca = dto.CorrectiveActions;
            int myCa = (ca?.OpenCount ?? 0) + (ca?.InProgressCount ?? 0) + (ca?.ReturnedForWorkCount ?? 0);
            if (myCa > 0)
            {
                items.Add(new DashboardAttentionItemDto
                {
                    Category = "My Improvement Actions",
                    Title = $"{myCa} improvement action(s) in progress",
                    Detail = $"{ca!.OverdueOpenCount} overdue · {ca.ReturnedForWorkCount} returned.",
                    Count = myCa,
                    Tone = ca.OverdueOpenCount > 0 ? "red" : "blue",
                    DueLabel = "Action needed",
                    ActionLabel = "Open Actions →",
                    DrillDownUrl = "/corrective-actions"
                });
            }

            return items;
        }

        // Supervisors / Oversight / Owner
        var sDist = dto.AssessmentStatusDistribution;
        var sObs = dto.TeacherObservations;
        var sCa = dto.CorrectiveActions;

        if (!dto.Context.IsReadOnly && actionablePendingReviews > 0)
        {
            items.Add(new DashboardAttentionItemDto
            {
                Category = "Reviews",
                Title = $"{actionablePendingReviews} assessment(s) awaiting your review",
                Detail = "Open the review queue to approve or return with feedback.",
                Count = actionablePendingReviews,
                Tone = "amber",
                DueLabel = "Ready for review",
                ActionLabel = "Review Queue →",
                DrillDownUrl = "/reviews"
            });
        }

        if (sDist != null && sDist.OverdueCount > 0)
        {
            var q = DashboardAnalyticsCalculator.BuildDrillDownQuery(
                normalized.DateFrom, normalized.DateTo, normalized.AcademicSessionId,
                normalized.SchoolId, normalized.BranchId, normalized.GradeClassId,
                normalized.ClassSectionId, normalized.SubjectId, "status", "overdue");
            items.Add(new DashboardAttentionItemDto
            {
                Category = "Overdue Assessments",
                Title = $"{sDist.OverdueCount} overdue individual assessment(s)",
                Detail = "Draft or returned assessments past their scheduled due date.",
                Count = sDist.OverdueCount,
                Tone = "red",
                DueLabel = "Past due",
                ActionLabel = "Inspect Overdue →",
                DrillDownUrl = $"/reports?report={ReportTypes.AssessmentSummary}&{q}"
            });
        }

        if (!dto.Context.IsReadOnly && sObs != null && sObs.AwaitingReleaseCount > 0)
        {
            items.Add(new DashboardAttentionItemDto
            {
                Category = "Observation Release",
                Title = $"{sObs.AwaitingReleaseCount} approved observation(s) awaiting release",
                Detail = "Release approved observations so teachers can view and acknowledge feedback.",
                Count = sObs.AwaitingReleaseCount,
                Tone = "blue",
                DueLabel = "Manual release",
                ActionLabel = "Release Queue →",
                DrillDownUrl = "/observations?tab=awaiting_release"
            });
        }

        if (sCa != null && sCa.AwaitingVerificationCount > 0)
        {
            items.Add(new DashboardAttentionItemDto
            {
                Category = "Corrective Actions",
                Title = $"{sCa.AwaitingVerificationCount} corrective action(s) awaiting verification",
                Detail = "Review submitted evidence and verify closure or return for more work.",
                Count = sCa.AwaitingVerificationCount,
                Tone = "purple",
                DueLabel = "Verify",
                ActionLabel = "Verify Actions →",
                DrillDownUrl = "/corrective-actions?tab=underreview"
            });
        }

        if (sCa != null && sCa.OverdueOpenCount > 0)
        {
            items.Add(new DashboardAttentionItemDto
            {
                Category = "Overdue Actions",
                Title = $"{sCa.OverdueOpenCount} overdue corrective action(s)",
                Detail = "Open or returned improvement actions past due date.",
                Count = sCa.OverdueOpenCount,
                Tone = "red",
                DueLabel = "Overdue",
                ActionLabel = "View Overdue →",
                DrillDownUrl = "/corrective-actions?tab=overdue"
            });
        }

        return items;
    }

    private async Task<List<DashboardActivityItemDto>> BuildRecentActivityAsync(
        ReportingScopeContext scope,
        ReportFilterRequest normalized,
        bool isTeacherOnly,
        bool isCoordinatorOnly,
        CancellationToken ct)
    {
        var (_, instQuery) = await _reportingService.BuildScopedAssessmentQueriesAsync(
            scope, normalized, targetTypeOverride: isTeacherOnly ? AssessmentTargetType.Teacher : null, ct);

        if (isTeacherOnly)
        {
            instQuery = instQuery.Where(a =>
                a.TargetId == scope.CurrentUserId &&
                a.Status == AssessmentStatus.Approved &&
                a.IsReleased);
        }
        else if (isCoordinatorOnly)
        {
            instQuery = instQuery.Where(a => a.EvaluatorUserId == scope.CurrentUserId && a.Status != AssessmentStatus.Draft);
        }
        else
        {
            instQuery = instQuery.Where(a => a.Status != AssessmentStatus.Draft);
        }

        var recent = await instQuery
            .OrderByDescending(a => a.LastModifiedAtUtc ?? a.SubmittedAtUtc ?? a.CreatedAtUtc)
            .Take(6)
            .Select(a => new
            {
                a.Id,
                Title = a.TaskOccurrence != null && a.TaskOccurrence.Title != "" ? a.TaskOccurrence.Title : "Assessment",
                ActorName = a.TaskOccurrence != null ? a.TaskOccurrence.AssigneeName : "Coordinator",
                a.TargetDisplayName,
                a.Status,
                a.NormalizedPercentage,
                a.LastModifiedAtUtc,
                a.SubmittedAtUtc,
                a.CreatedAtUtc,
                a.ReleasedAtUtc,
                a.AcknowledgedAtUtc
            })
            .ToListAsync(ct);

        return recent.Select(a =>
        {
            var actionType = isTeacherOnly
                ? (a.AcknowledgedAtUtc.HasValue ? "Acknowledged" : "Released")
                : a.Status switch
                {
                    AssessmentStatus.Approved => "Approved",
                    AssessmentStatus.Submitted => "Submitted",
                    AssessmentStatus.Returned => "Returned",
                    AssessmentStatus.UnderReview => "Under Review",
                    _ => "Updated"
                };

            var badge = actionType switch
            {
                "Approved" or "Acknowledged" => "green",
                "Submitted" or "Released" => "blue",
                "Returned" => "amber",
                "Under Review" => "purple",
                _ => "blue"
            };

            var ts = isTeacherOnly
                ? (a.AcknowledgedAtUtc ?? a.ReleasedAtUtc ?? a.LastModifiedAtUtc ?? a.CreatedAtUtc)
                : (a.LastModifiedAtUtc ?? a.SubmittedAtUtc ?? a.CreatedAtUtc);

            return new DashboardActivityItemDto(
                a.Id.ToString(),
                a.Title,
                a.ActorName,
                a.TargetDisplayName,
                actionType,
                badge,
                a.NormalizedPercentage,
                ts,
                GetRelativeTimeString(ts));
        }).ToList();
    }
}
