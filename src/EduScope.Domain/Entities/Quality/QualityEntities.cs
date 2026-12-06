using EduScope.Domain.Common;
using EduScope.Domain.Entities.Assessments;
using EduScope.Domain.Entities.Templates;
using EduScope.Domain.Enums;

namespace EduScope.Domain.Entities.Quality;

public class TeacherForm : AuditableEntity, IBranchScopedEntity
{
    public Guid TenantId { get; set; }
    public Guid SchoolId { get; set; }
    public Guid BranchId { get; set; }

    public Guid? TemplateId { get; set; }
    public Guid? TemplateVersionId { get; set; }
    public TemplateVersion? TemplateVersion { get; set; }

    public Guid TeacherUserId { get; set; }
    public string TeacherName { get; set; } = string.Empty;

    public Guid? AcademicSessionId { get; set; }
    public Guid? ClassSectionId { get; set; }
    public Guid? SubjectId { get; set; }

    public string Title { get; set; } = string.Empty; // e.g. "Weekly Syllabus Progress"
    public string GradeName { get; set; } = string.Empty; // e.g. "Grade 7-A"
    public string SubjectName { get; set; } = string.Empty; // e.g. "English"
    public string? ReportingPeriod { get; set; } // e.g. "Week of Nov 17, 2026"
    public DateTime FormDate { get; set; } = DateTime.UtcNow.Date;
    public DateTime? DueDate { get; set; }
    public decimal? CoveragePercentage { get; set; }
    public string Remarks { get; set; } = string.Empty;

    public string Status { get; set; } = "Draft"; // Draft, Submitted, Reviewed
    public DateTime? SubmittedAtUtc { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }
    public Guid? ReviewedByUserId { get; set; }

    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public ICollection<TeacherFormResponse> Responses { get; set; } = new List<TeacherFormResponse>();
}

public class TeacherFormResponse : BaseEntity, ITenantScopedEntity
{
    public Guid TenantId { get; set; }
    public Guid TeacherFormId { get; set; }
    public TeacherForm? TeacherForm { get; set; }

    public Guid CriterionId { get; set; }
    public TemplateCriterion? Criterion { get; set; }

    public decimal? NumericScore { get; set; }
    public string? StringValue { get; set; }
    public bool IsNotApplicable { get; set; }
    public string? NotApplicableReason { get; set; }
    public string? Remarks { get; set; }
    public Guid? AttachmentFileId { get; set; }
    public string? AttachmentFileName { get; set; }
}

public class ObservationRelease : AuditableEntity, IBranchScopedEntity
{
    public Guid TenantId { get; set; }
    public Guid SchoolId { get; set; }
    public Guid BranchId { get; set; }

    public Guid AssessmentInstanceId { get; set; }
    public Guid TeacherUserId { get; set; }

    public DateTime ReleasedAtUtc { get; set; } = DateTime.UtcNow;
    public bool IsAcknowledged { get; set; }
    public DateTime? AcknowledgedAtUtc { get; set; }
    public string? TeacherResponseRemarks { get; set; }
}

public class CorrectiveAction : AuditableEntity, IBranchScopedEntity
{
    public Guid TenantId { get; set; }
    public Guid SchoolId { get; set; }
    public Guid BranchId { get; set; }

    public Guid? AssessmentInstanceId { get; set; }
    public AssessmentInstance? AssessmentInstance { get; set; }

    public Guid? CriterionId { get; set; }
    public TemplateCriterion? Criterion { get; set; }

    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? ExpectedOutcome { get; set; }

    public Guid AssignedToUserId { get; set; }
    public string AssignedToName { get; set; } = string.Empty;

    public Guid CreatedByUserId { get; set; }
    public string CreatedByName { get; set; } = string.Empty;

    public ActionPriority Priority { get; set; } = ActionPriority.Medium;
    public ActionStatus Status { get; set; } = ActionStatus.Open;

    public DateTime DueDate { get; set; }
    public DateTime? SubmittedForVerificationAtUtc { get; set; }
    public DateTime? ResolvedAtUtc { get; set; }
    public DateTime? VerifiedAtUtc { get; set; }
    public Guid? VerifiedByUserId { get; set; }
    public string? VerifiedByName { get; set; }
    public DateTime? ClosedAtUtc { get; set; }
    public Guid? ClosedByUserId { get; set; }
    public string? ClosureRemarks { get; set; }
    public string? LastReturnReason { get; set; }
    public bool WasClosedLate { get; set; }

    public string? LinkedItemReference { get; set; } // e.g. "T-1006"

    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public ICollection<CorrectiveActionUpdate> Updates { get; set; } = new List<CorrectiveActionUpdate>();
    public ICollection<CorrectiveActionHistory> History { get; set; } = new List<CorrectiveActionHistory>();
}

public class CorrectiveActionUpdate : BaseEntity, ITenantScopedEntity
{
    public Guid TenantId { get; set; }
    public Guid CorrectiveActionId { get; set; }
    public CorrectiveAction? CorrectiveAction { get; set; }

    public Guid AuthorUserId { get; set; }
    public string AuthorName { get; set; } = string.Empty;
    public string AuthorRole { get; set; } = string.Empty;

    public CorrectiveActionUpdateType UpdateType { get; set; } = CorrectiveActionUpdateType.ProgressNote;
    public string Notes { get; set; } = string.Empty;

    public Guid? EvidenceFileId { get; set; }
    public string? EvidenceFileName { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class CorrectiveActionHistory : BaseEntity, ITenantScopedEntity
{
    public Guid TenantId { get; set; }
    public Guid CorrectiveActionId { get; set; }
    public CorrectiveAction? CorrectiveAction { get; set; }

    public Guid ActorUserId { get; set; }
    public string ActorName { get; set; } = string.Empty;
    public string ActorRole { get; set; } = string.Empty;

    public string EventType { get; set; } = string.Empty;
    public ActionStatus? PreviousStatus { get; set; }
    public ActionStatus NewStatus { get; set; }
    public string? Remarks { get; set; }
    public Guid? EvidenceFileId { get; set; }

    public DateTime OccurredAtUtc { get; set; } = DateTime.UtcNow;
}
