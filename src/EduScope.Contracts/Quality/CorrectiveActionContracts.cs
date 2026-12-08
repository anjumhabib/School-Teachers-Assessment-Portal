using EduScope.Domain.Enums;

namespace EduScope.Contracts.Quality;

public class CorrectiveActionFilter
{
    public string? Status { get; set; }
    public string? Priority { get; set; }
    public Guid? BranchId { get; set; }
    public Guid? AssignedToUserId { get; set; }
    public Guid? AssessmentInstanceId { get; set; }
    public string? Search { get; set; }
    public string? SortBy { get; set; }
}

public class CorrectiveActionBoardDto
{
    public int TotalCount { get; set; }
    public int OpenCount { get; set; }
    public int InProgressCount { get; set; }
    public int DueSoonCount { get; set; }
    public int OverdueCount { get; set; }
    public int AwaitingVerificationCount { get; set; }
    public int ReturnedCount { get; set; }
    public int CompletedCount { get; set; }
    public bool CanCreate { get; set; }
    public bool IsSupervisorView { get; set; }
    public bool IsReadOnlyOversight { get; set; }
    public List<CorrectiveActionSummaryDto> Items { get; set; } = new();
}

public class CorrectiveActionSummaryDto
{
    public Guid Id { get; set; }
    public Guid SchoolId { get; set; }
    public string SchoolName { get; set; } = string.Empty;
    public Guid BranchId { get; set; }
    public string BranchName { get; set; } = string.Empty;
    public string TimeZoneId { get; set; } = "Pakistan Standard Time";

    public Guid? AssessmentInstanceId { get; set; }
    public Guid? TaskOccurrenceId { get; set; }
    public string? SourceAssessmentTitle { get; set; }
    public string? SourceTargetType { get; set; }
    public string? SourceTargetName { get; set; }
    public bool CanViewSourceAssessment { get; set; }
    public string? SourceAssessmentUrl { get; set; }

    public Guid? CriterionId { get; set; }
    public string? CriterionTitle { get; set; }

    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? ExpectedOutcome { get; set; }

    public string Priority { get; set; } = "Medium";
    public string Status { get; set; } = "Open";
    public string StatusLabel { get; set; } = "Open";

    public Guid AssignedToUserId { get; set; }
    public string AssignedToName { get; set; } = string.Empty;
    public Guid CreatedByUserId { get; set; }
    public string CreatedByName { get; set; } = string.Empty;

    public DateTime DueDate { get; set; }
    public bool IsOverdue { get; set; }
    public bool IsDueSoon { get; set; }
    public bool WasClosedLate { get; set; }

    public DateTime CreatedAtUtc { get; set; }
    public DateTime CreatedAtLocal { get; set; }
    public DateTime? LastModifiedAtUtc { get; set; }
    public DateTime? LastModifiedAtLocal { get; set; }
    public DateTime? SubmittedForVerificationAtUtc { get; set; }
    public DateTime? SubmittedForVerificationAtLocal { get; set; }
    public DateTime? VerifiedAtUtc { get; set; }
    public DateTime? VerifiedAtLocal { get; set; }
    public string? VerifiedByName { get; set; }
    public DateTime? ClosedAtUtc { get; set; }
    public DateTime? ClosedAtLocal { get; set; }

    public string? LastReturnReason { get; set; }
    public string? ClosureRemarks { get; set; }

    public int UpdatesCount { get; set; }
    public int EvidenceCount { get; set; }

    public bool IsAssignedToCurrentUser { get; set; }
    public bool IsCurrentAttemptSubmitter { get; set; }
    public int CurrentSubmissionAttempt { get; set; }
    public Guid? LastSubmittedByUserId { get; set; }
    public string? LastSubmittedByName { get; set; }
    public bool CanEditDetails { get; set; }
    public bool CanReassign { get; set; }
    public bool CanStart { get; set; }
    public bool CanAddUpdate { get; set; }
    public bool CanAddAssigneeProgress { get; set; }
    public bool CanAddSupervisorComment { get; set; }
    public bool CanSubmitForVerification { get; set; }
    public bool CanVerifyAndClose { get; set; }
    public bool CanReturnForWork { get; set; }
    public bool CanReopen { get; set; }
    public bool CanCancel { get; set; }
}

