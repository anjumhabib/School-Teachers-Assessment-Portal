using EduScope.Application.Services;
using EduScope.Domain.Entities.Templates;
using EduScope.Domain.Enums;
using Xunit;

namespace EduScope.UnitTests;

public class Phase4ScoringUnitTests
{
    private readonly AssessmentScoreCalculator _calculator = new();
    private readonly TemplateHierarchyValidator _validator = new();

    [Fact]
    public void Calculate_DirectRating_CalculatesNormalizedPercentage()
    {
        // Rating 1-5, score = 4
        var criterion = new TemplateCriterion
        {
            Id = Guid.NewGuid(),
            Code = "C1",
            Title = "Classroom Management",
            ResponseType = CriterionResponseType.Rating1To5,
            ScoringMode = CriterionScoringMode.Direct,
            MaxScore = 5,
            Weight = 10
        };

        var response = new CriterionResponseEvaluation
        {
            CriterionId = criterion.Id,
            NumericScore = 4
        };

        var result = _calculator.Calculate(new[] { criterion }, new[] { response });

        // 4 / 5 = 80.00%
        Assert.NotNull(result.NormalizedPercentage);
        Assert.Equal(80.00m, result.NormalizedPercentage.Value);
        Assert.True(result.HasApplicableCriteria);
        Assert.Equal(4m, result.CriterionScores[criterion.Id]);
    }

    [Fact]
    public void Calculate_DirectYesNo_Calculates100Or0()
    {
        var criterion = new TemplateCriterion
        {
            Id = Guid.NewGuid(),
            Code = "C2",
            Title = "Lesson Plan Available",
            ResponseType = CriterionResponseType.YesNo,
            ScoringMode = CriterionScoringMode.Direct,
            MaxScore = 1,
            Weight = 5
        };

        // Case 1: Yes
        var respYes = new CriterionResponseEvaluation
        {
            CriterionId = criterion.Id,
            StringValue = "Yes"
        };
        var resYes = _calculator.Calculate(new[] { criterion }, new[] { respYes });
        Assert.Equal(100.00m, resYes.NormalizedPercentage);

        // Case 2: No
        var respNo = new CriterionResponseEvaluation
        {
            CriterionId = criterion.Id,
            StringValue = "No"
        };
        var resNo = _calculator.Calculate(new[] { criterion }, new[] { respNo });
        Assert.Equal(0.00m, resNo.NormalizedPercentage);
    }

    [Fact]
    public void Calculate_DirectNumericMarks_CalculatesNormalizedPercentage()
    {
        var criterion = new TemplateCriterion
        {
            Id = Guid.NewGuid(),
            Code = "C3",
            Title = "Assessment Quiz Marks",
            ResponseType = CriterionResponseType.NumericMarks,
            ScoringMode = CriterionScoringMode.Direct,
            MaxScore = 20,
            Weight = 15
        };

        var response = new CriterionResponseEvaluation
        {
            CriterionId = criterion.Id,
            NumericScore = 15
        };

        var result = _calculator.Calculate(new[] { criterion }, new[] { response });

        // 15 / 20 = 75.00%
        Assert.Equal(75.00m, result.NormalizedPercentage);
    }

    [Fact]
    public void Calculate_MarkedAsNA_ExcludesFromScoring()
    {
        var criterion = new TemplateCriterion
        {
            Id = Guid.NewGuid(),
            Code = "C4",
            Title = "Lab Equipment Usage",
            ResponseType = CriterionResponseType.Rating1To5,
            ScoringMode = CriterionScoringMode.Direct,
            MaxScore = 5,
            Weight = 10,
            AllowNotApplicable = true
        };

        var response = new CriterionResponseEvaluation
        {
            CriterionId = criterion.Id,
            NumericScore = 5,
            IsNotApplicable = true,
            NotApplicableReason = "Theory class, no lab required"
        };

        var result = _calculator.Calculate(new[] { criterion }, new[] { response });

        Assert.False(result.HasApplicableCriteria);
        Assert.Null(result.NormalizedPercentage);
        Assert.Null(result.CriterionScores[criterion.Id]);
    }

