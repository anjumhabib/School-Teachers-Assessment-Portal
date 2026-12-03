using EduScope.Contracts.Academic;
using EduScope.Contracts.Staff;
using EduScope.Contracts.Tasks;
using EduScope.Contracts.Templates;
using EduScope.Contracts.Tenancy;

namespace EduScope.Web.Models;

public class AssignmentsIndexViewModel
{
    public IReadOnlyList<AssignmentPlanDto> Plans { get; set; } = new List<AssignmentPlanDto>();
    public IReadOnlyList<AssessmentTemplateDto> Templates { get; set; } = new List<AssessmentTemplateDto>();
    public IReadOnlyList<GradeClassDto> Grades { get; set; } = new List<GradeClassDto>();
    public IReadOnlyList<ClassSectionDto> Sections { get; set; } = new List<ClassSectionDto>();
    public IReadOnlyList<SubjectDto> Subjects { get; set; } = new List<SubjectDto>();
    public IReadOnlyList<StaffDto> Coordinators { get; set; } = new List<StaffDto>();
    public IReadOnlyList<StaffDto> Teachers { get; set; } = new List<StaffDto>();
    public IReadOnlyList<AcademicSessionDto> Sessions { get; set; } = new List<AcademicSessionDto>();
    public IReadOnlyList<BranchDto> Branches { get; set; } = new List<BranchDto>();
    public string ActiveTab { get; set; } = "all";
    public int TotalPlans => Plans.Count;
    public int ActivePlans => Plans.Count(p => p.Status == "Active");
    public int PausedPlans => Plans.Count(p => p.Status == "Paused");
    public int TotalOccurrencesGenerated => Plans.Sum(p => p.TotalOccurrencesCount);
    public string? SuccessMessage { get; set; }
    public string? ErrorMessage { get; set; }
}

public class TasksIndexViewModel
{
    public IReadOnlyList<TaskDto> Tasks { get; set; } = new List<TaskDto>();
    public string ActiveTab { get; set; } = "all";
    public string? Search { get; set; }
    public int ToDoCount { get; set; }
    public int InProgressCount { get; set; }
    public int ActionNeededCount { get; set; }
    public int CompletedBucketCount { get; set; }
    public int SubmittedAwaitingReviewCount { get; set; }
    public int ApprovedBucketCount { get; set; }
    public int TotalTasksCount { get; set; }
    public int AssignedCount => Tasks.Count;
    public int CompletedCount => Tasks.Count(t => t.Status == "Approved" || t.Status == "Submitted" || t.Status == "UnderReview");
    public int PendingCount => Tasks.Count(t => t.Status == "InProgress" || t.Status == "Scheduled" || t.Status == "Returned");
    public int OverdueCount => Tasks.Count(t => t.IsOverdue || (t.DueDate.Date < DateTime.UtcNow.Date && t.Status != "Approved" && t.Status != "Submitted" && t.Status != "UnderReview"));
    public string? SuccessMessage { get; set; }
    public string? ErrorMessage { get; set; }
}

public class ReviewsIndexViewModel
{
    public IReadOnlyList<PendingReviewDto> PendingReviews { get; set; } = new List<PendingReviewDto>();
    public string? FilterTargetType { get; set; }
    public int TotalPending => PendingReviews.Count;
    public int UnderReviewCount => PendingReviews.Count(r => r.Status == "Submitted" || r.Status == "UnderReview");
    public int StudentPendingCount => PendingReviews.Count(r => string.Equals(r.TargetType, "Student", StringComparison.OrdinalIgnoreCase));
    public int TeacherPendingCount => PendingReviews.Count(r => string.Equals(r.TargetType, "Teacher", StringComparison.OrdinalIgnoreCase));
    public int ReturnedCount => PendingReviews.Count(r => r.Status == "Returned");
    public string? SuccessMessage { get; set; }
    public string? ErrorMessage { get; set; }
}

public class CalendarViewModel
{
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public IReadOnlyList<DateTime> Days { get; set; } = new List<DateTime>();
    public IReadOnlyList<ScheduleEventDto> Events { get; set; } = new List<ScheduleEventDto>();
    public string? SuccessMessage { get; set; }
    public string? ErrorMessage { get; set; }
}
