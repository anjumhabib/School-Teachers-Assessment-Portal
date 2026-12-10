using EduScope.Contracts.Reports;

namespace EduScope.Contracts.Dashboard;

public class DashboardAnalyticsFilterRequest
{
    public DateTime? DateFrom { get; set; }
    public DateTime? DateTo { get; set; }
    public Guid? AcademicSessionId { get; set; }
    public Guid? SchoolId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid? GradeClassId { get; set; }
    public Guid? ClassSectionId { get; set; }
    public Guid? SubjectId { get; set; }
    public Guid? CoordinatorId { get; set; }
    public Guid? TeacherId { get; set; }
    public string? Granularity { get; set; } = "month";
}

public class DashboardAnalyticsDto
{
    public DashboardAnalyticsContextDto Context { get; set; } = new();
    public DashboardAppliedFilterDto AppliedFilter { get; set; } = new();
    public DashboardAnalyticsMetadataDto Metadata { get; set; } = new();
    public List<DashboardKpiCardDto> Kpis { get; set; } = new();
    public DashboardStatusDistributionDto? AssessmentStatusDistribution { get; set; }
    public DashboardTrendChartDto? CompletionTrend { get; set; }
    public DashboardCoordinatorAnalyticsDto? CoordinatorComparison { get; set; }
    public DashboardTeacherObservationAnalyticsDto? TeacherObservations { get; set; }
    public DashboardStudentProgressDto? StudentProgress { get; set; }
    public DashboardCorrectiveActionAnalyticsDto? CorrectiveActions { get; set; }
    public DashboardSchoolComparisonDto? SchoolComparison { get; set; }
    public DashboardTeacherFormsAnalyticsDto? TeacherFormsProgress { get; set; }
    public List<DashboardAttentionItemDto> NeedsAttention { get; set; } = new();
    public List<DashboardActivityItemDto> RecentActivity { get; set; } = new();
}

public class DashboardAnalyticsContextDto
{
    public string RoleDisplay { get; set; } = string.Empty;
    public string DashboardMode { get; set; } = "Principal";
    public string SchoolName { get; set; } = string.Empty;
    public string BranchName { get; set; } = string.Empty;
    public string ScopeSummary { get; set; } = string.Empty;
    public string PeriodSummary { get; set; } = string.Empty;
    public string SessionSummary { get; set; } = "All Sessions";
    public string SchoolTimeZoneId { get; set; } = "Pakistan Standard Time";
    public DateTime GeneratedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime GeneratedAtLocal { get; set; }
    public string LastUpdatedDisplay { get; set; } = string.Empty;
    public string Granularity { get; set; } = "month";
    public bool IsReadOnly { get; set; }
    public bool RequiresSupportContext { get; set; }
    public string? SupportContextMessage { get; set; }
    public string FreshnessNote { get; set; } = "Fresh on-demand snapshot from live database";
    public string CachePolicy { get; set; } = "private, no-store";
}

public class DashboardAppliedFilterDto
{
    public DateTime? DateFrom { get; set; }
    public DateTime? DateTo { get; set; }
    public Guid? AcademicSessionId { get; set; }
    public Guid? SchoolId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid? GradeClassId { get; set; }
    public Guid? ClassSectionId { get; set; }
    public Guid? SubjectId { get; set; }
    public Guid? CoordinatorId { get; set; }
    public Guid? TeacherId { get; set; }
    public string Granularity { get; set; } = "month";
}

public class DashboardAnalyticsMetadataDto
{
    public DateTime DefaultDateFrom { get; set; }
    public DateTime DefaultDateTo { get; set; }
    public string SchoolTimeZoneId { get; set; } = "Pakistan Standard Time";
    public bool ShowSchoolFilter { get; set; }
    public bool ShowBranchFilter { get; set; }
    public bool ShowSessionFilter { get; set; }
    public bool ShowGradeFilter { get; set; }
    public bool ShowSectionFilter { get; set; }
    public bool ShowSubjectFilter { get; set; }
    public bool ShowCoordinatorFilter { get; set; }
    public bool ShowTeacherFilter { get; set; }
    public List<ReportLookupOptionDto> Schools { get; set; } = new();
    public List<ReportLookupOptionDto> Branches { get; set; } = new();
    public List<ReportLookupOptionDto> AcademicSessions { get; set; } = new();
    public List<ReportLookupOptionDto> Grades { get; set; } = new();
    public List<ReportLookupOptionDto> Sections { get; set; } = new();
    public List<ReportLookupOptionDto> Subjects { get; set; } = new();
    public List<ReportLookupOptionDto> Coordinators { get; set; } = new();
    public List<ReportLookupOptionDto> Teachers { get; set; } = new();
}

