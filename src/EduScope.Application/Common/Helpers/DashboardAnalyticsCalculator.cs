using System.Globalization;

namespace EduScope.Application.Common.Helpers;

public sealed record DateBucketDefinition(
    string BucketKey,
    string Label,
    DateTime PeriodStart,
    DateTime PeriodEnd);

/// <summary>
/// Pure deterministic helpers for TSK-703 dashboard trend buckets, formatting, and shared metric wrappers.
/// All completion rates and weighted score averages delegate directly to <see cref="ReportingMetricsCalculator"/>.
/// </summary>
public static class DashboardAnalyticsCalculator
{
    public const int MaxMonthlyBuckets = 24;
    public const int MaxWeeklyBuckets = 26;

    public static string NormalizeGranularity(string? granularity)
    {
        return string.Equals(granularity?.Trim(), "week", StringComparison.OrdinalIgnoreCase)
            ? "week"
            : "month";
    }

    /// <summary>
    /// Generates chronologically ordered, non-overlapping monthly or weekly date buckets for [dateFrom, dateTo].
    /// Caps wide ranges safely to the most recent bounded number of buckets to keep charts readable and queries bounded.
    /// </summary>
    public static IReadOnlyList<DateBucketDefinition> GenerateDateBuckets(
        DateTime dateFrom,
        DateTime dateTo,
        string? granularity = "month")
    {
        var start = dateFrom.Date;
        var end = dateTo.Date;
        if (start > end)
            return Array.Empty<DateBucketDefinition>();

        var mode = NormalizeGranularity(granularity);
        var buckets = new List<DateBucketDefinition>();

        if (mode == "week")
        {
            // Align to Monday-based ISO/school week start
            var firstMonday = GetWeekStartMonday(start);
            var lastMonday = GetWeekStartMonday(end);

            int totalWeeks = (int)((lastMonday - firstMonday).TotalDays / 7) + 1;
            if (totalWeeks > MaxWeeklyBuckets)
            {
                firstMonday = lastMonday.AddDays(-(MaxWeeklyBuckets - 1) * 7);
            }

            for (var cursor = firstMonday; cursor <= lastMonday; cursor = cursor.AddDays(7))
            {
                var pStart = cursor < start ? start : cursor;
                var weekEnd = cursor.AddDays(6);
                var pEnd = weekEnd > end ? end : weekEnd;
                buckets.Add(new DateBucketDefinition(
                    cursor.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    $"Wk {cursor:MMM d}",
                    pStart,
                    pEnd));
            }
        }
        else
        {
            var firstMonth = new DateTime(start.Year, start.Month, 1);
            var lastMonth = new DateTime(end.Year, end.Month, 1);

            int totalMonths = ((lastMonth.Year - firstMonth.Year) * 12) + (lastMonth.Month - firstMonth.Month) + 1;
            if (totalMonths > MaxMonthlyBuckets)
            {
                firstMonth = lastMonth.AddMonths(-(MaxMonthlyBuckets - 1));
            }

            for (var cursor = firstMonth; cursor <= lastMonth; cursor = cursor.AddMonths(1))
            {
                var monthEnd = cursor.AddMonths(1).AddDays(-1);
                var pStart = cursor < start ? start : cursor;
                var pEnd = monthEnd > end ? end : monthEnd;
                buckets.Add(new DateBucketDefinition(
                    cursor.ToString("yyyy-MM", CultureInfo.InvariantCulture),
                    cursor.ToString("MMM yyyy", CultureInfo.InvariantCulture),
                    pStart,
                    pEnd));
            }
        }

        return buckets;
    }

    public static string ResolveBucketKey(DateTime date, string? granularity)
    {
        var d = date.Date;
        if (NormalizeGranularity(granularity) == "week")
        {
            return GetWeekStartMonday(d).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        return new DateTime(d.Year, d.Month, 1).ToString("yyyy-MM", CultureInfo.InvariantCulture);
    }

    public static DateTime GetWeekStartMonday(DateTime date)
    {
        int diff = (7 + (date.DayOfWeek - DayOfWeek.Monday)) % 7;
        return date.Date.AddDays(-diff);
    }

    public static decimal? ComputeSharePercentage(int part, int total)
        => ReportingMetricsCalculator.ComputeCompletionRate(part, total);

    public static decimal? ComputeCompletionRate(int approved, int eligible)
        => ReportingMetricsCalculator.ComputeCompletionRate(approved, eligible);

    public static decimal? ComputeWeightedScore(decimal scoreSum, int scoredCount)
        => ReportingMetricsCalculator.ComputeWeightedAverageScore(scoreSum, scoredCount);

    public static string FormatPercent(decimal? value, int decimals = 1)
    {
        if (!value.HasValue)
            return "N/A";

        return decimals switch
        {
            2 => $"{value.Value.ToString("0.##", CultureInfo.InvariantCulture)}%",
            _ => $"{value.Value.ToString("0.#", CultureInfo.InvariantCulture)}%"
        };
    }

    public static string BuildDrillDownQuery(
        DateTime? dateFrom,
        DateTime? dateTo,
        Guid? academicSessionId,
        Guid? schoolId,
        Guid? branchId,
        Guid? gradeClassId,
        Guid? classSectionId,
        Guid? subjectId,
        string? extraParamKey = null,
        string? extraParamValue = null)
    {
        var parts = new List<string>();
        if (dateFrom.HasValue) parts.Add($"dateFrom={dateFrom.Value:yyyy-MM-dd}");
        if (dateTo.HasValue) parts.Add($"dateTo={dateTo.Value:yyyy-MM-dd}");
        if (academicSessionId.HasValue) parts.Add($"academicSessionId={academicSessionId.Value}");
        if (schoolId.HasValue) parts.Add($"schoolId={schoolId.Value}");
        if (branchId.HasValue) parts.Add($"branchId={branchId.Value}");
        if (gradeClassId.HasValue) parts.Add($"gradeClassId={gradeClassId.Value}");
        if (classSectionId.HasValue) parts.Add($"classSectionId={classSectionId.Value}");
        if (subjectId.HasValue) parts.Add($"subjectId={subjectId.Value}");
        if (!string.IsNullOrWhiteSpace(extraParamKey) && !string.IsNullOrWhiteSpace(extraParamValue))
        {
            parts.Add($"{Uri.EscapeDataString(extraParamKey)}={Uri.EscapeDataString(extraParamValue)}");
        }

        return parts.Count > 0 ? string.Join("&", parts) : string.Empty;
    }
}
