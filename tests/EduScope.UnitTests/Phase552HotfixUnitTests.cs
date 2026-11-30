using EduScope.Application.Common.Helpers;
using EduScope.Application.Services;
using EduScope.Domain.Entities.Tasks;
using EduScope.Domain.Entities.Templates;
using EduScope.Domain.Enums;
using Xunit;

namespace EduScope.UnitTests;

public class Phase552HotfixUnitTests
{
    [Fact]
    public void SchoolDateTimeHelper_ResolvesPakistanStandardTime()
    {
        var tz = SchoolDateTimeHelper.ResolveTimeZone("Pakistan Standard Time");
        Assert.NotNull(tz);
        Assert.Equal(TimeSpan.FromHours(5), tz.BaseUtcOffset);
    }

    [Fact]
    public void SchoolDateTimeHelper_ResolvesFallbackGracefully()
    {
        var tz = SchoolDateTimeHelper.ResolveTimeZone("NonExistent/InvalidZone");
        Assert.NotNull(tz);
        Assert.Equal(TimeSpan.FromHours(5), tz.BaseUtcOffset);
    }

    [Fact]
    public void SchoolDateTimeHelper_GetLocalToday_MatchesSchoolTimeZoneOffset()
    {
        var utcNow = DateTime.UtcNow;
        var expectedLocalDate = TimeZoneInfo.ConvertTimeFromUtc(utcNow, SchoolDateTimeHelper.ResolveTimeZone()).Date;
        var localToday = SchoolDateTimeHelper.GetLocalToday();

        Assert.Equal(expectedLocalDate, localToday);
    }

    [Fact]
    public void WorkingDaysOffset_TuesdayPlusTwoWorkingDays_YieldsThursday()
    {
        // Tuesday Dec 1, 2026 + 2 working days -> Thursday Dec 3, 2026
        var service = new TaskRecurrenceService();
        var tuesday = new DateTime(2026, 12, 1);
        Assert.Equal(DayOfWeek.Tuesday, tuesday.DayOfWeek);

        var dueDate = service.CalculateDueDate(tuesday, 2);
        Assert.Equal(DayOfWeek.Thursday, dueDate.DayOfWeek);
        Assert.Equal(new DateTime(2026, 12, 3), dueDate);
    }

    [Fact]
    public void WorkingDaysOffset_FridayPlusTwoWorkingDays_SkipsWeekend_YieldsTuesday()
    {
        // Friday Dec 4, 2026 + 2 working days -> Mon Dec 7 (1), Tue Dec 8 (2)
        var service = new TaskRecurrenceService();
        var friday = new DateTime(2026, 12, 4);
        Assert.Equal(DayOfWeek.Friday, friday.DayOfWeek);

        var dueDate = service.CalculateDueDate(friday, 2);
        Assert.Equal(DayOfWeek.Tuesday, dueDate.DayOfWeek);
        Assert.Equal(new DateTime(2026, 12, 8), dueDate);
    }
}
