using EduScope.Domain.Entities.Templates;
using EduScope.Domain.Enums;

namespace EduScope.Application.Services;

public class TemplateHierarchyValidator
{
    public bool ValidateNoCycles(IReadOnlyList<TemplateCriterion> criteria, out string? cycleError)
    {
        cycleError = null;
        var map = criteria.ToDictionary(c => c.Id);

        foreach (var item in criteria)
        {
            var visited = new HashSet<Guid>();
            var current = item;

            while (current.ParentId.HasValue)
            {
                if (current.ParentId.Value == item.Id || visited.Contains(current.ParentId.Value))
                {
                    cycleError = $"Circular dependency detected at criterion '{item.Title}' (Code: {item.Code}).";
                    return false;
                }

                visited.Add(current.Id);
                if (!map.TryGetValue(current.ParentId.Value, out var parent))
                {
                    break;
                }
                current = parent;
            }
        }

        return true;
    }

    public bool ValidateCanSetParent(IReadOnlyList<TemplateCriterion> allCriteria, Guid criterionId, Guid? newParentId, out string? error)
    {
        error = null;
        if (!newParentId.HasValue)
        {
            return true; // Moving to root is always cycle-safe
        }

        if (criterionId == newParentId.Value)
        {
            error = "A criterion cannot be its own parent.";
            return false;
        }

        var map = allCriteria.ToDictionary(c => c.Id);
        if (!map.ContainsKey(newParentId.Value))
        {
            error = "The specified parent criterion does not exist in this template version.";
            return false;
        }

        // Check if newParent is a descendant of criterionId
        var descendants = GetDescendantIds(allCriteria, criterionId);
        if (descendants.Contains(newParentId.Value))
        {
            error = "Cannot move a criterion into one of its own descendants (would create a cycle).";
            return false;
        }

        return true;
    }

    public HashSet<Guid> GetDescendantIds(IReadOnlyList<TemplateCriterion> allCriteria, Guid rootCriterionId)
    {
        var descendants = new HashSet<Guid>();
        var lookup = allCriteria.Where(c => c.ParentId.HasValue)
                                .ToLookup(c => c.ParentId!.Value, c => c.Id);

        void Collect(Guid currentId)
        {
            foreach (var childId in lookup[currentId])
            {
                if (descendants.Add(childId))
                {
                    Collect(childId);
                }
            }
        }

        Collect(rootCriterionId);
        return descendants;
    }

    public bool ValidateTreeIntegrity(IReadOnlyList<TemplateCriterion> criteria, out List<string> errors)
    {
        errors = new List<string>();

        if (criteria.Count == 0)
        {
            errors.Add("Template version must contain at least one criterion before publishing.");
            return false;
        }

        if (!ValidateNoCycles(criteria, out var cycleError))
        {
            errors.Add(cycleError!);
        }

        var map = criteria.ToDictionary(c => c.Id);
        foreach (var c in criteria)
        {
            if (c.ParentId.HasValue && !map.ContainsKey(c.ParentId.Value))
            {
                errors.Add($"Criterion '{c.Title}' references non-existent parent ID '{c.ParentId.Value}'.");
            }

            if (c.ScoringMode != CriterionScoringMode.NoneGroup)
            {
                if (c.Weight < 0)
                {
                    errors.Add($"Criterion '{c.Title}' has negative weight ({c.Weight}).");
                }
                if (c.MaxScore < 0)
                {
                    errors.Add($"Criterion '{c.Title}' has negative maximum score ({c.MaxScore}).");
                }
            }
        }

        return errors.Count == 0;
    }
}
