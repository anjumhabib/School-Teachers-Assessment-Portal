using EduScope.Application.Common.Helpers;
using EduScope.Contracts.Dashboard;
using Xunit;

namespace EduScope.UnitTests;

public class Phase73DashboardAnalyticsUnitTests
{
    [Fact]
    public void CompletionRate_And_FormatPercent_DistinguishNullFromZero()
    {
        var naRate = DashboardAnalyticsCalculator.ComputeCompletionRate(0, 0);
        Assert.Null(naRate);
        Assert.Equal("N/A", DashboardAnalyticsCalculator.FormatPercent(naRate));

        var zeroRate = DashboardAnalyticsCalculator.ComputeCompletionRate(0, 4);
        Assert.Equal(0.0m, zeroRate);
        Assert.Equal("0%", DashboardAnalyticsCalculator.FormatPercent(zeroRate));

        var partial = DashboardAnalyticsCalculator.ComputeCompletionRate(2, 3);
        Assert.Equal(66.7m, partial);
        Assert.Equal("66.7%", DashboardAnalyticsCalculator.FormatPercent(partial, 1));
    }

    [Fact]
    public void WeightedScore_PreservesZero_And_WeightsAcrossSchools()
    {
        Assert.Null(DashboardAnalyticsCalculator.ComputeWeightedScore(0m, 0));
        Assert.Equal("N/A", DashboardAnalyticsCalculator.FormatPercent(null, 2));

        var zeroScore = DashboardAnalyticsCalculator.ComputeWeightedScore(0m, 2);
        Assert.Equal(0.00m, zeroScore);
        Assert.Equal("0%", DashboardAnalyticsCalculator.FormatPercent(zeroScore, 2));

        // School A: 1 scored @ 100%, School B: 4 scored @ 50% -> weighted = 300 / 5 = 60.00% (not 75%)
        var weighted = DashboardAnalyticsCalculator.ComputeWeightedScore(100m + 200m, 1 + 4);
        Assert.Equal(60.00m, weighted);
        Assert.Equal("60%", DashboardAnalyticsCalculator.FormatPercent(weighted, 2));
    }

    [Fact]
    public void GenerateDateBuckets_Monthly_ProducesStableUniqueChronologicalBuckets_AndCapsWideRanges()
    {
        var buckets = DashboardAnalyticsCalculator.GenerateDateBuckets(
            new DateTime(2026, 9, 15),
            new DateTime(2026, 12, 10),
            "month");

        Assert.Equal(4, buckets.Count);
        Assert.Equal(new[] { "2026-09", "2026-10", "2026-11", "2026-12" }, buckets.Select(b => b.BucketKey).ToArray());
        Assert.Equal(new DateTime(2026, 9, 15), buckets[0].PeriodStart);
        Assert.Equal(new DateTime(2026, 9, 30), buckets[0].PeriodEnd);
        Assert.Equal(new DateTime(2026, 12, 1), buckets[3].PeriodStart);
        Assert.Equal(new DateTime(2026, 12, 10), buckets[3].PeriodEnd);

        // Wide 4-year range is bounded to MaxMonthlyBuckets (24)
        var wide = DashboardAnalyticsCalculator.GenerateDateBuckets(
            new DateTime(2023, 1, 1),
            new DateTime(2026, 12, 31),
            "month");
        Assert.Equal(DashboardAnalyticsCalculator.MaxMonthlyBuckets, wide.Count);
        Assert.Equal("2025-01", wide[0].BucketKey);
        Assert.Equal("2026-12", wide[^1].BucketKey);
        Assert.Equal(wide.Count, wide.Select(b => b.BucketKey).Distinct().Count());
    }

    [Fact]
    public void GenerateDateBuckets_Weekly_UsesMondayBoundaries_AndCapsWideRanges()
    {
        // Dec 1, 2026 is Tuesday; Monday of that week is Nov 30, 2026
        var buckets = DashboardAnalyticsCalculator.GenerateDateBuckets(
            new DateTime(2026, 12, 1),
            new DateTime(2026, 12, 14),
            "week");

        Assert.Equal(3, buckets.Count);
        Assert.Equal("2026-11-30", buckets[0].BucketKey);
        Assert.Equal("2026-12-07", buckets[1].BucketKey);
        Assert.Equal("2026-12-14", buckets[2].BucketKey);
        Assert.Equal(new DateTime(2026, 12, 1), buckets[0].PeriodStart);
        Assert.Equal(new DateTime(2026, 12, 6), buckets[0].PeriodEnd);

        // Wide 2-year range is bounded to MaxWeeklyBuckets (26)
        var wide = DashboardAnalyticsCalculator.GenerateDateBuckets(
            new DateTime(2025, 1, 1),
            new DateTime(2026, 12, 31),
            "week");
        Assert.Equal(DashboardAnalyticsCalculator.MaxWeeklyBuckets, wide.Count);
    }