    [Fact]
    public void Calculate_DerivedScoring_CalculatesWeightedAverageOfChildren()
    {
        // Root group (Derived, weight = 100)
        // Child 1: weight 40, score 4/5 = 80%
        // Child 2: weight 60, score 4.5/5 = 90%
        // Expected: (40*80 + 60*90) / (40 + 60) = (3200 + 5400) / 100 = 86.00%

        var rootId = Guid.NewGuid();
        var c1Id = Guid.NewGuid();
        var c2Id = Guid.NewGuid();

        var criteria = new List<TemplateCriterion>
        {
            new() { Id = rootId, Code = "CAT1", Title = "Pedagogy", ScoringMode = CriterionScoringMode.Derived, Weight = 100 },
            new() { Id = c1Id, ParentId = rootId, Code = "C1.1", Title = "Engagement", ResponseType = CriterionResponseType.Rating1To5, ScoringMode = CriterionScoringMode.Direct, MaxScore = 5, Weight = 40 },
            new() { Id = c2Id, ParentId = rootId, Code = "C1.2", Title = "Clarity", ResponseType = CriterionResponseType.Rating1To5, ScoringMode = CriterionScoringMode.Direct, MaxScore = 5, Weight = 60 }
        };

        var responses = new List<CriterionResponseEvaluation>
        {
            new() { CriterionId = c1Id, NumericScore = 4 },
            new() { CriterionId = c2Id, NumericScore = 4.5m }
        };

        var result = _calculator.Calculate(criteria, responses);

        Assert.Equal(86.00m, result.NormalizedPercentage);
        Assert.True(result.HasApplicableCriteria);
    }

    [Fact]
    public void Calculate_HybridScoring_CombinesDirectAndChildScoresWithoutDoubleCounting()
    {
        // Parent: Hybrid, Weight = 50, Direct score = 4/5 (80%)
        // Child 1: Direct, Weight = 50, Score = 5/5 (100%)
        // Expected: (50 * 80 + 50 * 100) / (50 + 50) = (4000 + 5000) / 100 = 90.00%

        var parentId = Guid.NewGuid();
        var childId = Guid.NewGuid();

        var criteria = new List<TemplateCriterion>
        {
            new()
            {
                Id = parentId,
                Code = "HYB1",
                Title = "Hybrid Section",
                ResponseType = CriterionResponseType.Rating1To5,
                ScoringMode = CriterionScoringMode.Hybrid,
                MaxScore = 5,
                Weight = 50
            },
            new()
            {
                Id = childId,
                ParentId = parentId,
                Code = "HYB1.1",
                Title = "Sub Item",
                ResponseType = CriterionResponseType.Rating1To5,
                ScoringMode = CriterionScoringMode.Direct,
                MaxScore = 5,
                Weight = 50
            }
        };

        var responses = new List<CriterionResponseEvaluation>
        {
            new() { CriterionId = parentId, NumericScore = 4 },
            new() { CriterionId = childId, NumericScore = 5 }
        };

        var result = _calculator.Calculate(criteria, responses);

        Assert.Equal(90.00m, result.NormalizedPercentage);
    }

    [Fact]
    public void Calculate_WithNAChild_ExcludesNAFromDenominator()
    {
        // Child 1: Weight 50, Score = 4/5 (80%)
        // Child 2: Weight 50, Marked N/A
        // Expected: Evaluated weight = 50, Overall score = 80.00% (not 40%)

        var c1Id = Guid.NewGuid();
        var c2Id = Guid.NewGuid();

        var criteria = new List<TemplateCriterion>
        {
            new() { Id = c1Id, Code = "C1", Title = "Item 1", ResponseType = CriterionResponseType.Rating1To5, ScoringMode = CriterionScoringMode.Direct, MaxScore = 5, Weight = 50 },
            new() { Id = c2Id, Code = "C2", Title = "Item 2", ResponseType = CriterionResponseType.Rating1To5, ScoringMode = CriterionScoringMode.Direct, MaxScore = 5, Weight = 50, AllowNotApplicable = true }
        };

        var responses = new List<CriterionResponseEvaluation>
        {
            new() { CriterionId = c1Id, NumericScore = 4 },
            new() { CriterionId = c2Id, NumericScore = 5, IsNotApplicable = true, NotApplicableReason = "N/A reason" }
        };

        var result = _calculator.Calculate(criteria, responses);

        Assert.Equal(80.00m, result.NormalizedPercentage);
    }

