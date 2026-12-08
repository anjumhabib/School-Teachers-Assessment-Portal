using EduScope.Application.Common.Helpers;
using EduScope.Domain.Enums;
using Xunit;

namespace EduScope.UnitTests;

public class Phase71ReportingUnitTests
{
    [Fact]
    public void ComputeCompletionRate_HandlesZeroDenominator_AndRoundsAccurately()
    {
        Assert.Null(ReportingMetricsCalculator.ComputeCompletionRate(0, 0));
        Assert.Null(ReportingMetricsCalculator.ComputeCompletionRate(2, 0));
        Assert.Equal(0.0m, ReportingMetricsCalculator.ComputeCompletionRate(0, 5));
        Assert.Equal(100.0m, ReportingMetricsCalculator.ComputeCompletionRate(5, 5));
        Assert.Equal(66.7m, ReportingMetricsCalculator.ComputeCompletionRate(2, 3));
    }

    [Fact]
    public void ComputeWeightedAverageScore_PreservesNumericZero_AndAvoidsAverageOfAverages()
    {
        Assert.Null(ReportingMetricsCalculator.ComputeWeightedAverageScore(0m, 0));

        // Numeric zero score is valid (0.00%), not missing
        Assert.Equal(0.00m, ReportingMetricsCalculator.ComputeWeightedAverageScore(0m, 1));

        // School A: 1 assessment @ 100% (sum=100, cnt=1)
        // School B: 3 assessments @ 60% (sum=180, cnt=3)
        // Weighted overall = 280 / 4 = 70.00% (NOT simple mean (100+60)/2 = 80%)
        var weighted = ReportingMetricsCalculator.ComputeWeightedAverageScore(100m + 180m, 1 + 3);
        Assert.Equal(70.00m, weighted);
    }

    [Fact]
    public void ValidateDateRange_RejectsInvertedAndExcessiveRanges()
    {
        ReportingMetricsCalculator.ValidateDateRange(new DateTime(2026, 12, 1), new DateTime(2026, 12, 1));
        ReportingMetricsCalculator.ValidateDateRange(new DateTime(2026, 12, 1), new DateTime(2026, 12, 31));
        ReportingMetricsCalculator.ValidateDateRange(null, new DateTime(2026, 12, 31));

        var ex = Assert.Throws<InvalidOperationException>(() =>
            ReportingMetricsCalculator.ValidateDateRange(new DateTime(2026, 12, 10), new DateTime(2026, 12, 1)));
        Assert.Contains("From Date", ex.Message);

        Assert.Throws<InvalidOperationException>(() =>
            ReportingMetricsCalculator.ValidateDateRange(new DateTime(2020, 1, 1), new DateTime(2027, 1, 1)));
    }

    [Fact]
    public void ResolveInclusiveUtcRange_ConvertsSchoolLocalDatesToExactUtcBoundaries()
    {
        // Pakistan Standard Time (UTC+5): Dec 1 00:00 PKT = Nov 30 19:00 UTC; Dec 8 24:00 PKT = Dec 8 19:00 UTC
        var (startUtc, endUtcExcl) = ReportingMetricsCalculator.ResolveInclusiveUtcRange(
            new DateTime(2026, 12, 1),
            new DateTime(2026, 12, 8),
            "Pakistan Standard Time");

        Assert.Equal(new DateTime(2026, 11, 30, 19, 0, 0, DateTimeKind.Utc), startUtc);
        Assert.Equal(new DateTime(2026, 12, 8, 19, 0, 0, DateTimeKind.Utc), endUtcExcl);
    }

    [Fact]
    public void IsAssessmentOverdue_RespectsStatusesAndSchoolLocalBoundary()
    {
        var today = new DateTime(2026, 12, 8);
        var yesterday = new DateTime(2026, 12, 7);

        Assert.True(ReportingMetricsCalculator.IsAssessmentOverdue(
            AssessmentStatus.Draft, TaskOccurrenceStatus.Scheduled, yesterday, today));
        Assert.True(ReportingMetricsCalculator.IsAssessmentOverdue(
            AssessmentStatus.Returned, TaskOccurrenceStatus.Returned, yesterday, today));

        // Due today is NOT overdue
        Assert.False(ReportingMetricsCalculator.IsAssessmentOverdue(
            AssessmentStatus.Draft, TaskOccurrenceStatus.Scheduled, today, today));

        // Submitted, UnderReview, Approved, and Cancelled are NOT overdue
        Assert.False(ReportingMetricsCalculator.IsAssessmentOverdue(
            AssessmentStatus.Submitted, TaskOccurrenceStatus.Submitted, yesterday, today));
        Assert.False(ReportingMetricsCalculator.IsAssessmentOverdue(
            AssessmentStatus.UnderReview, TaskOccurrenceStatus.UnderReview, yesterday, today));
        Assert.False(ReportingMetricsCalculator.IsAssessmentOverdue(
            AssessmentStatus.Approved, TaskOccurrenceStatus.Approved, yesterday, today));
        Assert.False(ReportingMetricsCalculator.IsAssessmentOverdue(
            AssessmentStatus.Draft, TaskOccurrenceStatus.Cancelled, yesterday, today));
    }

    [Fact]
    public void IsCorrectiveActionOverdue_ExcludesClosedResolvedCancelled()
    {
        var today = new DateTime(2026, 12, 8);
        var yesterday = new DateTime(2026, 12, 7);

        Assert.True(ReportingMetricsCalculator.IsCorrectiveActionOverdue(ActionStatus.Open, yesterday, today));
        Assert.True(ReportingMetricsCalculator.IsCorrectiveActionOverdue(ActionStatus.InProgress, yesterday, today));
        Assert.True(ReportingMetricsCalculator.IsCorrectiveActionOverdue(ActionStatus.UnderReview, yesterday, today));
        Assert.True(ReportingMetricsCalculator.IsCorrectiveActionOverdue(ActionStatus.ReturnedForWork, yesterday, today));

        Assert.False(ReportingMetricsCalculator.IsCorrectiveActionOverdue(ActionStatus.Open, today, today));
        Assert.False(ReportingMetricsCalculator.IsCorrectiveActionOverdue(ActionStatus.Closed, yesterday, today));
        Assert.False(ReportingMetricsCalculator.IsCorrectiveActionOverdue(ActionStatus.Resolved, yesterday, today));
        Assert.False(ReportingMetricsCalculator.IsCorrectiveActionOverdue(ActionStatus.Cancelled, yesterday, today));
    }
}
