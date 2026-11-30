using System.Text.Json;
using EduScope.Application.Interfaces;
using EduScope.Domain.Entities.Tasks;
using EduScope.Domain.Enums;

namespace EduScope.Application.Services;

public class TaskRecurrenceService : ITaskRecurrenceService
{
    private static readonly HashSet<DayOfWeek> DefaultWorkingDays = new()
    {
        DayOfWeek.Monday,
        DayOfWeek.Tuesday,
        DayOfWeek.Wednesday,
        DayOfWeek.Thursday,
        DayOfWeek.Friday
    };

    public bool IsWorkingDay(
        DateTime date,
        IReadOnlySet<DateTime>? holidays = null,
        IReadOnlySet<DayOfWeek>? workingDays = null)
    {
        var activeWorkingDays = workingDays != null && workingDays.Count > 0 ? workingDays : DefaultWorkingDays;

        if (!activeWorkingDays.Contains(date.DayOfWeek))
            return false;

        if (holidays != null && holidays.Contains(date.Date))
            return false;

        return true;
    }

    public DateTime GetNextWorkingDay(
        DateTime date,
        IReadOnlySet<DateTime>? holidays = null,
        IReadOnlySet<DayOfWeek>? workingDays = null)
    {
        var next = date.Date.AddDays(1);
        int safetyLimit = 365;

        while (!IsWorkingDay(next, holidays, workingDays) && safetyLimit-- > 0)
        {
            next = next.AddDays(1);
        }

        return next;
    }

    public DateTime CalculateNextOccurrenceDate(
        DateTime fromDate,
        RecurrenceFrequency frequency,
        string? recurrenceRuleJson = null,
        IReadOnlySet<DateTime>? holidays = null,
        IReadOnlySet<DayOfWeek>? workingDays = null)
    {
        var baseDate = fromDate.Date;

        RecurrenceRuleConfig? ruleConfig = null;
        if (!string.IsNullOrWhiteSpace(recurrenceRuleJson))
        {
            try
            {
                ruleConfig = JsonSerializer.Deserialize<RecurrenceRuleConfig>(recurrenceRuleJson, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });
            }
            catch
            {
                // Fallback to frequency default
            }
        }

        DateTime candidate;

