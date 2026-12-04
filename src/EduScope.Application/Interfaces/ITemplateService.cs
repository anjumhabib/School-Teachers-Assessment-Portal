using EduScope.Contracts.Templates;
using EduScope.Domain.Enums;

namespace EduScope.Application.Interfaces;

public interface ITemplateService
{
    Task<IReadOnlyList<AssessmentTemplateDto>> GetTemplatesAsync(
        Guid tenantId,
        Guid? schoolId = null,
        Guid? branchId = null,
        TemplateType? type = null,
        CancellationToken ct = default);

    Task<AssessmentTemplateDto?> GetTemplateByIdAsync(Guid id, CancellationToken ct = default);

    Task<AssessmentTemplateDto> CreateTemplateAsync(
        Guid tenantId,
        CreateTemplateRequest request,
        string userEmail,
        CancellationToken ct = default);

    Task<AssessmentTemplateDto> UpdateTemplateAsync(
        Guid id,
        UpdateTemplateRequest request,
        CancellationToken ct = default);

    Task<bool> ArchiveTemplateAsync(Guid id, CancellationToken ct = default);

    Task<IReadOnlyList<TemplateVersionDto>> GetVersionsAsync(Guid templateId, CancellationToken ct = default);

    Task<TemplateVersionDto?> GetVersionDetailsAsync(Guid versionId, CancellationToken ct = default);

    Task<TemplateVersionDto?> GetCurrentPublishedVersionAsync(Guid templateId, CancellationToken ct = default);

    Task<TemplateVersionDto> PublishVersionAsync(
        Guid versionId,
        PublishTemplateVersionRequest request,
        Guid userId,
        string userEmail,
        CancellationToken ct = default);

    Task<TemplateVersionDto> CreateNewDraftVersionAsync(
        Guid templateId,
        CreateNewVersionRequest request,
        string userEmail,
        CancellationToken ct = default);

    Task<TemplateCriterionDto> AddCriterionAsync(
        Guid versionId,
        CreateCriterionRequest request,
        CancellationToken ct = default);

    Task<TemplateCriterionDto> UpdateCriterionAsync(
        Guid criterionId,
        UpdateCriterionRequest request,
        CancellationToken ct = default);

    Task<bool> DeleteCriterionAsync(Guid criterionId, CancellationToken ct = default);

    Task<bool> MoveCriterionAsync(
        Guid criterionId,
        MoveCriterionRequest request,
        CancellationToken ct = default);

    Task<TemplateVersionDto> SaveHierarchyAsync(
        Guid templateId,
        Guid versionId,
        SaveTemplateHierarchyRequest request,
        CancellationToken ct = default);

    Task<ScoreCalculationPreviewResponse> PreviewCalculateScoreAsync(
        ScoreCalculationPreviewRequest request,
        CancellationToken ct = default);
}
