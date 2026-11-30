using EduScope.Domain.Common;
using EduScope.Domain.Enums;

namespace EduScope.Domain.Entities.Templates;

public class AssessmentTemplate : AuditableEntity, ITenantScopedEntity
{
    public Guid TenantId { get; set; }
    public Guid? SchoolId { get; set; }
    public Guid? BranchId { get; set; }

    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Category { get; set; } = string.Empty; // e.g. "Teacher", "Student", "Subject", "Progress"
    public AssessmentTargetType TargetType { get; set; } = AssessmentTargetType.Teacher;
    public TemplateType TemplateType { get; set; } = TemplateType.Assessment;
    public bool IsActive { get; set; } = true;
    public Guid? CurrentPublishedVersionId { get; set; }

    public ICollection<TemplateVersion> Versions { get; set; } = new List<TemplateVersion>();
}

public class TemplateVersion : AuditableEntity, ITenantScopedEntity
{
    public Guid TenantId { get; set; }
    public Guid TemplateId { get; set; }
    public AssessmentTemplate? Template { get; set; }

    public int VersionNumber { get; set; }
    public TemplateStatus Status { get; set; } = TemplateStatus.Draft;
    public string? ChangeSummary { get; set; }
    public DateTime? PublishedAtUtc { get; set; }
    public Guid? PublishedByUserId { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public ICollection<TemplateCriterion> Criteria { get; set; } = new List<TemplateCriterion>();
}

public class TemplateCriterion : BaseEntity, ITenantScopedEntity
{
    public Guid TenantId { get; set; }
    public Guid TemplateVersionId { get; set; }
    public TemplateVersion? TemplateVersion { get; set; }

    public Guid? ParentId { get; set; }
    public TemplateCriterion? Parent { get; set; }
    public ICollection<TemplateCriterion> Children { get; set; } = new List<TemplateCriterion>();

    public string Code { get; set; } = string.Empty; // e.g. "1.1", "C1"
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