    [Fact]
    public void Calculate_AllChildrenNA_ReturnsNullUnscored()
    {
        var c1Id = Guid.NewGuid();

        var criteria = new List<TemplateCriterion>
        {
            new() { Id = c1Id, Code = "C1", Title = "Item 1", ResponseType = CriterionResponseType.Rating1To5, ScoringMode = CriterionScoringMode.Direct, MaxScore = 5, Weight = 50, AllowNotApplicable = true }
        };

        var responses = new List<CriterionResponseEvaluation>
        {
            new() { CriterionId = c1Id, IsNotApplicable = true, NotApplicableReason = "N/A reason" }
        };

        var result = _calculator.Calculate(criteria, responses);

        Assert.Null(result.NormalizedPercentage);
        Assert.False(result.HasApplicableCriteria);
    }

    // -------------------------------------------------------------
    // Hierarchy Validator Tests
    // -------------------------------------------------------------

    [Fact]
    public void HierarchyValidator_SelfParent_ReturnsFalseWithError()
    {
        var id = Guid.NewGuid();
        var criteria = new List<TemplateCriterion>
        {
            new() { Id = id, Code = "C1", Title = "Self cycle" }
        };

        var isValid = _validator.ValidateCanSetParent(criteria, id, id, out var error);

        Assert.False(isValid);
        Assert.NotNull(error);
        Assert.Contains("cannot be its own parent", error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void HierarchyValidator_DirectCycle_ReturnsFalseWithError()
    {
        // A is parent of B. Trying to set A's parent as B causes A -> B -> A cycle.
        var aId = Guid.NewGuid();
        var bId = Guid.NewGuid();

        var criteria = new List<TemplateCriterion>
        {
            new() { Id = aId, Code = "A", Title = "Criterion A" },
            new() { Id = bId, ParentId = aId, Code = "B", Title = "Criterion B" }
        };

        var isValid = _validator.ValidateCanSetParent(criteria, aId, bId, out var error);

        Assert.False(isValid);
        Assert.NotNull(error);
        Assert.Contains("descendant", error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void HierarchyValidator_DeepIndirectCycle_ReturnsFalseWithError()
    {
        // A -> B -> C. Setting A's parent to C causes cycle A -> B -> C -> A.
        var aId = Guid.NewGuid();
        var bId = Guid.NewGuid();
        var cId = Guid.NewGuid();

        var criteria = new List<TemplateCriterion>
        {
            new() { Id = aId, Code = "A", Title = "Criterion A" },
            new() { Id = bId, ParentId = aId, Code = "B", Title = "Criterion B" },
            new() { Id = cId, ParentId = bId, Code = "C", Title = "Criterion C" }
        };

        var isValid = _validator.ValidateCanSetParent(criteria, aId, cId, out var error);

        Assert.False(isValid);
        Assert.NotNull(error);
        Assert.Contains("descendant", error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void HierarchyValidator_ValidParentChange_ReturnsTrue()
    {
        // Root1, Root2, Child1 (under Root1). Moving Child1 under Root2 is valid.
        var r1Id = Guid.NewGuid();
        var r2Id = Guid.NewGuid();
        var c1Id = Guid.NewGuid();

        var criteria = new List<TemplateCriterion>
        {
            new() { Id = r1Id, Code = "R1", Title = "Root 1" },
            new() { Id = r2Id, Code = "R2", Title = "Root 2" },
            new() { Id = c1Id, ParentId = r1Id, Code = "C1", Title = "Child 1" }
        };

        var isValid = _validator.ValidateCanSetParent(criteria, c1Id, r2Id, out var error);

        Assert.True(isValid);
        Assert.Null(error);
    }

    [Fact]
    public void HierarchyValidator_TreeIntegrity_RejectsNegativeWeightOrScore()
    {
        var criteria = new List<TemplateCriterion>
        {
            new() { Id = Guid.NewGuid(), Code = "C1", Title = "Bad Weight", Weight = -5, MaxScore = 10, ScoringMode = CriterionScoringMode.Direct }
        };

        var isValid = _validator.ValidateTreeIntegrity(criteria, out var errors);

        Assert.False(isValid);
        Assert.Contains(errors, e => e.Contains("negative weight"));
    }
}
