using EduScope.Contracts.Tasks;
using EduScope.Domain.Entities.Assessments;
using EduScope.Domain.Entities.Templates;

namespace EduScope.Infrastructure.Services;

/// <summary>
/// Builds a hierarchical rubric tree populated with responses for a single assessment instance.
/// </summary>
internal static class TaskCriterionTreeMapper
{
    public static List<TaskCriterionDto> BuildCriteriaTree(
        IReadOnlyList<TemplateCriterion> criteria,
        IDictionary<Guid, AssessmentResponse> responseMap)
    {
        var roots = criteria.Where(c => c.ParentId == null).OrderBy(c => c.DisplayOrder).ToList();
        var childLookup = criteria.Where(c => c.ParentId.HasValue).ToLookup(c => c.ParentId!.Value);

        return roots
            .Select(r => MapCriterionRecursive(r, childLookup, responseMap, criteria, 0))
            .ToList();
    }

    private static TaskCriterionDto MapCriterionRecursive(
        TemplateCriterion c,
        ILookup<Guid, TemplateCriterion> childLookup,
        IDictionary<Guid, AssessmentResponse> responseMap,
        IReadOnlyList<TemplateCriterion> allCriteria,
        int level)
    {
        responseMap.TryGetValue(c.Id, out var existingResp);
        var parent = c.ParentId.HasValue ? allCriteria.FirstOrDefault(p => p.Id == c.ParentId.Value) : null;
        var childrenDtos = new List<TaskCriterionDto>();

        var dto = new TaskCriterionDto(
            Code: c.Code,
            Title: c.Title,
            ParentCode: parent?.Code,
            ResponseType: c.ResponseType.ToString(),
            ScoringMode: c.ScoringMode.ToString(),
            MaxScore: c.MaxScore,
            Weight: c.Weight,
            IsRequired: c.IsRequired,
            DisplayOrder: c.DisplayOrder,
            ExistingResponse: existingResp?.StringValue,
            ExistingNumericScore: existingResp?.NumericScore,
            IsNotApplicable: existingResp?.IsNotApplicable ?? false,
            NotApplicableReason: existingResp?.NotApplicableReason,
            Remarks: existingResp?.Remarks,
            CriterionId: c.Id,
            ParentId: c.ParentId,
            Level: level,
            MinScore: c.MinScore,
            AllowNotApplicable: c.AllowNotApplicable,
            AllowRemarks: c.AllowRemarks,
            RequireRemarks: c.RequireRemarks,
            AllowEvidence: c.AllowEvidence,
            RequireEvidence: c.RequireEvidence,
            Description: c.Description,
            ChoiceOptionsJson: c.ChoiceOptionsJson,
            Children: childrenDtos,
            AttachmentFileId: existingResp?.AttachmentFileId,
            AttachmentFileName: existingResp?.AttachmentFileName
        );

        foreach (var child in childLookup[c.Id].OrderBy(ch => ch.DisplayOrder))
        {
            childrenDtos.Add(MapCriterionRecursive(child, childLookup, responseMap, allCriteria, level + 1));
        }

        return dto;
    }
}
