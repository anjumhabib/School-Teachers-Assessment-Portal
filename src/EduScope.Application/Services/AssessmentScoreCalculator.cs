using EduScope.Domain.Entities.Assessments;
using EduScope.Domain.Entities.Templates;
using EduScope.Domain.Enums;

namespace EduScope.Application.Services;

public class ScoreCalculationResult
{
    public decimal RawScoreEarned { get; set; }
    public decimal MaxScorePossible { get; set; }
    public decimal? NormalizedPercentage { get; set; }
    public bool HasApplicableCriteria { get; set; }
    public IDictionary<Guid, decimal?> CriterionScores { get; set; } = new Dictionary<Guid, decimal?>();
}

public class CriterionResponseEvaluation
{
    public Guid CriterionId { get; set; }
    public decimal? NumericScore { get; set; }
    public string? StringValue { get; set; }
    public bool IsNotApplicable { get; set; }
    public string? NotApplicableReason { get; set; }
}

public class AssessmentScoreCalculator
{
    public ScoreCalculationResult Calculate(
        IReadOnlyList<TemplateCriterion> criteria,
        IReadOnlyList<AssessmentResponse> responses)
    {
        var evalResponses = responses.Select(r => new CriterionResponseEvaluation
        {
            CriterionId = r.CriterionId,
            NumericScore = r.NumericScore,
            StringValue = r.StringValue,
            IsNotApplicable = r.IsNotApplicable,
            NotApplicableReason = r.NotApplicableReason
        }).ToList();

        return Calculate(criteria, evalResponses);
    }

    public ScoreCalculationResult Calculate(
        IReadOnlyList<TemplateCriterion> criteria,
        IReadOnlyList<CriterionResponseEvaluation> responses)
    {
        var responseMap = responses.GroupBy(r => r.CriterionId).ToDictionary(g => g.Key, g => g.Last());
        var criterionScores = new Dictionary<Guid, decimal?>();

        decimal totalEarnedWeighted = 0m;
        decimal totalPossibleWeighted = 0m;
        bool anyApplicable = false;

        var rootCriteria = criteria.Where(c => c.ParentId == null).OrderBy(c => c.DisplayOrder).ToList();

        foreach (var root in rootCriteria)
        {
            var (earned, max, applicable) = EvaluateCriterion(root, criteria, responseMap, criterionScores);
            if (applicable && max > 0)
            {
                anyApplicable = true;
                totalEarnedWeighted += earned * root.Weight;
                totalPossibleWeighted += max * root.Weight;
            }
        }

        decimal? normalizedPercentage = null;
        if (anyApplicable && totalPossibleWeighted > 0)
        {
            normalizedPercentage = Math.Round((totalEarnedWeighted / totalPossibleWeighted) * 100m, 2, MidpointRounding.AwayFromZero);
        }

        return new ScoreCalculationResult
        {
            RawScoreEarned = Math.Round(totalEarnedWeighted, 2, MidpointRounding.AwayFromZero),
            MaxScorePossible = Math.Round(totalPossibleWeighted, 2, MidpointRounding.AwayFromZero),
            NormalizedPercentage = normalizedPercentage,
            HasApplicableCriteria = anyApplicable,
            CriterionScores = criterionScores
        };
    }

