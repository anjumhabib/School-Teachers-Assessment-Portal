namespace EduScope.Contracts.Tasks;

public record TaskDto(
    string Id,
    string Code,
    string Title,
    string TemplateCode,
    string TemplateName,
    int TemplateVersion,
    string AssigneeName,
    string TargetName,
    string TargetType,
    string GradeName,
    string SubjectName,
    DateTime ScheduledDate,
    DateTime DueDate,
    string Status,
    decimal? ScorePercentage,
    string? Remarks,
    string SchoolName,
    string BranchName,
    IReadOnlyList<TaskCriterionDto> Criteria,
    Guid? AssignmentPlanId = null,
    Guid? TemplateVersionId = null,
    Guid? TargetId = null,
    Guid? AssigneeUserId = null,
    string? ExecutionMode = null,
    string? Priority = null,
    string? ReturnReason = null,
    string? TaskBucket = null,
    bool IsBatch = false,
    int TotalInstancesCount = 0,
    int DraftInstancesCount = 0,
    int SubmittedInstancesCount = 0,
    int ReturnedInstancesCount = 0,
    int ApprovedInstancesCount = 0,
    bool HasSavedWork = false,
    bool IsUpcoming = false,
    bool IsOverdue = false,
    Guid? ActiveInstanceId = null,
    string? SectionName = null,
    string? AcademicSessionName = null
);

public record TaskCriterionDto(
    string Code,
    string Title,
    string? ParentCode,
    string ResponseType,
    string ScoringMode,
    decimal MaxScore,
    decimal Weight,
    bool IsRequired,
    int DisplayOrder,
    string? ExistingResponse = null,
    decimal? ExistingNumericScore = null,
    bool IsNotApplicable = false,
    string? NotApplicableReason = null,
    string? Remarks = null,
    Guid? CriterionId = null,
    Guid? ParentId = null,
    int Level = 0,
    decimal MinScore = 0m,
    bool AllowNotApplicable = false,
    bool AllowRemarks = true,
    bool RequireRemarks = false,
    bool AllowEvidence = false,
    bool RequireEvidence = false,
    string? Description = null,
    string? ChoiceOptionsJson = null,
    List<TaskCriterionDto>? Children = null,
    Guid? AttachmentFileId = null,
    string? AttachmentFileName = null
)
{
    public List<TaskCriterionDto> Children { get; init; } = Children ?? new List<TaskCriterionDto>();
}

public record TaskDetailDto(
    TaskDto Task,
    List<AssessmentInstanceDto> AssessmentInstances,
    List<TaskCriterionDto> CriteriaTree,
    bool CanExecute = false,
    bool IsEvaluator = false
)
{
    public TaskDetailDto() : this(default!, new List<AssessmentInstanceDto>(), new List<TaskCriterionDto>(), false, false) { }

    public TaskDetailDto(TaskDto Task, List<AssessmentInstanceDto> AssessmentInstances, List<TaskCriterionDto> CriteriaTree)
        : this(Task, AssessmentInstances, CriteriaTree, false, false) { }
}

