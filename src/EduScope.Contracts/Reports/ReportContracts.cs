using EduScope.Contracts.Common;

namespace EduScope.Contracts.Reports;

public static class ReportTypes
{
    public const string AssessmentSummary = "assessment-summary";
    public const string CoordinatorWorkload = "coordinator-workload";
    public const string TeacherObservations = "teacher-observations";
    public const string StudentAssessments = "student-assessments";
    public const string CorrectiveActions = "corrective-actions";
    public const string SchoolComparison = "school-comparison";
}

public class ReportFilterRequest
{
    public DateTime? DateFrom { get; set; }
    public DateTime? DateTo { get; set; }
    public Guid? AcademicSessionId { get; set; }
    public Guid? SchoolId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid? GradeClassId { get; set; }
    public Guid? ClassSectionId { get; set; }
    public Guid? SubjectId { get; set; }
    public string? TargetType { get; set; }
    public string? Status { get; set; }
    public Guid? CoordinatorId { get; set; }
    public Guid? TeacherId { get; set; }
    public Guid? AssignedToUserId { get; set; }
    public string? Priority { get; set; }
    public string? Search { get; set; }
    public string? SortBy { get; set; }
    public string? SortDir { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 25;
}

public class ReportDefinitionDto
{
    public string Key { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
}

public class ReportLookupOptionDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public Guid? ParentId { get; set; }
    public string? SecondaryLabel { get; set; }
    public bool IsCurrent { get; set; }
    public DateTime? StartDate { get; set; }
    public DateTime? EndDate { get; set; }
}

public class ReportFilterMetadataDto
{
    public bool RequiresSupportContext { get; set; }
    public string? SupportContextMessage { get; set; }
    public string RoleDisplay { get; set; } = string.Empty;
    public string DefaultReportKey { get; set; } = ReportTypes.AssessmentSummary;
    public DateTime DefaultDateFrom { get; set; }
    public DateTime DefaultDateTo { get; set; }
    public string SchoolTimeZoneId { get; set; } = "Pakistan Standard Time";
    public List<ReportDefinitionDto> AvailableReports { get; set; } = new();
    public List<ReportLookupOptionDto> Schools { get; set; } = new();
    public List<ReportLookupOptionDto> Branches { get; set; } = new();
    public List<ReportLookupOptionDto> AcademicSessions { get; set; } = new();
    public List<ReportLookupOptionDto> Grades { get; set; } = new();
    public List<ReportLookupOptionDto> Sections { get; set; } = new();
    public List<ReportLookupOptionDto> Subjects { get; set; } = new();
    public List<ReportLookupOptionDto> Coordinators { get; set; } = new();
    public List<ReportLookupOptionDto> Teachers { get; set; } = new();
    public List<ReportLookupOptionDto> StaffAssignees { get; set; } = new();
    public bool CanExportDocx { get; set; }
    public bool CanExportPdf { get; set; }
    public bool CanExportCsv { get; set; }
}

public class ReportContextInfoDto
{
    public string ReportKey { get; set; } = string.Empty;
    public string ReportTitle { get; set; } = string.Empty;
    public string DateBasisLabel { get; set; } = string.Empty;
    public string ScopeSummary { get; set; } = string.Empty;
    public string PeriodSummary { get; set; } = string.Empty;
    public string SchoolTimeZoneId { get; set; } = "Pakistan Standard Time";
    public DateTime GeneratedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime GeneratedAtLocal { get; set; }
    public bool IsReadOnly { get; set; } = true;
}

// RPT-701-01: School Assessment Summary
public class AssessmentSummaryKpisDto
{
    public int ScheduledTasksCount { get; set; }
    public int CancelledTasksCount { get; set; }
    public int AssessmentCount { get; set; }
    public int NotStartedCount { get; set; }
    public int InProgressCount { get; set; }
    public int AwaitingReviewCount { get; set; }
    public int ApprovedCount { get; set; }
    public int ReturnedCount { get; set; }
    public int OverdueCount { get; set; }
    public decimal? CompletionRate { get; set; }
    public int ScoredAssessmentsCount { get; set; }
    public decimal? AverageApprovedScore { get; set; }
}

public class AssessmentSummaryRowDto
{
    public Guid AssessmentInstanceId { get; set; }
    public Guid TaskOccurrenceId { get; set; }
    public string TaskTitle { get; set; } = string.Empty;
    public string TemplateName { get; set; } = string.Empty;
    public Guid TargetId { get; set; }
    public string TargetType { get; set; } = string.Empty;
    public string TargetDisplayName { get; set; } = string.Empty;
    public Guid SchoolId { get; set; }
    public string SchoolName { get; set; } = string.Empty;
    public Guid BranchId { get; set; }
    public string BranchName { get; set; } = string.Empty;
    public string AcademicSessionName { get; set; } = "Unassigned";
    public string GradeName { get; set; } = string.Empty;
    public string SectionName { get; set; } = string.Empty;
    public string SubjectName { get; set; } = string.Empty;
    public Guid EvaluatorUserId { get; set; }
    public string EvaluatorName { get; set; } = string.Empty;
    public DateTime ScheduledDate { get; set; }
    public DateTime DueDate { get; set; }
    public string Status { get; set; } = string.Empty;
    public string StatusLabel { get; set; } = string.Empty;
    public bool IsOverdue { get; set; }
    public decimal? NormalizedPercentage { get; set; }
    public DateTime? SubmittedAtUtc { get; set; }
    public DateTime? ApprovedAtUtc { get; set; }
    public string? DrillDownUrl { get; set; }
}

public class SchoolAssessmentSummaryReportDto
{
    public ReportContextInfoDto Context { get; set; } = new();
    public AssessmentSummaryKpisDto Summary { get; set; } = new();
    public PagedResult<AssessmentSummaryRowDto> Rows { get; set; } = new();
}

// RPT-701-02: Coordinator Work Summary
public class CoordinatorWorkloadTotalsDto
{
    public int CoordinatorsCount { get; set; }
    public int ScheduledTasksCount { get; set; }
    public int AssignedAssessmentCount { get; set; }
    public int NotStartedCount { get; set; }
    public int InProgressCount { get; set; }
    public int SubmittedAwaitingReviewCount { get; set; }
    public int ApprovedCount { get; set; }
    public int CurrentlyReturnedCount { get; set; }
    public int PendingCount { get; set; }
    public int OverdueCount { get; set; }
    public int ReturnDecisionEventsCount { get; set; }
    public int ApprovalDecisionEventsCount { get; set; }
    public decimal? CompletionRate { get; set; }
    public decimal? AverageTurnaroundHours { get; set; }
}

public class CoordinatorWorkloadRowDto
{
    public Guid CoordinatorUserId { get; set; }
    public string CoordinatorName { get; set; } = string.Empty;
    public bool IsActiveStaff { get; set; }
    public string SchoolName { get; set; } = string.Empty;
    public string BranchName { get; set; } = string.Empty;
    public int ScheduledTasksCount { get; set; }
    public int AssignedAssessmentCount { get; set; }
    public int NotStartedCount { get; set; }
    public int InProgressCount { get; set; }
    public int SubmittedAwaitingReviewCount { get; set; }
    public int ApprovedCount { get; set; }
    public int CurrentlyReturnedCount { get; set; }
    public int PendingCount { get; set; }
    public int OverdueCount { get; set; }
    public int ReturnDecisionEventsCount { get; set; }
    public int ApprovalDecisionEventsCount { get; set; }
    public decimal? CompletionRate { get; set; }
    public decimal? AverageTurnaroundHours { get; set; }
    public string? DrillDownUrl { get; set; }
}

public class CoordinatorWorkloadReportDto
{
    public ReportContextInfoDto Context { get; set; } = new();
    public CoordinatorWorkloadTotalsDto Summary { get; set; } = new();
    public PagedResult<CoordinatorWorkloadRowDto> Rows { get; set; } = new();
}

// RPT-701-03: Teacher Observation Summary
public class TeacherObservationKpisDto
{
    public int TotalObservationsCount { get; set; }
    public int AwaitingReviewCount { get; set; }
    public int ApprovedCount { get; set; }
    public int AwaitingReleaseCount { get; set; }
    public int ReleasedCount { get; set; }
    public int AcknowledgedCount { get; set; }
    public int ReleasedNotAcknowledgedCount { get; set; }
    public int ScoredObservationsCount { get; set; }
    public decimal? AverageApprovedScore { get; set; }
    public bool IsTeacherSelfView { get; set; }
}

public class TeacherObservationReportRowDto
{
    public Guid AssessmentInstanceId { get; set; }
    public Guid TaskOccurrenceId { get; set; }
    public Guid TeacherUserId { get; set; }
    public string TeacherName { get; set; } = string.Empty;
    public string SchoolName { get; set; } = string.Empty;
    public string BranchName { get; set; } = string.Empty;
    public string AcademicSessionName { get; set; } = "Unassigned";
    public string GradeName { get; set; } = string.Empty;
    public string SubjectName { get; set; } = string.Empty;
    public string TemplateName { get; set; } = string.Empty;
    public string EvaluatorName { get; set; } = string.Empty;
    public DateTime ScheduledDate { get; set; }
    public string Status { get; set; } = string.Empty;
    public string StatusLabel { get; set; } = string.Empty;
    public decimal? NormalizedPercentage { get; set; }
    public bool IsReleased { get; set; }
    public DateTime? ReleasedAtUtc { get; set; }
    public bool IsAcknowledged { get; set; }
    public DateTime? AcknowledgedAtUtc { get; set; }
    public string? DrillDownUrl { get; set; }
}

public class TeacherObservationReportDto
{
    public ReportContextInfoDto Context { get; set; } = new();
    public TeacherObservationKpisDto Summary { get; set; } = new();
    public PagedResult<TeacherObservationReportRowDto> Rows { get; set; } = new();
}

// RPT-701-04: Student Assessment Summary
public class StudentAssessmentKpisDto
{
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
}

public class StudentGradeSectionSummaryDto
{
    public string SchoolName { get; set; } = string.Empty;
    public string BranchName { get; set; } = string.Empty;
    public string AcademicSessionName { get; set; } = "Unassigned";
    public string GradeName { get; set; } = string.Empty;
    public string SectionName { get; set; } = string.Empty;
    public int ScheduledTasksCount { get; set; }
    public int DistinctStudentsAssessed { get; set; }
    public int AssessmentCount { get; set; }
    public int ApprovedCount { get; set; }
    public int AwaitingReviewCount { get; set; }
    public int ReturnedCount { get; set; }
    public int OverdueCount { get; set; }
    public decimal? CompletionRate { get; set; }
    public int ScoredAssessmentsCount { get; set; }
    public decimal? AverageApprovedScore { get; set; }
}

public class StudentAssessmentReportRowDto
{
    public Guid AssessmentInstanceId { get; set; }
    public Guid TaskOccurrenceId { get; set; }
    public Guid StudentId { get; set; }
    public string StudentDisplayName { get; set; } = string.Empty;
    public string SchoolName { get; set; } = string.Empty;
    public string BranchName { get; set; } = string.Empty;
    public string AcademicSessionName { get; set; } = "Unassigned";
    public string GradeName { get; set; } = string.Empty;
    public string SectionName { get; set; } = string.Empty;
    public string SubjectName { get; set; } = string.Empty;
    public string TemplateName { get; set; } = string.Empty;
    public string EvaluatorName { get; set; } = string.Empty;
    public DateTime ScheduledDate { get; set; }
    public DateTime DueDate { get; set; }
    public string Status { get; set; } = string.Empty;
    public string StatusLabel { get; set; } = string.Empty;
    public bool IsOverdue { get; set; }
    public decimal? NormalizedPercentage { get; set; }
    public DateTime? ApprovedAtUtc { get; set; }
    public string? DrillDownUrl { get; set; }
}

public class StudentAssessmentReportDto
{
    public ReportContextInfoDto Context { get; set; } = new();
    public StudentAssessmentKpisDto Summary { get; set; } = new();
    public List<StudentGradeSectionSummaryDto> GradeSectionBreakdown { get; set; } = new();
    public PagedResult<StudentAssessmentReportRowDto> Rows { get; set; } = new();
}

// RPT-701-05: Corrective Actions Summary
public class CorrectiveActionReportKpisDto
{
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
}

public class CorrectiveActionReportRowDto
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string SchoolName { get; set; } = string.Empty;
    public string BranchName { get; set; } = string.Empty;
    public Guid AssignedToUserId { get; set; }
    public string AssignedToName { get; set; } = string.Empty;
    public string CreatedByName { get; set; } = string.Empty;
    public string Priority { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string StatusLabel { get; set; } = string.Empty;
    public DateTime DueDate { get; set; }
    public bool IsOverdue { get; set; }
    public bool WasClosedLate { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? ClosedAtUtc { get; set; }
    public string? SourceAssessmentType { get; set; }
    public string? SourceAssessmentTitle { get; set; }
    public string? DrillDownUrl { get; set; }
}

public class CorrectiveActionReportDto
{
    public ReportContextInfoDto Context { get; set; } = new();
    public CorrectiveActionReportKpisDto Summary { get; set; } = new();
    public PagedResult<CorrectiveActionReportRowDto> Rows { get; set; } = new();
}

// RPT-701-06: Organization / Multi-School Comparison
public class SchoolComparisonTotalsDto
{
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
}

public class SchoolComparisonRowDto
{
    public Guid SchoolId { get; set; }
    public string SchoolName { get; set; } = string.Empty;
    public string SchoolCode { get; set; } = string.Empty;
    public int BranchCount { get; set; }
    public int ScheduledTasksCount { get; set; }
    public int AssessmentCount { get; set; }
    public int ApprovedCount { get; set; }
    public decimal? CompletionRate { get; set; }
    public int ScoredAssessmentsCount { get; set; }
    public decimal ScoreSum { get; set; }
    public decimal? AverageApprovedScore { get; set; }
    public int OverdueAssessmentsCount { get; set; }
    public int ApprovedTeacherObservationsCount { get; set; }
    public int ReleasedTeacherObservationsCount { get; set; }
    public int OpenCorrectiveActionsCount { get; set; }
    public int OverdueCorrectiveActionsCount { get; set; }
    public string? DrillDownUrl { get; set; }
}

public class SchoolComparisonReportDto
{
    public ReportContextInfoDto Context { get; set; } = new();
    public SchoolComparisonTotalsDto Summary { get; set; } = new();
    public List<SchoolComparisonRowDto> Schools { get; set; } = new();
}
