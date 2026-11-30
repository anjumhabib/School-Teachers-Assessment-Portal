using EduScope.Application.Services;
using EduScope.Domain.Enums;
using Xunit;

namespace EduScope.UnitTests;

public class TaskRecurrenceTests
{
    private readonly TaskRecurrenceService _service = new();

    [Fact]
    public void CalculateNextOccurrenceDate_Weekly_AdvancesBy7Days()
    {
        var start = new DateTime(2026, 11, 16); // Monday
        var next = _service.CalculateNextOccurrenceDate(start, RecurrenceFrequency.Weekly);

        Assert.Equal(new DateTime(2026, 11, 23), next);
    }

    [Fact]
    public void CalculateNextOccurrenceDate_DailyOnFriday_SkipsToMonday()
    {
        var friday = new DateTime(2026, 11, 20); // Friday
        var next = _service.CalculateNextOccurrenceDate(friday, RecurrenceFrequency.Daily);

        Assert.Equal(new DateTime(2026, 11, 23), next); // Monday
        Assert.Equal(DayOfWeek.Monday, next.DayOfWeek);
    }

    [Fact]
    public void GenerateIdempotencyKey_SameParameters_ProducesIdenticalKey()
    {
        var assignmentId = Guid.NewGuid();
        var targetId = Guid.NewGuid();
        var date = new DateTime(2026, 11, 17);

        var key1 = _service.GenerateIdempotencyKey(assignmentId, AssessmentTargetType.Teacher, targetId, date);
        var key2 = _service.GenerateIdempotencyKey(assignmentId, AssessmentTargetType.Teacher, targetId, date);

        Assert.Equal(key1, key2);
        Assert.Contains("20261117", key1);
    }
}