        switch (frequency)
        {
            case RecurrenceFrequency.OneTime:
                candidate = baseDate;
                break;

            case RecurrenceFrequency.Daily:
                candidate = GetNextWorkingDay(baseDate, holidays, workingDays);
                break;

            case RecurrenceFrequency.Weekly:
            {
                int intervalWeeks = ruleConfig?.IntervalWeeks ?? 1;
                if (intervalWeeks < 1) intervalWeeks = 1;

                if (ruleConfig?.DayOfWeek.HasValue == true)
                {
                    var targetDay = ruleConfig.DayOfWeek.Value;
                    var nextWeek = baseDate.AddDays(7 * (intervalWeeks - 1) + 1);
                    while (nextWeek.DayOfWeek != targetDay)
                    {
                        nextWeek = nextWeek.AddDays(1);
                    }
                    candidate = nextWeek;
                }
                else
                {
                    candidate = baseDate.AddDays(7 * intervalWeeks);
                }

                // If scheduled weekly day is not a working day or is a holiday, move to next working day
                if (!IsWorkingDay(candidate, holidays, workingDays))
                {
                    candidate = GetNextWorkingDay(candidate.AddDays(-1), holidays, workingDays);
                }
                break;
            }

            case RecurrenceFrequency.Monthly:
            {
                int intervalMonths = ruleConfig?.IntervalMonths ?? 1;
                if (intervalMonths < 1) intervalMonths = 1;

                var nextMonthBase = baseDate.AddMonths(intervalMonths);

                if (!string.IsNullOrWhiteSpace(ruleConfig?.MonthlyMode))
                {
                    switch (ruleConfig.MonthlyMode.ToLowerInvariant())
                    {
                        case "firstworkingday":
                        {
                            var firstDay = new DateTime(nextMonthBase.Year, nextMonthBase.Month, 1);
                            candidate = IsWorkingDay(firstDay, holidays, workingDays)
                                ? firstDay
                                : GetNextWorkingDay(firstDay.AddDays(-1), holidays, workingDays);
                            break;
                        }

                        case "lastworkingday":
                        {
                            int daysInMonth = DateTime.DaysInMonth(nextMonthBase.Year, nextMonthBase.Month);
                            var lastDay = new DateTime(nextMonthBase.Year, nextMonthBase.Month, daysInMonth);
                            while (!IsWorkingDay(lastDay, holidays, workingDays) && lastDay.Day > 1)
                            {
                                lastDay = lastDay.AddDays(-1);
                            }
                            candidate = lastDay;
                            break;
                        }

                        case "specificday":
                        default:
                        {
                            int targetDay = ruleConfig.DayOfMonth ?? baseDate.Day;
                            int maxDays = DateTime.DaysInMonth(nextMonthBase.Year, nextMonthBase.Month);
                            int actualDay = Math.Clamp(targetDay, 1, maxDays);
                            candidate = new DateTime(nextMonthBase.Year, nextMonthBase.Month, actualDay);

                            if (!IsWorkingDay(candidate, holidays, workingDays))
                            {
                                candidate = GetNextWorkingDay(candidate, holidays, workingDays);
                            }
                            break;
                        }
                    }
                }
                else
                {
                    int targetDay = ruleConfig?.DayOfMonth ?? baseDate.Day;
                    int maxDays = DateTime.DaysInMonth(nextMonthBase.Year, nextMonthBase.Month);
                    int actualDay = Math.Clamp(targetDay, 1, maxDays);
                    candidate = new DateTime(nextMonthBase.Year, nextMonthBase.Month, actualDay);

                    if (!IsWorkingDay(candidate, holidays, workingDays))
                    {
                        candidate = GetNextWorkingDay(candidate, holidays, workingDays);
                    }
                }
                break;
            }

            case RecurrenceFrequency.Quarterly:
            {
                var nextQuarter = baseDate.AddMonths(3);
                int maxDays = DateTime.DaysInMonth(nextQuarter.Year, nextQuarter.Month);
                int day = Math.Clamp(baseDate.Day, 1, maxDays);
                candidate = new DateTime(nextQuarter.Year, nextQuarter.Month, day);
                if (!IsWorkingDay(candidate, holidays, workingDays))
                {
                    candidate = GetNextWorkingDay(candidate, holidays, workingDays);
                }
                break;
            }

            case RecurrenceFrequency.Custom:
            {
                int days = ruleConfig?.IntervalDays ?? 7;
                if (days < 1) days = 1;
                candidate = baseDate.AddDays(days);
                if (!IsWorkingDay(candidate, holidays, workingDays))
                {
                    candidate = GetNextWorkingDay(candidate, holidays, workingDays);
                }
                break;
            }

            default:
                candidate = baseDate.AddDays(7);
                break;
        }

        return candidate.Date;
    }

    public DateTime CalculateDueDate(
        DateTime scheduledDate,
        int dueDaysOffset,
        IReadOnlySet<DateTime>? holidays = null,
        IReadOnlySet<DayOfWeek>? workingDays = null)
    {
        if (dueDaysOffset <= 0)
            return scheduledDate.Date;

        var current = scheduledDate.Date;
        int added = 0;
        int safetyLimit = 180;

        while (added < dueDaysOffset && safetyLimit-- > 0)
        {
            current = current.AddDays(1);
            if (IsWorkingDay(current, holidays, workingDays))
            {
                added++;
            }
        }

        return current.Date;
    }

    public string GenerateIdempotencyKey(
        Guid assignmentPlanId,
        AssessmentTargetType targetType,
        Guid targetId,
        DateTime scheduledDate)
    {
        return $"{assignmentPlanId}_{targetType}_{targetId}_{scheduledDate:yyyyMMdd}";
    }
}

public class RecurrenceRuleConfig
{
    public int? IntervalWeeks { get; set; }
    public int? IntervalMonths { get; set; }
    public int? IntervalDays { get; set; }
    public DayOfWeek? DayOfWeek { get; set; }
    public int? DayOfMonth { get; set; }
    public string? MonthlyMode { get; set; } // SpecificDay, FirstWorkingDay, LastWorkingDay
}
