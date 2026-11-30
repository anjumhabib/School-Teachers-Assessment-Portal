using EduScope.Application.Services;
using EduScope.Domain.Entities.Templates;
using EduScope.Domain.Enums;
using Xunit;

namespace EduScope.UnitTests;

public class Phase5RecurrenceAndScoringUnitTests
{
    private readonly TaskRecurrenceService _recurrenceService = new();
    private readonly AssessmentScoreCalculator _calculator = new();

    #region Recurrence Engine Unit Tests

    [Fact]
    public void IsWorkingDay_ReturnsFalse_ForSaturdayAndSunday()
    {
        var saturday = new DateTime(2026, 11, 21);
        var sunday = new DateTime(2026, 11, 22);
        var monday = new DateTime(2026, 11, 23);

        Assert.False(_recurrenceService.IsWorkingDay(saturday));
        Assert.False(_recurrenceService.IsWorkingDay(sunday));
        Assert.True(_recurrenceService.IsWorkingDay(monday));
    }

    [Fact]
    public void IsWorkingDay_ReturnsFalse_ForConfiguredHolidays()
    {
        var monday = new DateTime(2026, 11, 23);
        var holidays = new HashSet<DateTime> { monday };

        Assert.False(_recurrenceService.IsWorkingDay(monday, holidays));
    }

    [Fact]
    public void GetNextWorkingDay_FromFriday_ReturnsMonday()
    {
        var friday = new DateTime(2026, 11, 20);
        var next = _recurrenceService.GetNextWorkingDay(friday);

        Assert.Equal(DayOfWeek.Monday, next.DayOfWeek);
        Assert.Equal(new DateTime(2026, 11, 23), next);
    }

    [Fact]
    public void CalculateNextOccurrenceDate_Daily_ReturnsNextWorkingDay()
    {
        // Friday Nov 20 -> next daily working day occurrence is Monday Nov 23
        var friday = new DateTime(2026, 11, 20);
        var next = _recurrenceService.CalculateNextOccurrenceDate(friday, RecurrenceFrequency.Daily);

        Assert.Equal(new DateTime(2026, 11, 23), next);
        Assert.Equal(DayOfWeek.Monday, next.DayOfWeek);
    }

    [Fact]
    public void CalculateNextOccurrenceDate_Weekly_ReturnsNextTargetDayOfWeek()
    {
        // Monday Nov 16 -> next Tuesday is Nov 17
        var monday = new DateTime(2026, 11, 16);
        var ruleJson = "{\"DayOfWeek\": 2, \"IntervalWeeks\": 1}"; // DayOfWeek.Tuesday = 2

        var next = _recurrenceService.CalculateNextOccurrenceDate(monday, RecurrenceFrequency.Weekly, ruleJson);

        Assert.Equal(DayOfWeek.Tuesday, next.DayOfWeek);
        Assert.Equal(new DateTime(2026, 11, 17), next);
    }

    [Fact]
    public void CalculateNextOccurrenceDate_Monthly_AdvancesMonthAndAdjustsForWeekend()
    {
        var oct15 = new DateTime(2026, 10, 15);
        var ruleJson = "{\"DayOfMonth\": 15}";

        var next = _recurrenceService.CalculateNextOccurrenceDate(oct15, RecurrenceFrequency.Monthly, ruleJson);

        // November 2026: Nov 15 is a Sunday, so it should adjust to a working day (e.g. Friday Nov 13 or Monday Nov 16)
        Assert.NotEqual(DayOfWeek.Saturday, next.DayOfWeek);
        Assert.NotEqual(DayOfWeek.Sunday, next.DayOfWeek);
        Assert.Equal(11, next.Month);
    }

    [Fact]
    public void CalculateDueDate_OffsetsByWorkingDays()
    {
        // Scheduled on Thursday Nov 19 with 2 due days offset -> Friday Nov 20 (1), Monday Nov 23 (2)
        var thursday = new DateTime(2026, 11, 19);
        var dueDate = _recurrenceService.CalculateDueDate(thursday, 2);

        Assert.True(dueDate > thursday);
        Assert.NotEqual(DayOfWeek.Saturday, dueDate.DayOfWeek);
        Assert.NotEqual(DayOfWeek.Sunday, dueDate.DayOfWeek);
        Assert.Equal(new DateTime(2026, 11, 23), dueDate);
    }

