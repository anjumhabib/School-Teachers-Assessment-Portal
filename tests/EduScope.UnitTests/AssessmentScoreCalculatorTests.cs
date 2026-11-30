using EduScope.Application.Services;
using EduScope.Domain.Entities.Assessments;
using EduScope.Domain.Entities.Templates;
using EduScope.Domain.Enums;
using Xunit;

namespace EduScope.UnitTests;

public class AssessmentScoreCalculatorTests
{
    private readonly AssessmentScoreCalculator _calculator = new();

    [Fact]
    public void Calculate_DirectScoring_ComputesAccuratePercentage()
    {
        // Arrange: 2 direct criteria, each max 5, weights 1 and 2
        var c1 = new TemplateCriterion { Id = Guid.NewGuid(), Code = "C1", ScoringMode = CriterionScoringMode.Direct, MaxScore = 5, Weight = 1 };
        var c2 = new TemplateCriterion { Id = Guid.NewGuid(), Code = "C2", ScoringMode = CriterionScoringMode.Direct, MaxScore = 5, Weight = 2 };
        var criteria = new List<TemplateCriterion> { c1, c2 };

        // Earned: C1 = 4, C2 = 5
        // Total earned weighted: (4*1) + (5*2) = 4 + 10 = 14
        // Total possible weighted: (5*1) + (5*2) = 5 + 10 = 15
        // Normalized % = (14 / 15) * 100 = 93.33%
        var responses = new List<AssessmentResponse>
        {
            new() { CriterionId = c1.Id, NumericScore = 4 },
            new() { CriterionId = c2.Id, NumericScore = 5 }
        };

        // Act
        var result = _calculator.Calculate(criteria, responses);

        // Assert
        Assert.Equal(14m, result.RawScoreEarned);
        Assert.Equal(15m, result.MaxScorePossible);
        Assert.Equal(93.33m, result.NormalizedPercentage);
    }

    [Fact]
    public void Calculate_WithNotApplicableCriterion_ExcludesFromDenominator()
    {
        // Arrange: C1 max 5 (weight 1), C2 max 5 (weight 1, N/A)
        var c1 = new TemplateCriterion { Id = Guid.NewGuid(), Code = "C1", ScoringMode = CriterionScoringMode.Direct, MaxScore = 5, Weight = 1 };
        var c2 = new TemplateCriterion { Id = Guid.NewGuid(), Code = "C2", ScoringMode = CriterionScoringMode.Direct, MaxScore = 5, Weight = 1, AllowNotApplicable = true };
        var criteria = new List<TemplateCriterion> { c1, c2 };

        // C1 earned 4. C2 is N/A.
        // Denominator should only be C1 max (5), NOT 10!
        // Normalized % = (4 / 5) * 100 = 80.00%
        var responses = new List<AssessmentResponse>
        {
            new() { CriterionId = c1.Id, NumericScore = 4 },
            new() { CriterionId = c2.Id, IsNotApplicable = true, NotApplicableReason = "Student absent for activity" }
        };

        // Act
        var result = _calculator.Calculate(criteria, responses);

        // Assert
        Assert.Equal(4m, result.RawScoreEarned);
        Assert.Equal(5m, result.MaxScorePossible);
        Assert.Equal(80.00m, result.NormalizedPercentage);
    }

    [Fact]
    public void Calculate_DerivedCriteriaTree_AggregatesChildrenCorrectly()
    {
        // Arrange: Parent group (Derived, weight 1) with 2 children (Direct, max 5, weight 1 and 2)
        var parent = new TemplateCriterion { Id = Guid.NewGuid(), Code = "P1", ScoringMode = CriterionScoringMode.Derived, Weight = 1 };
        var child1 = new TemplateCriterion { Id = Guid.NewGuid(), ParentId = parent.Id, Code = "CH1", ScoringMode = CriterionScoringMode.Direct, MaxScore = 5, Weight = 1 };
        var child2 = new TemplateCriterion { Id = Guid.NewGuid(), ParentId = parent.Id, Code = "CH2", ScoringMode = CriterionScoringMode.Direct, MaxScore = 5, Weight = 2 };
        var criteria = new List<TemplateCriterion> { parent, child1, child2 };

        // Child 1 earned 5/5, Child 2 earned 2/5
        // Child weighted earned: (5*1) + (2*2) = 9
        // Child weighted possible: (5*1) + (5*2) = 15
        // % = (9/15)*100 = 60.00%
        var responses = new List<AssessmentResponse>
        {
            new() { CriterionId = child1.Id, NumericScore = 5 },
            new() { CriterionId = child2.Id, NumericScore = 2 }
        };

        // Act
        var result = _calculator.Calculate(criteria, responses);

        // Assert
        Assert.Equal(9m, result.RawScoreEarned);
        Assert.Equal(15m, result.MaxScorePossible);
        Assert.Equal(60.00m, result.NormalizedPercentage);
    }
}