public class AssignmentPlanDto
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Instructions { get; set; }
    public Guid TemplateId { get; set; }
    public string TemplateCode { get; set; } = string.Empty;
    public string TemplateName { get; set; } = string.Empty;
    public int? TemplateVersionNumber { get; set; }

    public Guid SchoolId { get; set; }
    public string SchoolName { get; set; } = string.Empty;
    public Guid BranchId { get; set; }
    public string BranchName { get; set; } = string.Empty;
    public Guid? AcademicSessionId { get; set; }
    public string? AcademicSessionName { get; set; }

    public Guid AssigneeUserId { get; set; }
    public string AssigneeName { get; set; } = string.Empty;
    public Guid? SupervisorUserId { get; set; }
    public string? SupervisorName { get; set; }

    public string TargetType { get; set; } = "Teacher";
    public Guid? GradeClassId { get; set; }
    public string? GradeName { get; set; }
    public Guid? ClassSectionId { get; set; }
    public string? SectionName { get; set; }
    public Guid? SubjectId { get; set; }
    public string? SubjectName { get; set; }
    public Guid? TargetTeacherUserId { get; set; }
    public string? TargetTeacherName { get; set; }

    public string ScopeDescription { get; set; } = string.Empty;
    public string ExecutionMode { get; set; } = "SingleTarget";
    public string Priority { get; set; } = "Normal";
    public string Frequency { get; set; } = "Weekly";
    public string? RecurrenceRuleJson { get; set; }

    public DateTime StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public int DueDaysOffset { get; set; } = 2;
    public bool IsActive { get; set; } = true;
    public string Status { get; set; } = "Active";

    public DateTime? LastOccurrenceDate { get; set; }
    public DateTime? NextOccurrenceDate { get; set; }
    public int TotalOccurrencesCount { get; set; }
    public int CompletedOccurrencesCount { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

public class CreateAssignmentPlanRequest
{
    public string Title { get; set; } = string.Empty;
    public string? Instructions { get; set; }
    public Guid TemplateId { get; set; }
    public Guid? SchoolId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid? AcademicSessionId { get; set; }

    public Guid AssigneeUserId { get; set; }
    public Guid? SupervisorUserId { get; set; }
    public string TargetType { get; set; } = "Teacher"; // Teacher, Student, Class, ClassSubject

    public Guid? GradeClassId { get; set; }
    public Guid? ClassSectionId { get; set; }
    public Guid? SubjectId { get; set; }
    public Guid? TargetTeacherUserId { get; set; }

    public string ExecutionMode { get; set; } = "SingleTarget"; // SingleTarget, PerStudent, WholeClass
    public string Priority { get; set; } = "Normal"; // Low, Normal, High, Critical
    public string Frequency { get; set; } = "Weekly"; // Daily, Weekly, Monthly, Quarterly, OneTime
    public string? RecurrenceRuleJson { get; set; }

    public DateTime StartDate { get; set; } = DateTime.UtcNow.Date;
    public DateTime? EndDate { get; set; }
    public int DueDaysOffset { get; set; } = 2;
    public bool GenerateImmediateOccurrence { get; set; } = true;
}

public class UpdateAssignmentPlanRequest
{
    public string Title { get; set; } = string.Empty;
    public string? Instructions { get; set; }
    public Guid? SupervisorUserId { get; set; }
    public string Priority { get; set; } = "Normal";
    public string Frequency { get; set; } = "Weekly";
    public string? RecurrenceRuleJson { get; set; }
    public DateTime? EndDate { get; set; }
    public int DueDaysOffset { get; set; } = 2;
    public bool IsActive { get; set; } = true;
}

public class ReassignCoordinatorRequest
{
    public Guid NewAssigneeUserId { get; set; }

    /// <summary>
    /// Alias for NewAssigneeUserId to ensure seamless binding from various client and form payloads.
    /// </summary>
    public Guid NewCoordinatorUserId
    {
        get => NewAssigneeUserId;
        set { if (NewAssigneeUserId == Guid.Empty) NewAssigneeUserId = value; }
    }

    public string? Reason { get; set; }

    /// <summary>
    /// Alias for Reason to support both Reason and ReassignmentReason form inputs.
    /// </summary>
    public string? ReassignmentReason
    {
        get => Reason;
        set { if (string.IsNullOrEmpty(Reason)) Reason = value; }
    }

    public bool UpdateScheduledOccurrences { get; set; } = true;
}

public class AssignmentPlanFilter
{
    public Guid? BranchId { get; set; }
    public Guid? AcademicSessionId { get; set; }
    public Guid? TemplateId { get; set; }
    public Guid? AssigneeUserId { get; set; }
    public string? Status { get; set; }
    public string? TargetType { get; set; }
}

public class GenerateDueOccurrencesRequest
{
    public DateTime? UpToDate { get; set; }
    public Guid? BranchId { get; set; }
    public Guid? AssignmentPlanId { get; set; }
    public Guid? PlanId
    {
        get => AssignmentPlanId;
        set { if (!AssignmentPlanId.HasValue) AssignmentPlanId = value; }
    }
}

public class GenerateDueOccurrencesResult
{
    public int GeneratedCount { get; set; }
    public int SkippedExistingCount { get; set; }
    public int PlansEvaluatedCount { get; set; }
    public string Message { get; set; } = string.Empty;
    public List<string> GeneratedOccurrenceTitles { get; set; } = new();
}

public class ScheduleEventDto
{
    public Guid OccurrenceId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string TemplateName { get; set; } = string.Empty;
    public string TargetName { get; set; } = string.Empty;
    public string GradeName { get; set; } = string.Empty;
    public string SubjectName { get; set; } = string.Empty;
    public string AssigneeName { get; set; } = string.Empty;
    public DateTime ScheduledDate { get; set; }
    public DateTime DueDate { get; set; }
    public string Status { get; set; } = "Scheduled";
    public decimal? ScorePercentage { get; set; }
    public decimal? NormalizedPercentage { get => ScorePercentage; set => ScorePercentage = value; }
    public bool IsOverdue { get; set; }
}

public class AssessmentInstanceDto
{
    public Guid Id { get; set; }
    public Guid TaskOccurrenceId { get; set; }
    public Guid TemplateVersionId { get; set; }
    public Guid TargetId { get; set; }
    public string TargetType { get; set; } = "Teacher";
    public string TargetDisplayName { get; set; } = string.Empty;

    public Guid EvaluatorUserId { get; set; }
    public string EvaluatorName { get; set; } = string.Empty;
    public string Status { get; set; } = "Draft";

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
    public string? ReviewedByName { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }

    public string? TemplateName { get; set; }
    public string? TemplateCode { get; set; }
    public int? TemplateVersionNumber { get; set; }
    public string? GradeName { get; set; }
    public string? SectionName { get; set; }
    public string? SubjectName { get; set; }
    public decimal? ScorePercentage => NormalizedPercentage;
    public DateTime CreatedAtUtc { get; set; }

    public string ApprovalPolicySnapshot { get; set; } = "SingleTier";
    public int RequiredApprovalTiers { get; set; } = 1;
    public int CurrentApprovalTier { get; set; } = 1;
    public string ApprovalStatusLabel { get; set; } = string.Empty;
    public bool CanApprove { get; set; }
    public bool CanReturn { get; set; }
    public string? CannotReviewReason { get; set; }
    public string? ReturnedByName { get; set; }
    public string? ReturnedByRole { get; set; }

    public string? StudentFullName { get; set; }
    public string? StudentRollNumber { get; set; }
    public string? AcademicSessionName { get; set; }
    public string? ApprovedByName { get; set; }
    public DateTime? ApprovedAtLocal { get; set; }
    public DateTime? SubmittedAtLocal { get; set; }
    public bool IsReleased { get; set; }
    public DateTime? ReleasedAtLocal { get; set; }
    public bool IsAcknowledged { get; set; }
    public DateTime? AcknowledgedAtLocal { get; set; }
    public string? AcknowledgedByName { get; set; }
    public string? TeacherReflectionNotes { get; set; }

    public List<AssessmentResponseDto> Responses { get; set; } = new();
    public List<AssessmentApprovalHistoryDto> ApprovalHistory { get; set; } = new();
}

public class AssessmentApprovalHistoryDto
{
    public Guid Id { get; set; }
    public Guid AssessmentInstanceId { get; set; }
    public int ApprovalTier { get; set; }
    public Guid ReviewerUserId { get; set; }
    public string ReviewerName { get; set; } = string.Empty;
    public string ReviewerRole { get; set; } = string.Empty;
    public string Decision { get; set; } = string.Empty;
    public string? Remarks { get; set; }
    public string PreviousStatus { get; set; } = string.Empty;
    public string NextStatus { get; set; } = string.Empty;
    public int PreviousTier { get; set; }
    public int NextTier { get; set; }
    public DateTime DecidedAtUtc { get; set; }
}

public class AssessmentResponseDto
{
    public Guid Id { get; set; }
    public Guid CriterionId { get; set; }
    public string CriterionCode { get; set; } = string.Empty;
    public string CriterionTitle { get; set; } = string.Empty;
    public string ResponseType { get; set; } = "Rating1To5";
    public string ScoringMode { get; set; } = "Direct";
    public decimal MaxScore { get; set; }
    public decimal Weight { get; set; }
    public bool IsRequired { get; set; }

    public decimal? NumericScore { get; set; }
    public string? StringValue { get; set; }
    public bool IsNotApplicable { get; set; }
    public string? NotApplicableReason { get; set; }
    public string? Remarks { get; set; }
    public Guid? AttachmentFileId { get; set; }
    public string? AttachmentFileName { get; set; }
}

public class SaveAssessmentDraftRequest
{
    public Guid? InstanceId { get; set; }
    public string? EvaluatorRemarks { get; set; }
    public string? Remarks
    {
        get => EvaluatorRemarks;
        set { if (string.IsNullOrEmpty(EvaluatorRemarks)) EvaluatorRemarks = value; }
    }
    public List<SaveResponseInput> Responses { get; set; } = new();
}

public class SaveResponseInput
{
    public Guid CriterionId { get; set; }
    public string? CriterionCode { get; set; }
    public decimal? NumericScore { get; set; }
    public string? StringValue { get; set; }
    public bool IsNotApplicable { get; set; }
    public string? NotApplicableReason { get; set; }
    public string? Remarks { get; set; }
    public Guid? AttachmentFileId { get; set; }
    public string? AttachmentFileName { get; set; }
}

public class SubmitAssessmentRequest
{
    public Guid? InstanceId { get; set; }
    public string? EvaluatorRemarks { get; set; }
    public string? Remarks
    {
        get => EvaluatorRemarks;
        set { if (string.IsNullOrEmpty(EvaluatorRemarks)) EvaluatorRemarks = value; }
    }
    public List<SaveResponseInput> Responses { get; set; } = new();
}

public class StudentBatchRosterDto
{
    public Guid TaskOccurrenceId { get; set; }
    public string TaskTitle { get; set; } = string.Empty;
    public Guid? ClassSectionId { get; set; }
    public string GradeName { get; set; } = string.Empty;
    public string SectionName { get; set; } = string.Empty;
    public string SubjectName { get; set; } = string.Empty;
    public int TotalStudents { get; set; }
    public int CompletedCount { get; set; }
    public int InProgressCount { get; set; }
    public int PendingCount { get; set; }
    public List<StudentBatchRosterItemDto> Students { get; set; } = new();
}

public class StudentBatchRosterItemDto
{
    public Guid StudentId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string RollNumber { get; set; } = string.Empty;
    public Guid? AssessmentInstanceId { get; set; }
    public string Status { get; set; } = "Scheduled";
    public decimal? ScorePercentage { get; set; }
    public decimal? NormalizedPercentage { get => ScorePercentage; set => ScorePercentage = value; }
    public bool HasDraftResponses { get; set; }
    public bool IsCompleted { get; set; }
}

public class BatchSaveDraftRequest
{
    public Guid TaskOccurrenceId { get; set; }
    public List<StudentBatchSaveItem> Items { get; set; } = new();
    public List<StudentBatchSaveItem>? StudentDrafts
    {
        get => Items;
        set { if (value != null && (Items == null || Items.Count == 0)) Items = value; }
    }
}

public class StudentBatchSaveItem
{
    public Guid StudentId { get; set; }
    public Guid? AssessmentInstanceId { get; set; }
    public Guid? InstanceId
    {
        get => AssessmentInstanceId;
        set { if (!AssessmentInstanceId.HasValue) AssessmentInstanceId = value; }
    }
    public string? EvaluatorRemarks { get; set; }
    public string? Remarks
    {
        get => EvaluatorRemarks;
        set { if (string.IsNullOrEmpty(EvaluatorRemarks)) EvaluatorRemarks = value; }
    }
    public List<SaveResponseInput> Responses { get; set; } = new();
}

public class BatchSubmitRequest
{
    public Guid TaskOccurrenceId { get; set; }
    public List<Guid>? AssessmentInstanceIds { get; set; } // null or empty means submit all completed
    public List<Guid>? InstanceIds
    {
        get => AssessmentInstanceIds;
        set { if (value != null && (AssessmentInstanceIds == null || AssessmentInstanceIds.Count == 0)) AssessmentInstanceIds = value; }
    }
}

public class PendingReviewDto
{
    public Guid AssessmentInstanceId { get; set; }
    public Guid TaskOccurrenceId { get; set; }
    public string TaskCode { get; set; } = string.Empty;
    public string TaskTitle { get; set; } = string.Empty;
    public string TemplateName { get; set; } = string.Empty;
    public string TemplateCode { get; set; } = string.Empty;
    public string EvaluatorName { get; set; } = string.Empty;
    public string TargetName { get; set; } = string.Empty;
    public string TargetType { get; set; } = "Teacher";
    public string GradeName { get; set; } = string.Empty;
    public string SectionName { get; set; } = string.Empty;
    public string SubjectName { get; set; } = string.Empty;
    public decimal? ScorePercentage { get; set; }
    public decimal? NormalizedPercentage { get => ScorePercentage; set => ScorePercentage = value; }
    public DateTime? SubmittedAtUtc { get; set; }
    public string? EvaluatorRemarks { get; set; }
    public string Status { get; set; } = "Submitted";
    public string SchoolName { get; set; } = string.Empty;
    public string BranchName { get; set; } = string.Empty;
    public string ApprovalPolicySnapshot { get; set; } = "SingleTier";
    public int RequiredApprovalTiers { get; set; } = 1;
    public int CurrentApprovalTier { get; set; } = 1;
    public string ApprovalStatusLabel { get; set; } = "Awaiting Review";
}

public class ApproveAssessmentRequest
{
    public string? Remarks { get; set; }
}

public class ReturnAssessmentRequest
{
    public string ReturnReason { get; set; } = string.Empty;
}

public class ReviewFilter
{
    public Guid? BranchId { get; set; }
    public Guid? AcademicSessionId { get; set; }
    public string? TargetType { get; set; }
    public string? Status { get; set; }
}

public class ReviewDetailDto
{
    public Guid AssessmentInstanceId { get; set; }
    public Guid TaskOccurrenceId { get; set; }
    public string TaskCode { get; set; } = string.Empty;
    public string TaskTitle { get; set; } = string.Empty;
    public string TemplateName { get; set; } = string.Empty;
    public string TemplateCode { get; set; } = string.Empty;
    public int? TemplateVersionNumber { get; set; }

    public Guid TargetId { get; set; }
    public string TargetType { get; set; } = "Teacher";
    public string TargetDisplayName { get; set; } = string.Empty;
    public string GradeName { get; set; } = string.Empty;
    public string SectionName { get; set; } = string.Empty;
    public string SubjectName { get; set; } = string.Empty;
    public string SchoolName { get; set; } = string.Empty;
    public string BranchName { get; set; } = string.Empty;

    public Guid EvaluatorUserId { get; set; }
    public string EvaluatorName { get; set; } = string.Empty;
    public string Status { get; set; } = "Submitted";

    public DateTime? ScheduledDate { get; set; }
    public DateTime? DueDate { get; set; }
    public DateTime? SubmittedAtUtc { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }
    public DateTime? ApprovedAtUtc { get; set; }
    public string? ReviewedByName { get; set; }

    public decimal? RawScoreEarned { get; set; }
    public decimal? MaxScorePossible { get; set; }
    public decimal? NormalizedPercentage { get; set; }

    public string? EvaluatorRemarks { get; set; }
    public string? ReviewRemarks { get; set; }
    public string? ReturnReason { get; set; }

    public bool IsSelfEvaluation { get; set; }
    public bool CanApproveOrReturn { get; set; }
    public string? CannotReviewReason { get; set; }

    public string ApprovalPolicySnapshot { get; set; } = "SingleTier";
    public int RequiredApprovalTiers { get; set; } = 1;
    public int CurrentApprovalTier { get; set; } = 1;
    public string ApprovalStatusLabel { get; set; } = "Awaiting Review";

    public List<TaskCriterionDto> CriteriaTree { get; set; } = new();
    public List<AssessmentApprovalHistoryDto> ApprovalHistory { get; set; } = new();
}