    [Fact]
    public void IdempotencyKey_IsDeterministic_AndFollowsStandardFormat()
    {
        var planId = Guid.Parse("11111111-2222-3333-4444-555555555555");
        var targetId = Guid.Parse("99999999-8888-7777-6666-555555555555");
        var targetType = AssessmentTargetType.Teacher;
        var date = new DateTime(2026, 11, 19);

        var key1 = _recurrenceService.GenerateIdempotencyKey(planId, targetType, targetId, date);
        var key2 = _recurrenceService.GenerateIdempotencyKey(planId, targetType, targetId, date);

        Assert.Equal(key1, key2);
        Assert.Equal("11111111-2222-3333-4444-555555555555_Teacher_99999999-8888-7777-6666-555555555555_20261119", key1);
    }

    [Fact]
    public void CalculateNextOccurrenceDate_OneTime_ReturnsExactBaseDateWithoutAdvancing()
    {
        var targetDate = new DateTime(2026, 11, 25);
        var nextDate = _recurrenceService.CalculateNextOccurrenceDate(targetDate, RecurrenceFrequency.OneTime);

        Assert.Equal(targetDate.Date, nextDate.Date);
    }

    [Fact]
    public void CalculateNextOccurrenceDate_OneTime_PreservesFutureScheduledDates()
    {
        var futureDate = new DateTime(2026, 12, 10);
        var nextDate = _recurrenceService.CalculateNextOccurrenceDate(futureDate, RecurrenceFrequency.OneTime);

        Assert.Equal(futureDate.Date, nextDate.Date);
    }

    #endregion

    #region Scoring Safety & Precision Unit Tests

    [Fact]
    public void ScoringSafety_NumericMarks_ZeroScorePreserved_NotDroppedOrTreatedAsNull()
    {
        // Regression test: Verifies that a score of 0 / 10 marks calculates to 0.00%
        // and is NOT dropped, ignored, or treated as missing
        var criterion = new TemplateCriterion
        {
            Id = Guid.NewGuid(),
            Code = "C_NUM",
            Title = "Math Formula Accuracy",
            ResponseType = CriterionResponseType.NumericMarks,
            ScoringMode = CriterionScoringMode.Direct,
            MaxScore = 10,
            Weight = 1,
            IsRequired = true
        };

        var response = new CriterionResponseEvaluation
        {
            CriterionId = criterion.Id,
            NumericScore = 0m // 0 marks scored
        };

        var result = _calculator.Calculate(new[] { criterion }, new[] { response });

        Assert.NotNull(result.NormalizedPercentage);
        Assert.Equal(0.00m, result.NormalizedPercentage.Value);
        Assert.True(result.HasApplicableCriteria);
        Assert.True(result.CriterionScores.ContainsKey(criterion.Id));
        Assert.Equal(0.00m, result.CriterionScores[criterion.Id]);
    }

    [Fact]
    public void ScoringSafety_NumericMarks_TwoOutOfTen_CalculatesTwentyPercent()
    {
        var criterion = new TemplateCriterion
        {
            Id = Guid.NewGuid(),
            Code = "C_NUM",
            Title = "Lab Experiment Protocol",
            ResponseType = CriterionResponseType.NumericMarks,
            ScoringMode = CriterionScoringMode.Direct,
            MaxScore = 10,
            Weight = 2
        };

        var response = new CriterionResponseEvaluation
        {
            CriterionId = criterion.Id,
            NumericScore = 2m // 2 / 10 = 20%
        };

        var result = _calculator.Calculate(new[] { criterion }, new[] { response });

        Assert.NotNull(result.NormalizedPercentage);
        Assert.Equal(20.00m, result.NormalizedPercentage.Value);
    }

    [Fact]
    public void ScoringSafety_NumericMarks_EightOutOfTen_CalculatesEightyPercent()
    {
        var criterion = new TemplateCriterion
        {
            Id = Guid.NewGuid(),
            Code = "C_NUM",
            Title = "Homework Completion",
            ResponseType = CriterionResponseType.NumericMarks,
            ScoringMode = CriterionScoringMode.Direct,
            MaxScore = 10,
            Weight = 1
        };

        var response = new CriterionResponseEvaluation
        {
            CriterionId = criterion.Id,
            NumericScore = 8m // 8 / 10 = 80%
        };

        var result = _calculator.Calculate(new[] { criterion }, new[] { response });

        Assert.NotNull(result.NormalizedPercentage);
        Assert.Equal(80.00m, result.NormalizedPercentage.Value);
    }