public class CorrectiveActionDetailDto : CorrectiveActionSummaryDto
{
    public List<CorrectiveActionUpdateDto> Updates { get; set; } = new();
    public List<CorrectiveActionHistoryDto> History { get; set; } = new();
    public List<CorrectiveActionEvidenceDto> EvidenceFiles { get; set; } = new();
}

public class CorrectiveActionUpdateDto
{
    public Guid Id { get; set; }
    public Guid AuthorUserId { get; set; }
    public string AuthorName { get; set; } = string.Empty;
    public string AuthorRole { get; set; } = string.Empty;
    public string UpdateType { get; set; } = string.Empty;
    public string UpdateTypeLabel { get; set; } = string.Empty;
    public bool IsSupervisorComment { get; set; }
    public int? SubmissionAttemptNumber { get; set; }
    public string Notes { get; set; } = string.Empty;
    public Guid? EvidenceFileId { get; set; }
    public string? EvidenceFileName { get; set; }
    public string? EvidenceDownloadUrl { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime CreatedAtLocal { get; set; }
}

public class CorrectiveActionHistoryDto
{
    public Guid Id { get; set; }
    public Guid ActorUserId { get; set; }
    public string ActorName { get; set; } = string.Empty;
    public string ActorRole { get; set; } = string.Empty;
    public string EventType { get; set; } = string.Empty;
    public string EventLabel { get; set; } = string.Empty;
    public string? PreviousStatus { get; set; }
    public string? PreviousStatusLabel { get; set; }
    public string NewStatus { get; set; } = string.Empty;
    public string NewStatusLabel { get; set; } = string.Empty;
    public string? Remarks { get; set; }
    public Guid? EvidenceFileId { get; set; }
    public DateTime OccurredAtUtc { get; set; }
    public DateTime OccurredAtLocal { get; set; }
}

public class CorrectiveActionEvidenceDto
{
    public Guid FileId { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string DownloadUrl { get; set; } = string.Empty;
    public string UploadedByName { get; set; } = string.Empty;
    public DateTime UploadedAtUtc { get; set; }
    public DateTime UploadedAtLocal { get; set; }
    public string? Notes { get; set; }
}

public class CorrectiveActionAssigneeOptionDto
{
    public Guid UserId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PrimaryRole { get; set; } = string.Empty;
    public string DisplayLabel { get; set; } = string.Empty;
    public List<string> ScopeRoles { get; set; } = new();
}

public class CreateCorrectiveActionRequest
{
    public Guid? AssessmentInstanceId { get; set; }
    public Guid? CriterionId { get; set; }
    public Guid? BranchId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? ExpectedOutcome { get; set; }
    public Guid AssignedToUserId { get; set; }
    public ActionPriority Priority { get; set; } = ActionPriority.Medium;
    public DateTime DueDate { get; set; }
}

public class UpdateCorrectiveActionRequest
{
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? ExpectedOutcome { get; set; }
    public ActionPriority Priority { get; set; } = ActionPriority.Medium;
    public DateTime DueDate { get; set; }
}

public class AssignCorrectiveActionRequest
{
    public Guid AssignedToUserId { get; set; }
    public string? Reason { get; set; }
}

public class AddCorrectiveActionUpdateRequest
{
    public string Notes { get; set; } = string.Empty;
    public Guid? EvidenceFileId { get; set; }
}

public class SubmitCorrectiveActionRequest
{
    public string? Notes { get; set; }
    public Guid? EvidenceFileId { get; set; }
}

public class VerifyCorrectiveActionRequest
{
    public string? Remarks { get; set; }
}

public class ReturnCorrectiveActionRequest
{
    public string Reason { get; set; } = string.Empty;
}

public class ReopenCorrectiveActionRequest
{
    public string Reason { get; set; } = string.Empty;
}

public class CancelCorrectiveActionRequest
{
    public string Reason { get; set; } = string.Empty;
}
