namespace EduScope.Contracts.TeacherForms;

public class TeacherFormDto
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid SchoolId { get; set; }
    public Guid BranchId { get; set; }
    public Guid? TemplateId { get; set; }
    public Guid? TemplateVersionId { get; set; }
    public string TemplateName { get; set; } = string.Empty;
    public string TemplateCode { get; set; } = string.Empty;

    public Guid TeacherUserId { get; set; }
    public string TeacherName { get; set; } = string.Empty;

    public Guid? AcademicSessionId { get; set; }
    public string? AcademicSessionName { get; set; }
    public Guid? ClassSectionId { get; set; }
    public string? GradeName { get; set; }
    public string? SectionName { get; set; }
    public Guid? SubjectId { get; set; }
    public string? SubjectName { get; set; }

    public string Title { get; set; } = string.Empty;
    public string? ReportingPeriod { get; set; }
    public DateTime FormDate { get; set; }
    public DateTime? DueDate { get; set; }
    public decimal? CoveragePercentage { get; set; }
    public string Remarks { get; set; } = string.Empty;

    public string Status { get; set; } = "Draft";
    public DateTime? SubmittedAtUtc { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }
    public string? ReviewedByName { get; set; }
    public DateTime CreatedAtUtc { get; set; }

    public List<TeacherFormResponseDto> Responses { get; set; } = new();
}

public class TeacherFormResponseDto
{
    public Guid Id { get; set; }
    public Guid CriterionId { get; set; }
    public string CriterionCode { get; set; } = string.Empty;
    public string CriterionTitle { get; set; } = string.Empty;
    public decimal? NumericScore { get; set; }
    public string? StringValue { get; set; }
    public bool IsNotApplicable { get; set; }
    public string? NotApplicableReason { get; set; }
    public string? Remarks { get; set; }
    public Guid? AttachmentFileId { get; set; }
    public string? AttachmentFileName { get; set; }
}

public class AssignTeacherFormRequest
{
    public Guid TemplateId { get; set; }
    public Guid TeacherUserId { get; set; }
    public Guid? AcademicSessionId { get; set; }
    public Guid? ClassSectionId { get; set; }
    public Guid? SubjectId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? ReportingPeriod { get; set; }
    public DateTime? DueDate { get; set; }
    public string? InitialRemarks { get; set; }
}

public class TeacherFormResponseItem
{
    public Guid CriterionId { get; set; }
    public decimal? NumericScore { get; set; }
    public string? StringValue { get; set; }
    public bool IsNotApplicable { get; set; }
    public string? NotApplicableReason { get; set; }
    public string? Remarks { get; set; }
    public Guid? AttachmentFileId { get; set; }
    public string? AttachmentFileName { get; set; }
}

public class SaveTeacherFormDraftRequest
{
    public decimal? CoveragePercentage { get; set; }
    public string? GeneralRemarks { get; set; }
    public List<TeacherFormResponseItem> Responses { get; set; } = new();
}

public class SubmitTeacherFormRequest
{
    public decimal? CoveragePercentage { get; set; }
    public string? GeneralRemarks { get; set; }
    public List<TeacherFormResponseItem> Responses { get; set; } = new();
}