public class DashboardKpiCardDto
{
    public string Key { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string ValueDisplay { get; set; } = "0";
    public decimal? NumericValue { get; set; }
    public string Subtext { get; set; } = string.Empty;
    public string Tone { get; set; } = "default";
    public string? DrillDownUrl { get; set; }
}

public class DashboardChartSegmentDto
{
    public string Key { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public int Count { get; set; }
    public decimal? Percentage { get; set; }
    public string Color { get; set; } = "#2863e6";
    public string? DrillDownUrl { get; set; }
}

public class DashboardStatusDistributionDto
{
    public string Title { get; set; } = "Assessment Status Distribution";
    public string DateBasisLabel { get; set; } = "Cohort by Scheduled Date (school calendar date)";
    public string GrainLabel { get; set; } = "Individual Assessment Instances";
    public int ScheduledTasksCount { get; set; }
    public int CancelledTasksCount { get; set; }
    public int TotalAssessmentsCount { get; set; }
    public int NotStartedCount { get; set; }
    public int InProgressCount { get; set; }
    public int SubmittedCount { get; set; }
    public int UnderReviewCount { get; set; }
    public int ReturnedCount { get; set; }
    public int ApprovedCount { get; set; }
    public int OverdueCount { get; set; }
    public decimal? CompletionRate { get; set; }
    public decimal? AverageApprovedScore { get; set; }
    public int ScoredAssessmentsCount { get; set; }
    public List<DashboardChartSegmentDto> Segments { get; set; } = new();
}

public class DashboardTrendPointDto
{
    public string BucketKey { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public DateTime PeriodStart { get; set; }
    public DateTime PeriodEnd { get; set; }
    public int ScheduledTasksCount { get; set; }
    public int EligibleAssessmentsCount { get; set; }
    public int FinallyApprovedCount { get; set; }
    public decimal? CompletionRate { get; set; }
    public int ScoredApprovedCount { get; set; }
    public decimal? AverageApprovedScore { get; set; }
    public int ApprovalEventsCount { get; set; }
}

public class DashboardTrendChartDto
{
    public string Title { get; set; } = "Assessment Completion Trend";
    public string CohortDateBasisLabel { get; set; } = "ScheduledDate cohort (current final approval status of assessments scheduled in each period)";
    public string EventDateBasisLabel { get; set; } = "Approval decision events (AssessmentApprovalHistory approvals occurring in each period)";
    public string Granularity { get; set; } = "month";
    public List<DashboardTrendPointDto> Buckets { get; set; } = new();
}

public class DashboardCoordinatorBarDto
{
    public Guid CoordinatorUserId { get; set; }
    public string CoordinatorName { get; set; } = string.Empty;
    public string BranchName { get; set; } = string.Empty;
    public int ScheduledTasksCount { get; set; }
    public int AssessmentCount { get; set; }
    public int NotStartedCount { get; set; }
    public int InProgressCount { get; set; }
    public int SubmittedAwaitingReviewCount { get; set; }
    public int ApprovedCount { get; set; }
    public int ReturnedCount { get; set; }
    public int PendingCount { get; set; }
    public int OverdueCount { get; set; }
    public decimal? CompletionRate { get; set; }
    public string? DrillDownUrl { get; set; }
}

public class DashboardCoordinatorAnalyticsDto
{
    public string Title { get; set; } = "Coordinator Workload";
    public string DateBasisLabel { get; set; } = "Cohort by Scheduled Date (school calendar date)";
    public string GrainLabel { get; set; } = "Individual Assessment Instances per Coordinator";
    public bool IsOwnOnly { get; set; }
    public int CoordinatorsCount { get; set; }
    public int TotalScheduledTasksCount { get; set; }
    public int TotalAssessmentsCount { get; set; }
    public int TotalSubmittedCount { get; set; }
    public int TotalApprovedCount { get; set; }
    public int TotalPendingCount { get; set; }
    public int TotalReturnedCount { get; set; }
    public int TotalOverdueCount { get; set; }
    public decimal? OverallCompletionRate { get; set; }
    public List<DashboardCoordinatorBarDto> Items { get; set; } = new();
}

public class DashboardTeacherObservationAnalyticsDto
{
    public string Title { get; set; } = "Teacher Observation Quality";
    public string DateBasisLabel { get; set; } = "Cohort by Scheduled Date (school calendar date)";
    public bool IsTeacherSelfView { get; set; }
    public int TotalObservationsCount { get; set; }
    public int AwaitingReviewCount { get; set; }
    public int ApprovedCount { get; set; }
    public int AwaitingReleaseCount { get; set; }
    public int ReleasedCount { get; set; }
    public int AcknowledgedCount { get; set; }
    public int ReleasedNotAcknowledgedCount { get; set; }
    public int ScoredObservationsCount { get; set; }
    public decimal? AverageApprovedScore { get; set; }
    public List<DashboardChartSegmentDto> StatusSegments { get; set; } = new();
    public List<DashboardTrendPointDto> ScoreTrend { get; set; } = new();
}

public class DashboardStudentProgressDto
{
    public string Title { get; set; } = "Student Assessment Progress";
    public string DateBasisLabel { get; set; } = "Cohort by Scheduled Date (school calendar date)";
    public int ScheduledTasksCount { get; set; }
    public int DistinctStudentsAssessed { get; set; }
    public int AssessmentCount { get; set; }
    public int DraftOrInProgressCount { get; set; }
    public int AwaitingReviewCount { get; set; }
    public int ApprovedCount { get; set; }
    public int ReturnedCount { get; set; }
    public int OverdueCount { get; set; }
    public decimal? CompletionRate { get; set; }
    public int ScoredAssessmentsCount { get; set; }
    public decimal? AverageApprovedScore { get; set; }
    public List<StudentGradeSectionSummaryDto> GradeSectionSummaries { get; set; } = new();
}

public class DashboardPriorityStatusDto
{
    public string Priority { get; set; } = string.Empty;
    public int TotalCount { get; set; }
    public int OpenCount { get; set; }
    public int InProgressCount { get; set; }
    public int AwaitingVerificationCount { get; set; }
    public int ReturnedForWorkCount { get; set; }
    public int ClosedCount { get; set; }
    public int OverdueCount { get; set; }
}

public class DashboardCorrectiveActionAnalyticsDto
{
    public string Title { get; set; } = "Corrective Actions";
    public string DateBasisLabel { get; set; } = "Authoritative current state (Due Date in school calendar)";
    public int TotalActionsCount { get; set; }
    public int OpenCount { get; set; }
    public int InProgressCount { get; set; }
    public int AwaitingVerificationCount { get; set; }
    public int ReturnedForWorkCount { get; set; }
    public int ClosedCount { get; set; }
    public int CancelledCount { get; set; }
    public int OverdueOpenCount { get; set; }
    public int ClosedLateCount { get; set; }
    public int EligibleForClosureCount { get; set; }
    public decimal? ClosureRate { get; set; }
    public List<DashboardChartSegmentDto> StatusSegments { get; set; } = new();
    public List<DashboardPriorityStatusDto> PriorityBreakdown { get; set; } = new();
}

public class DashboardSchoolComparisonDto
{
    public string Title { get; set; } = "School Comparison";
    public string DateBasisLabel { get; set; } = "Assessments by Scheduled Date; Actions by Created Date (school-local timezone)";
    public bool IsSingleSchool { get; set; }
    public bool HasSmallSampleWarning { get; set; }
    public int TotalSchoolsCount { get; set; }
    public int TotalBranchesCount { get; set; }
    public int TotalScheduledTasksCount { get; set; }
    public int TotalAssessmentsCount { get; set; }
    public int TotalApprovedCount { get; set; }
    public int TotalOverdueAssessmentsCount { get; set; }
    public decimal? OverallCompletionRate { get; set; }
    public int TotalScoredAssessmentsCount { get; set; }
    public decimal? OverallAverageApprovedScore { get; set; }
    public int TotalApprovedTeacherObservationsCount { get; set; }
    public int TotalReleasedTeacherObservationsCount { get; set; }
    public int TotalOpenCorrectiveActionsCount { get; set; }
    public int TotalOverdueCorrectiveActionsCount { get; set; }
    public List<SchoolComparisonRowDto> Schools { get; set; } = new();
}

public class DashboardTeacherFormItemDto
{
    public Guid FormId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string TeacherName { get; set; } = string.Empty;
    public string GradeSubjectLabel { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public DateTime? DueDate { get; set; }
    public bool IsOverdue { get; set; }
    public string DrillDownUrl { get; set; } = "/teacher-forms";
}

public class DashboardTeacherFormsAnalyticsDto
{
    public string Title { get; set; } = "Teacher Forms Progress";
    public string DateBasisLabel { get; set; } = "Form Date (school calendar date)";
    public int TotalFormsCount { get; set; }
    public int DraftCount { get; set; }
    public int SubmittedCount { get; set; }
    public int ReviewedCount { get; set; }
    public int OverdueDraftCount { get; set; }
    public decimal? SubmissionRate { get; set; }
    public bool HasStructuredSyllabusData { get; set; }
    public string LimitationNote { get; set; } = "Syllabus coverage percentages are not calculated because Teacher Forms currently store checklist/text responses rather than structured curriculum-unit targets.";
    public List<DashboardTeacherFormItemDto> RecentItems { get; set; } = new();
}

public class DashboardAttentionItemDto
{
    public string Category { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Detail { get; set; } = string.Empty;
    public int Count { get; set; }
    public string Tone { get; set; } = "amber";
    public string? DueLabel { get; set; }
    public string ActionLabel { get; set; } = "Open →";
    public string DrillDownUrl { get; set; } = "/dashboard";
}