    [Fact]
    public void GenerateDateBuckets_InvertedRange_ReturnsEmpty()
    {
        var empty = DashboardAnalyticsCalculator.GenerateDateBuckets(
            new DateTime(2026, 12, 15),
            new DateTime(2026, 12, 1),
            "month");
        Assert.Empty(empty);
    }

    [Fact]
    public void NormalizeGranularity_And_ResolveBucketKey_AreDeterministic()
    {
        Assert.Equal("month", DashboardAnalyticsCalculator.NormalizeGranularity(null));
        Assert.Equal("month", DashboardAnalyticsCalculator.NormalizeGranularity("invalid"));
        Assert.Equal("week", DashboardAnalyticsCalculator.NormalizeGranularity("WEEK"));

        Assert.Equal("2026-12", DashboardAnalyticsCalculator.ResolveBucketKey(new DateTime(2026, 12, 10), "month"));
        Assert.Equal("2026-12-07", DashboardAnalyticsCalculator.ResolveBucketKey(new DateTime(2026, 12, 10), "week"));
    }

    [Fact]
    public void SchoolLocalDateBoundaries_And_DateRangeValidation_MatchCanonicalRules()
    {
        var (startUtc, endUtcExcl) = ReportingMetricsCalculator.ResolveInclusiveUtcRange(
            new DateTime(2026, 12, 10),
            new DateTime(2026, 12, 10),
            "Pakistan Standard Time");

        // Dec 10 PKT (UTC+5) = Dec 9 19:00 UTC to Dec 10 19:00 UTC
        Assert.Equal(new DateTime(2026, 12, 9, 19, 0, 0, DateTimeKind.Utc), startUtc);
        Assert.Equal(new DateTime(2026, 12, 10, 19, 0, 0, DateTimeKind.Utc), endUtcExcl);

        Assert.Throws<InvalidOperationException>(() =>
            ReportingMetricsCalculator.ValidateDateRange(new DateTime(2026, 12, 11), new DateTime(2026, 12, 10)));
    }

    [Fact]
    public void BuildDrillDownQuery_EncodesAuthorizedFilters_AndOmitsNulls()
    {
        var schoolId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var sessionId = Guid.Parse("22222222-2222-2222-2222-222222222222");

        var qs = DashboardAnalyticsCalculator.BuildDrillDownQuery(
            new DateTime(2026, 12, 1),
            new DateTime(2026, 12, 10),
            sessionId,
            schoolId,
            branchId: null,
            gradeClassId: null,
            classSectionId: null,
            subjectId: null,
            extraParamKey: "status",
            extraParamValue: "overdue");

        Assert.Contains("dateFrom=2026-12-01", qs);
        Assert.Contains("dateTo=2026-12-10", qs);
        Assert.Contains($"academicSessionId={sessionId}", qs);
        Assert.Contains($"schoolId={schoolId}", qs);
        Assert.Contains("status=overdue", qs);
        Assert.DoesNotContain("branchId", qs);
    }

    [Fact]
    public void AnalyticsDtoDefaults_EnforceNoCachePolicy_AndNoInventedSyllabusCoverage()
    {
        var ctx = new DashboardAnalyticsContextDto();
        Assert.Equal("private, no-store", ctx.CachePolicy);

        var tf = new DashboardTeacherFormsAnalyticsDto();
        Assert.False(tf.HasStructuredSyllabusData);
        Assert.Contains("not calculated", tf.LimitationNote, StringComparison.OrdinalIgnoreCase);

        var trendPoint = new DashboardTrendPointDto
        {
            BucketKey = "2026-12",
            EligibleAssessmentsCount = 5,
            FinallyApprovedCount = 3,
            ApprovalEventsCount = 4
        };
        Assert.NotEqual(trendPoint.FinallyApprovedCount, trendPoint.ApprovalEventsCount);
    }
}