    [Fact]
    public void ScoringSafety_YesNo_BinaryScoresCalculateCorrectly()
    {
        var criterion = new TemplateCriterion
        {
            Id = Guid.NewGuid(),
            Code = "C_YN",
            Title = "Lesson Plan Signed",
            ResponseType = CriterionResponseType.YesNo,
            ScoringMode = CriterionScoringMode.Direct,
            MaxScore = 1,
            Weight = 1
        };

        // Case 1: Yes -> 1.0 = 100%
        var respYes = new CriterionResponseEvaluation { CriterionId = criterion.Id, NumericScore = 1m };
        var resYes = _calculator.Calculate(new[] { criterion }, new[] { respYes });
        Assert.Equal(100.00m, resYes.NormalizedPercentage);

        // Case 2: No -> 0.0 = 0%
        var respNo = new CriterionResponseEvaluation { CriterionId = criterion.Id, NumericScore = 0m };
        var resNo = _calculator.Calculate(new[] { criterion }, new[] { respNo });
        Assert.Equal(0.00m, resNo.NormalizedPercentage);
    }

    [Fact]
    public void ScoringSafety_NotApplicableCriterion_RedistributesWeightToOtherCriteria()
    {
        var c1 = new TemplateCriterion
        {
            Id = Guid.NewGuid(),
            Code = "C1",
            Title = "Smart Board Utilization",
            ResponseType = CriterionResponseType.Rating1To5,
            ScoringMode = CriterionScoringMode.Direct,
            MaxScore = 5,
            Weight = 5
        };

        var c2 = new TemplateCriterion
        {
            Id = Guid.NewGuid(),
            Code = "C2",
            Title = "Student Engagement",
            ResponseType = CriterionResponseType.Rating1To5,
            ScoringMode = CriterionScoringMode.Direct,
            MaxScore = 5,
            Weight = 5
        };

        // C1 is marked N/A, C2 has rating 4/5 (80%)
        var responses = new[]
        {
            new CriterionResponseEvaluation { CriterionId = c1.Id, IsNotApplicable = true, NotApplicableReason = "No smart board in room" },
            new CriterionResponseEvaluation { CriterionId = c2.Id, NumericScore = 4m }
        };

        var result = _calculator.Calculate(new[] { c1, c2 }, responses);

        // Since C1 is excluded, C2's 80% becomes 100% of the active weight (overall 80%)
        Assert.NotNull(result.NormalizedPercentage);
        Assert.Equal(80.00m, result.NormalizedPercentage.Value);
    }

    [Fact]
    public void ScoringSafety_DerivedCategory_AggregatesChildWeightsProperly()
    {
        var parentCat = new TemplateCriterion
        {
            Id = Guid.NewGuid(),
            Code = "CAT_1",
            Title = "Teaching Delivery",
            ResponseType = CriterionResponseType.RemarksOnly,
            ScoringMode = CriterionScoringMode.Derived,
            Weight = 1
        };

        var child1 = new TemplateCriterion
        {
            Id = Guid.NewGuid(),
            ParentId = parentCat.Id,
            Code = "C1_1",
            Title = "Clear Instructions",
            ResponseType = CriterionResponseType.Rating1To5,
            ScoringMode = CriterionScoringMode.Direct,
            MaxScore = 5,
            Weight = 1
        };

        var child2 = new TemplateCriterion
        {
            Id = Guid.NewGuid(),
            ParentId = parentCat.Id,
            Code = "C1_2",
            Title = "Time Management",
            ResponseType = CriterionResponseType.Rating1To5,
            ScoringMode = CriterionScoringMode.Direct,
            MaxScore = 5,
            Weight = 1
        };

        // Child 1 = 5/5 (100%), Child 2 = 3/5 (60%) -> Average = 80%
        var responses = new[]
        {
            new CriterionResponseEvaluation { CriterionId = child1.Id, NumericScore = 5m },
            new CriterionResponseEvaluation { CriterionId = child2.Id, NumericScore = 3m }
        };

        var result = _calculator.Calculate(new[] { parentCat, child1, child2 }, responses);

        Assert.NotNull(result.NormalizedPercentage);
        Assert.Equal(80.00m, result.NormalizedPercentage.Value);
    }

    #endregion
}
