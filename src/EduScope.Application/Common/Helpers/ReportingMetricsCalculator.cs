using EduScope.Domain.Enums;

namespace EduScope.Application.Common.Helpers;

/// <summary>
/// Pure deterministic metric formulas and date-boundary helpers for TSK-701 Reporting Engine.
/// Used identically across reporting queries, unit tests, and future TSK-702 exports.
/// </summary>
public static class ReportingMetricsCalculator
{
    public const int DefaultMaxDateRangeDays = 1826; // ~5 years

    /// <summary>
    /// Computes completion rate percentage as ApprovedCount / EligibleCount * 100,
    /// returning null (N/A) when EligibleCount is zero.
    /// </summary>
    public static decimal? ComputeCompletionRate(int approvedCount, int eligibleCount)
    {
        if (eligibleCount <= 0)
            return null;

        var clampedApproved = Math.Clamp(approvedCount, 0, eligibleCount);
        return Math.Round((decimal)clampedApproved * 100m / eligibleCount, 1, MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// Computes weighted average normalized score from sum of eligible scores and scored count,
    /// returning null (N/A) when ScoredCount is zero.
    /// </summary>
    public static decimal? ComputeWeightedAverageScore(decimal scoreSum, int scoredCount)
    {
        if (scoredCount <= 0)
            return null;

        return Math.Round(scoreSum / scoredCount, 2, MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// Computes average turnaround hours from non-negative elapsed hours sum and completed count.
    /// </summary>
    public static decimal? ComputeAverageTurnaroundHours(double totalHours, int completedCount)
    {
        if (completedCount <= 0)
            return null;

        return Math.Round((decimal)(totalHours / completedCount), 1, MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// Validates date range inputs and rejects inverted or excessive windows.
    /// </summary>
    public static void ValidateDateRange(DateTime? dateFrom, DateTime? dateTo, int maxRangeDays = DefaultMaxDateRangeDays)
    {
        if (dateFrom.HasValue && dateTo.HasValue)
        {
            var from = dateFrom.Value.Date;
            var to = dateTo.Value.Date;
            if (from > to)
            {
                throw new InvalidOperationException("From Date cannot be later than To Date.");
            }

            if ((to - from).TotalDays > maxRangeDays)
            {
                throw new InvalidOperationException($"Selected date range cannot exceed {maxRangeDays} days.");
            }
        }
    }

    /// <summary>
    /// Converts inclusive school-local calendar dates [dateFrom, dateTo] to half-open UTC boundaries [StartUtc, EndUtcExclusive).
    /// </summary>
    public static (DateTime? StartUtc, DateTime? EndUtcExclusive) ResolveInclusiveUtcRange(
        DateTime? dateFrom,
        DateTime? dateTo,
        string? timeZoneId = null)
    {
        var tz = SchoolDateTimeHelper.ResolveTimeZone(timeZoneId);

        DateTime? startUtc = null;
        if (dateFrom.HasValue)
        {
            var localStart = DateTime.SpecifyKind(dateFrom.Value.Date, DateTimeKind.Unspecified);
            startUtc = TimeZoneInfo.ConvertTimeToUtc(localStart, tz);
        }

        DateTime? endUtcExclusive = null;
        if (dateTo.HasValue)
        {
            var localNextDay = DateTime.SpecifyKind(dateTo.Value.Date.AddDays(1), DateTimeKind.Unspecified);
            endUtcExclusive = TimeZoneInfo.ConvertTimeToUtc(localNextDay, tz);
        }

        return (startUtc, endUtcExclusive);
    }

    /// <summary>
    /// Determines whether an individual assessment instance is currently overdue in the school's local timezone.
    /// Approved, Submitted, UnderReview, and Cancelled tasks are never marked currently overdue.
    /// </summary>
    public static bool IsAssessmentOverdue(
        AssessmentStatus status,
        TaskOccurrenceStatus occurrenceStatus,
        DateTime dueDate,
        DateTime schoolLocalToday)
    {
        if (occurrenceStatus == TaskOccurrenceStatus.Cancelled)
            return false;

        if (status != AssessmentStatus.Draft && status != AssessmentStatus.Returned)
            return false;

        return dueDate.Date < schoolLocalToday.Date;
    }

    /// <summary>
    /// Determines whether a corrective action is currently overdue in the school's local timezone.
    /// Closed, Resolved, and Cancelled actions are never currently overdue.
    /// </summary>
    public static bool IsCorrectiveActionOverdue(
        ActionStatus status,
        DateTime dueDate,
        DateTime schoolLocalToday)
    {
        if (status == ActionStatus.Closed || status == ActionStatus.Resolved || status == ActionStatus.Cancelled)
            return false;

        return dueDate.Date < schoolLocalToday.Date;
    }
}
