using EduScope.Domain.Common;
using EduScope.Domain.Entities.Assessments;
using EduScope.Domain.Entities.Templates;
using EduScope.Domain.Enums;

namespace EduScope.Domain.Entities.Tasks;

public class AssignmentPlan : AuditableEntity, IBranchScopedEntity
{
    public Guid TenantId { get; set; }
    public Guid SchoolId { get; set; }
    public Guid BranchId { get; set; }

    public string Title { get; set; } = string.Empty;
    public string? Instructions { get; set; }

    public Guid TemplateId { get; set; }
    public AssessmentTemplate? Template { get; set; }

    public Guid AssigneeUserId { get; set; }
    public AssessmentTargetType TargetType { get; set; }

    public Guid? AcademicSessionId { get; set; }
    public Guid? GradeClassId { get; set; }
    public Guid? ClassSectionId { get; set; }
    public Guid? SubjectId { get; set; }
    public Guid? TargetTeacherUserId { get; set; }
    public Guid? SupervisorUserId { get; set; }

    public string ScopeDescription { get; set; } = string.Empty; // e.g. "Grade 7-A · English"
    public string? TargetScopeJson { get; set; } // Detailed scope filter JSON

    public string ExecutionMode { get; set; } = "SingleTarget"; // "SingleTarget", "PerStudent", "WholeClass"
    public string Priority { get; set; } = "Normal"; // "Low", "Normal", "High", "Critical"
    public string Status { get; set; } = "Active"; // "Active", "Paused", "Completed", "Archived"

    public RecurrenceFrequency Frequency { get; set; } = RecurrenceFrequency.Weekly;
    public string? RecurrenceRuleJson { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public int DueDaysOffset { get; set; } = 2; // Due X days after occurrence date
    public bool IsActive { get; set; } = true;

    public DateTime? LastOccurrenceDate { get; set; }
    public DateTime? NextOccurrenceDate { get; set; }

    public ICollection<TaskOccurrence> Occurrences { get; set; } = new List<TaskOccurrence>();
}

public class TaskOccurrence : AuditableEntity, IBranchScopedEntity
{
    public Guid TenantId { get; set; }
    public Guid SchoolId { get; set; }
    public Guid BranchId { get; set; }

    public Guid? AssignmentPlanId { get; set; }
    public AssignmentPlan? AssignmentPlan { get; set; }

    public Guid TemplateVersionId { get; set; }
    public TemplateVersion? TemplateVersion { get; set; }

    public Guid AssigneeUserId { get; set; }
    public string AssigneeName { get; set; } = string.Empty;

    public Guid? AcademicSessionId { get; set; }
    public Guid? GradeClassId { get; set; }
    public Guid? ClassSectionId { get; set; }
    public Guid? SubjectId { get; set; }
    public Guid? TargetId { get; set; }
    public Guid? SupervisorUserId { get; set; }

    public string Title { get; set; } = string.Empty; // e.g. "Classroom Observation"
    public string TargetName { get; set; } = string.Empty; // e.g. "Ayesha Malik"
    public AssessmentTargetType TargetType { get; set; } = AssessmentTargetType.Teacher;
    public string GradeName { get; set; } = string.Empty; // e.g. "Grade 7-A"
    public string SubjectName { get; set; } = string.Empty; // e.g. "English"
    public string ExecutionMode { get; set; } = "SingleTarget"; // "SingleTarget", "PerStudent", "WholeClass"
    public string Priority { get; set; } = "Normal";

    public DateTime ScheduledDate { get; set; }
    public DateTime DueDate { get; set; }
    public TaskOccurrenceStatus Status { get; set; } = TaskOccurrenceStatus.Scheduled;

    public decimal? ScorePercentage { get; set; }
    public string? Remarks { get; set; }

    public DateTime? SubmittedAtUtc { get; set; }
    public DateTime? ApprovedAtUtc { get; set; }
    public Guid? ApprovedByUserId { get; set; }
    public string? ReturnReason { get; set; }

    public string IdempotencyKey { get; set; } = string.Empty;
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public ICollection<AssessmentInstance> AssessmentInstances { get; set; } = new List<AssessmentInstance>();
}
