using EduScope.Contracts.Tasks;

namespace EduScope.Contracts.Observations;

public class ObservationFilter
{
    public string? Status { get; set; }
    public Guid? BranchId { get; set; }
    public string? Search { get; set; }
}

public class ObservationSummaryDto
{
    public Guid AssessmentInstanceId { get; set; }
    public Guid TaskOccurrenceId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string TemplateName { get; set; } = string.Empty;
    public DateTime ObservationDateUtc { get; set; }
    public DateTime ObservationLocalDate { get; set; }

    public Guid SchoolId { get; set; }
    public string SchoolName { get; set; } = string.Empty;
    public Guid BranchId { get; set; }
    public string BranchName { get; set; } = string.Empty;
    public string TimeZoneId { get; set; } = "UTC";

    public Guid TeacherUserId { get; set; }
    public string TeacherName { get; set; } = string.Empty;

    public Guid EvaluatorUserId { get; set; }
    public string EvaluatorName { get; set; } = string.Empty;

    public decimal? RawScoreEarned { get; set; }
    public decimal? MaxScorePossible { get; set; }
    public decimal? NormalizedPercentage { get; set; }

    public string Status { get; set; } = "Approved";
    public string? ReleasePolicySnapshot { get; set; }
    public bool IsReleased { get; set; }
    public DateTime? ReleasedAtUtc { get; set; }
    public DateTime? ReleasedAtLocal { get; set; }
    public Guid? ReleasedByUserId { get; set; }
    public string? ReleasedByName { get; set; }
    public bool IsHistoricalCompatibilityRecord { get; set; }

    public bool IsAcknowledged { get; set; }
    public DateTime? AcknowledgedAtUtc { get; set; }
    public DateTime? AcknowledgedAtLocal { get; set; }
    public Guid? AcknowledgedByUserId { get; set; }
    public string? AcknowledgedByName { get; set; }
    public string? TeacherReflectionNotes { get; set; }

    public DateTime? ApprovedAtUtc { get; set; }
    public DateTime? ApprovedAtLocal { get; set; }
    public string? ApprovedByName { get; set; }
    public string? EvaluatorRemarks { get; set; }
    public string? ReviewRemarks { get; set; }

    public bool CanRelease { get; set; }
    public bool CanAcknowledge { get; set; }
}

public class ObservationDetailDto : ObservationSummaryDto
{
    public string? GradeName { get; set; }
    public string? SectionName { get; set; }
    public string? SubjectName { get; set; }
    public int? TemplateVersionNumber { get; set; }
    public bool IsSupervisorView { get; set; }

    public List<AssessmentApprovalHistoryDto> ApprovalHistory { get; set; } = new();
    public List<TaskCriterionDto> CriteriaTree { get; set; } = new();
    public List<AssessmentResponseDto> Responses { get; set; } = new();
}

public class AcknowledgeObservationRequest
{
    public string? ReflectionNotes { get; set; }
}
