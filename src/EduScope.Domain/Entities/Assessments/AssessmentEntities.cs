using EduScope.Domain.Common;
using EduScope.Domain.Entities.Tasks;
using EduScope.Domain.Entities.Templates;
using EduScope.Domain.Enums;

namespace EduScope.Domain.Entities.Assessments;

public class AssessmentInstance : AuditableEntity, IBranchScopedEntity
{
    public Guid TenantId { get; set; }
    public Guid SchoolId { get; set; }
    public Guid BranchId { get; set; }

    public Guid TaskOccurrenceId { get; set; }
    public TaskOccurrence? TaskOccurrence { get; set; }

    public Guid TemplateVersionId { get; set; }
    public TemplateVersion? TemplateVersion { get; set; }

    public Guid TargetId { get; set; }
    public AssessmentTargetType TargetType { get; set; }
    public string TargetDisplayName { get; set; } = string.Empty;

    public Guid EvaluatorUserId { get; set; }
    public AssessmentStatus Status { get; set; } = AssessmentStatus.Draft;

    public Guid? AcademicSessionId { get; set; }
    public Guid? ClassSectionId { get; set; }
    public Guid? SubjectId { get; set; }

    public decimal? RawScoreEarned { get; set; }
    public decimal? MaxScorePossible { get; set; }
    public decimal? NormalizedPercentage { get; set; }
    public string? EvaluatorRemarks { get; set; }

    public DateTime? SubmittedAtUtc { get; set; }
    public DateTime? ApprovedAtUtc { get; set; }
    public Guid? ApprovedByUserId { get; set; }
    public string? ReviewRemarks { get; set; }
    public string? ReturnReason { get; set; }
    public Guid? ReviewedByUserId { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }

    public ApprovalMode ApprovalPolicySnapshot { get; set; } = ApprovalMode.SingleTier;
    public int RequiredApprovalTiers { get; set; } = 1;
    public int CurrentApprovalTier { get; set; } = 1;

    public bool IsReleased { get; set; }
    public DateTime? ReleasedAtUtc { get; set; }
    public Guid? ReleasedByUserId { get; set; }
    public ObservationReleaseMode? ReleasePolicySnapshot { get; set; }

    public DateTime? AcknowledgedAtUtc { get; set; }
    public Guid? AcknowledgedByUserId { get; set; }
    public string? TeacherReflectionNotes { get; set; }

    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public ICollection<AssessmentResponse> Responses { get; set; } = new List<AssessmentResponse>();
    public ICollection<AssessmentApprovalHistory> ApprovalHistory { get; set; } = new List<AssessmentApprovalHistory>();
}

public class AssessmentApprovalHistory : BaseEntity, ITenantScopedEntity
{
    public Guid TenantId { get; set; }
    public Guid AssessmentInstanceId { get; set; }
    public AssessmentInstance? AssessmentInstance { get; set; }

    public int ApprovalTier { get; set; } = 1;
    public Guid ReviewerUserId { get; set; }
    public string ReviewerName { get; set; } = string.Empty;
    public string ReviewerRole { get; set; } = string.Empty;

    public ApprovalDecision Decision { get; set; }
    public string? Remarks { get; set; }

    public AssessmentStatus PreviousStatus { get; set; }
    public AssessmentStatus NextStatus { get; set; }
    public int PreviousTier { get; set; } = 1;
    public int NextTier { get; set; } = 1;

    public DateTime DecidedAtUtc { get; set; } = DateTime.UtcNow;
}

public class AssessmentResponse : BaseEntity, ITenantScopedEntity
{
    public Guid TenantId { get; set; }
    public Guid AssessmentInstanceId { get; set; }
    public AssessmentInstance? AssessmentInstance { get; set; }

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
