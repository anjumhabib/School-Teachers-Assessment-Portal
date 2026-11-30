using EduScope.Domain.Enums;

namespace EduScope.Application.Interfaces;

public interface ITaskRecurrenceService
{
    DateTime CalculateNextOccurrenceDate(
        DateTime fromDate,
        RecurrenceFrequency frequency,
        string? recurrenceRuleJson = null,
        IReadOnlySet<DateTime>? holidays = null,
        IReadOnlySet<DayOfWeek>? workingDays = null);

    DateTime CalculateDueDate(
        DateTime scheduledDate,
        int dueDaysOffset,
        IReadOnlySet<DateTime>? holidays = null,
        IReadOnlySet<DayOfWeek>? workingDays = null);

    bool IsWorkingDay(
        DateTime date,
        IReadOnlySet<DateTime>? holidays = null,
        IReadOnlySet<DayOfWeek>? workingDays = null);

    DateTime GetNextWorkingDay(
        DateTime date,
        IReadOnlySet<DateTime>? holidays = null,
        IReadOnlySet<DayOfWeek>? workingDays = null);

    string GenerateIdempotencyKey(
        Guid assignmentPlanId,
        AssessmentTargetType targetType,
        Guid targetId,
        DateTime scheduledDate);
}
