namespace EduScope.Contracts.Dashboard;

public record DashboardSummaryDto(
    string Role,
    string UserName,
    string SchoolName,
    string BranchName,
    CoordinatorDashboardMetricsDto? CoordinatorMetrics,
    PrincipalDashboardMetricsDto? PrincipalMetrics,
    IReadOnlyList<DashboardTaskItemDto> ActiveTasks,
    IReadOnlyList<DashboardActivityItemDto> RecentActivity
);

public record CoordinatorDashboardMetricsDto(
    int ActionRequiredCount,
    int DueTodayCount,
    int ReturnedCount,
    int CompletedCount,
    int UpcomingCount
);

public record PrincipalDashboardMetricsDto(
    int PendingReviewsCount,
    int OverdueTasksCount,
    int SubmittedTasksCount,
    int ApprovedAssessmentsCount
);

public record DashboardTaskItemDto(
    string Id,
    string Code,
    string Title,
    string TargetName,
    string TargetType,
    string GradeName,
    string SubjectName,
    DateTime DueDate,
    string Status,
    bool IsDueToday,
    bool IsOverdue,
    string Priority
);

public record DashboardActivityItemDto(
    string Id,
    string Title,
    string ActorName,
    string TargetName,
    string ActionType,
    string StatusBadge,
    decimal? ScorePercentage,
    DateTime TimestampUtc,
    string RelativeTime
);
