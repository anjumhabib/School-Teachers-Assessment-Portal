using EduScope.Domain.Enums;

namespace EduScope.Contracts.Templates;

public class AssessmentTemplateDto
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid? SchoolId { get; set; }
    public Guid? BranchId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Category { get; set; } = string.Empty;
    public AssessmentTargetType TargetType { get; set; }
    public TemplateType TemplateType { get; set; }
    public bool IsActive { get; set; }
    public Guid? CurrentPublishedVersionId { get; set; }
    public int LatestVersionNumber { get; set; }
    public TemplateStatus LatestVersionStatus { get; set; }
    public int CriteriaCount { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? LastModifiedAtUtc { get; set; }
}

public class TemplateVersionDto
{
    public Guid Id { get; set; }
    public Guid TemplateId { get; set; }
    public string TemplateName { get; set; } = string.Empty;
    public string TemplateCode { get; set; } = string.Empty;
    public int VersionNumber { get; set; }
    public TemplateStatus Status { get; set; }
    public string? ChangeSummary { get; set; }
    public DateTime? PublishedAtUtc { get; set; }
    public Guid? PublishedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public List<TemplateCriterionDto> Criteria { get; set; } = new();
}

public class TemplateCriterionDto
{
    public Guid Id { get; set; }
    public Guid TemplateVersionId { get; set; }
    public Guid? ParentId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }

    public CriterionResponseType ResponseType { get; set; }
    public CriterionScoringMode ScoringMode { get; set; }

    public decimal MinScore { get; set; }
    public decimal MaxScore { get; set; }
    public decimal Weight { get; set; }
    public bool IsRequired { get; set; }
    public bool AllowNotApplicable { get; set; }
    public bool AllowRemarks { get; set; }
    public bool RequireRemarks { get; set; }
    public bool AllowEvidence { get; set; }
    public bool RequireEvidence { get; set; }
    public string? ChoiceOptionsJson { get; set; }
    public string? ValidationRulesJson { get; set; }
    public int DisplayOrder { get; set; }
    public int Level { get; set; }

    public List<TemplateCriterionDto> Children { get; set; } = new();
}

public class CreateTemplateRequest
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Category { get; set; } = "General";
    public AssessmentTargetType TargetType { get; set; } = AssessmentTargetType.Teacher;
    public TemplateType TemplateType { get; set; } = TemplateType.Assessment;
    public Guid? SchoolId { get; set; }
    public Guid? BranchId { get; set; }
}

public class UpdateTemplateRequest
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Category { get; set; } = string.Empty;
    public AssessmentTargetType TargetType { get; set; }
    public TemplateType TemplateType { get; set; }
    public bool IsActive { get; set; }
}

public class CreateCriterionRequest
{
    public Guid? ParentId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public CriterionResponseType ResponseType { get; set; } = CriterionResponseType.Rating1To5;
    public CriterionScoringMode ScoringMode { get; set; } = CriterionScoringMode.Direct;
    public decimal MinScore { get; set; } = 0m;
    public decimal MaxScore { get; set; } = 5m;
    public decimal Weight { get; set; } = 1m;
    public bool IsRequired { get; set; } = true;
    public bool AllowNotApplicable { get; set; } = false;
    public bool AllowRemarks { get; set; } = true;
    public bool RequireRemarks { get; set; } = false;
    public bool AllowEvidence { get; set; } = false;
    public bool RequireEvidence { get; set; } = false;
    public string? ChoiceOptionsJson { get; set; }
    public string? ValidationRulesJson { get; set; }
    public int DisplayOrder { get; set; }
}

public class UpdateCriterionRequest
{
    public Guid? ParentId { get; set; }
    public bool UpdateParent { get; set; } = false;
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public CriterionResponseType ResponseType { get; set; }
    public CriterionScoringMode ScoringMode { get; set; }
    public decimal MinScore { get; set; }
    public decimal MaxScore { get; set; }
    public decimal Weight { get; set; }
    public bool IsRequired { get; set; }
    public bool AllowNotApplicable { get; set; }
    public bool AllowRemarks { get; set; }
    public bool RequireRemarks { get; set; }
    public bool AllowEvidence { get; set; }
    public bool RequireEvidence { get; set; }
    public string? ChoiceOptionsJson { get; set; }
    public string? ValidationRulesJson { get; set; }
    public int DisplayOrder { get; set; }
}

public class MoveCriterionRequest
{
    public string Direction { get; set; } = "up"; // "up", "down", or "reparent"
    public bool ChangeParent { get; set; }
    public Guid? NewParentId { get; set; } // If changing parent
}

public class HierarchyNodeInput
{
    public Guid CriterionId { get; set; }
    public Guid? ParentId { get; set; }
    public int DisplayOrder { get; set; }
}

public class SaveTemplateHierarchyRequest
{
    public List<HierarchyNodeInput> Nodes { get; set; } = new();
}

public class PublishTemplateVersionRequest
{
    public string? ChangeSummary { get; set; }
}

public class CreateNewVersionRequest
{
    public string? VersionNotes { get; set; }
}

public class CriterionResponseSample
{
    public Guid CriterionId { get; set; }
    public decimal? NumericScore { get; set; }
    public string? StringValue { get; set; }
    public bool IsNotApplicable { get; set; }
    public string? NotApplicableReason { get; set; }
    public string? Remarks { get; set; }
}

public class ScoreCalculationPreviewRequest
{
    public Guid TemplateVersionId { get; set; }
    public List<CriterionResponseSample> Responses { get; set; } = new();
}

public class ScoreCalculationPreviewResponse
{
    public decimal? RawScoreEarned { get; set; }
    public decimal? MaxScorePossible { get; set; }
    public decimal? NormalizedPercentage { get; set; }
    public bool IsFullyScored { get; set; }
    public Dictionary<Guid, decimal> CriterionScores { get; set; } = new();
    public List<string> ValidationErrors { get; set; } = new();
}