    private (decimal earned, decimal max, bool isApplicable) EvaluateCriterion(
        TemplateCriterion criterion,
        IReadOnlyList<TemplateCriterion> allCriteria,
        IDictionary<Guid, CriterionResponseEvaluation> responseMap,
        IDictionary<Guid, decimal?> criterionScores)
    {
        var children = allCriteria.Where(c => c.ParentId == criterion.Id).OrderBy(c => c.DisplayOrder).ToList();

        // Check if marked N/A
        if (responseMap.TryGetValue(criterion.Id, out var response) && response.IsNotApplicable)
        {
            criterionScores[criterion.Id] = null;
            return (0m, 0m, false);
        }

        switch (criterion.ScoringMode)
        {
            case CriterionScoringMode.NoneGroup:
            {
                if (children.Count == 0)
                {
                    criterionScores[criterion.Id] = null;
                    return (0m, 0m, false);
                }

                decimal childEarnedSum = 0m;
                decimal childPossibleSum = 0m;
                bool anyChildApplicable = false;

                foreach (var child in children)
                {
                    var (cEarned, cMax, cApplicable) = EvaluateCriterion(child, allCriteria, responseMap, criterionScores);
                    if (cApplicable && cMax > 0)
                    {
                        anyChildApplicable = true;
                        childEarnedSum += cEarned * child.Weight;
                        childPossibleSum += cMax * child.Weight;
                    }
                }

                if (!anyChildApplicable || childPossibleSum == 0)
                {
                    criterionScores[criterion.Id] = null;
                    return (0m, 0m, false);
                }

                decimal derivedPct = Math.Round((childEarnedSum / childPossibleSum) * 100m, 2, MidpointRounding.AwayFromZero);
                criterionScores[criterion.Id] = derivedPct;
                return (childEarnedSum, childPossibleSum, true);
            }

            case CriterionScoringMode.Direct:
            {
                decimal earned = 0m;
                bool answered = false;

                if (response != null)
                {
                    if (response.NumericScore.HasValue)
                    {
                        answered = true;
                        if (criterion.ResponseType == CriterionResponseType.YesNo)
                        {
                            bool isYes = response.NumericScore.Value > 0;
                            earned = isYes ? criterion.MaxScore : criterion.MinScore;
                        }
                        else
                        {
                            earned = Math.Clamp(response.NumericScore.Value, criterion.MinScore, criterion.MaxScore);
                        }
                    }
                    else if (criterion.ResponseType == CriterionResponseType.YesNo && !string.IsNullOrWhiteSpace(response.StringValue))
                    {
                        answered = true;
                        bool isYes = string.Equals(response.StringValue, "Yes", StringComparison.OrdinalIgnoreCase) ||
                                     string.Equals(response.StringValue, "true", StringComparison.OrdinalIgnoreCase) ||
                                     string.Equals(response.StringValue, "1", StringComparison.OrdinalIgnoreCase);
                        earned = isYes ? criterion.MaxScore : criterion.MinScore;
                    }
                }

                criterionScores[criterion.Id] = answered ? earned : null;
                return (earned, criterion.MaxScore, true);
            }

            case CriterionScoringMode.Derived:
            {
                if (children.Count == 0)
                {
                    criterionScores[criterion.Id] = null;
                    return (0m, 0m, false);
                }

                decimal childEarnedSum = 0m;
                decimal childPossibleSum = 0m;
                bool anyChildApplicable = false;

                foreach (var child in children)
                {
                    var (cEarned, cMax, cApplicable) = EvaluateCriterion(child, allCriteria, responseMap, criterionScores);
                    if (cApplicable && cMax > 0)
                    {
                        anyChildApplicable = true;
                        childEarnedSum += cEarned * child.Weight;
                        childPossibleSum += cMax * child.Weight;
                    }
                }

                if (!anyChildApplicable || childPossibleSum == 0)
                {
                    criterionScores[criterion.Id] = null;
                    return (0m, 0m, false);
                }

                decimal derivedPercentage = Math.Round((childEarnedSum / childPossibleSum) * 100m, 2, MidpointRounding.AwayFromZero);
                criterionScores[criterion.Id] = derivedPercentage;
                return (childEarnedSum, childPossibleSum, true);
            }

            case CriterionScoringMode.Hybrid:
            {
                // Direct parent part
                decimal directEarned = 0m;
                bool directAnswered = false;
                if (response != null)
                {
                    if (response.NumericScore.HasValue)
                    {
                        directAnswered = true;
                        if (criterion.ResponseType == CriterionResponseType.YesNo)
                        {
                            bool isYes = response.NumericScore.Value > 0;
                            directEarned = isYes ? criterion.MaxScore : criterion.MinScore;
                        }
                        else
                        {
                            directEarned = Math.Clamp(response.NumericScore.Value, criterion.MinScore, criterion.MaxScore);
                        }
                    }
                    else if (criterion.ResponseType == CriterionResponseType.YesNo && !string.IsNullOrWhiteSpace(response.StringValue))
                    {
                        directAnswered = true;
                        bool isYes = string.Equals(response.StringValue, "Yes", StringComparison.OrdinalIgnoreCase) ||
                                     string.Equals(response.StringValue, "true", StringComparison.OrdinalIgnoreCase) ||
                                     string.Equals(response.StringValue, "1", StringComparison.OrdinalIgnoreCase);
                        directEarned = isYes ? criterion.MaxScore : criterion.MinScore;
                    }
                }

                decimal parentWeight = criterion.Weight > 0 ? criterion.Weight : 1m;
                decimal parentPossible = criterion.MaxScore;

                // Child criteria part
                decimal childEarnedSum = 0m;
                decimal childPossibleSum = 0m;
                bool anyChildApplicable = false;

                foreach (var child in children)
                {
                    var (cEarned, cMax, cApplicable) = EvaluateCriterion(child, allCriteria, responseMap, criterionScores);
                    if (cApplicable && cMax > 0)
                    {
                        anyChildApplicable = true;
                        childEarnedSum += cEarned * child.Weight;
                        childPossibleSum += cMax * child.Weight;
                    }
                }

                // If children exist and are applicable, combine parent direct and child aggregate
                if (anyChildApplicable && childPossibleSum > 0)
                {
                    decimal directPct = parentPossible > 0 ? (directEarned / parentPossible) * 100m : 0m;
                    decimal childPct = (childEarnedSum / childPossibleSum) * 100m;

                    // Combined weighted score = (parentWeight * directEarned + childEarnedSum) / (parentWeight * parentPossible + childPossibleSum)
                    decimal totalHybridEarned = (directEarned * parentWeight) + childEarnedSum;
                    decimal totalHybridPossible = (parentPossible * parentWeight) + childPossibleSum;

                    decimal hybridScore = totalHybridPossible > 0 
                        ? Math.Round((totalHybridEarned / totalHybridPossible) * 100m, 2, MidpointRounding.AwayFromZero) 
                        : 0m;

                    criterionScores[criterion.Id] = hybridScore;
                    return (totalHybridEarned, totalHybridPossible, true);
                }
                else
                {
                    // If no children are applicable, fallback to direct parent score
                    criterionScores[criterion.Id] = directAnswered ? directEarned : null;
                    return (directEarned, parentPossible, true);
                }
            }

            default:
                criterionScores[criterion.Id] = null;
                return (0m, 0m, false);
        }
    }
}
