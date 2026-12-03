using EduScope.Application.Common.Helpers;
using EduScope.Application.Services;
using EduScope.Domain.Enums;
using Xunit;

namespace EduScope.UnitTests;

public class SchoolDateTimeAndRecurrenceTests
{
    private sealed class FixedTimeProvider : TimeProvider
    {
        private readonly DateTimeOffset _utcNow;
        public FixedTimeProvider(DateTime utcNow) => _utcNow = new DateTimeOffset(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc));
        public override DateTimeOffset GetUtcNow() => _utcNow;
    }

    [Theory]
    [InlineData(2026, 12, 3, 18, 59, 2026, 12, 3)] // 23:59 PKT on Dec 3 -> Dec 3
    [InlineData(2026, 12, 3, 19, 01, 2026, 12, 4)] // 00:01 PKT on Dec 4 -> Dec 4 (UTC is still Dec 3)
    [InlineData(2026, 12, 3, 21, 30, 2026, 12, 4)] // 02:30 PKT on Dec 4 -> Dec 4 (UTC is still Dec 3)
    [InlineData(2026, 12, 3, 23, 59, 2026, 12, 4)] // 04:59 PKT on Dec 4 -> Dec 4 (UTC is still Dec 3)
    [InlineData(2026, 12, 4, 00, 01, 2026, 12, 4)] // 05:01 PKT on Dec 4 -> Dec 4
    public void GetLocalToday_PakistanBoundaries_ResolvesExactSchoolDate(
        int utcYear, int utcMonth, int utcDay, int utcHour, int utcMinute,
        int expYear, int expMonth, int expDay)
    {
        var clock = new FixedTimeProvider(new DateTime(utcYear, utcMonth, utcDay, utcHour, utcMinute, 0, DateTimeKind.Utc));
        var localToday = SchoolDateTimeHelper.GetLocalToday("Pakistan Standard Time", clock);
        Assert.Equal(new DateTime(expYear, expMonth, expDay), localToday);
    }

    [Fact]
    public void GetLocalToday_MonthEndTransition_ResolvesNextMonthAtPktMidnight()
    {
        // Nov 30, 2026 19:01 UTC = Dec 1, 2026 00:01 PKT
        var clock = new FixedTimeProvider(new DateTime(2026, 11, 30, 19, 1, 0, DateTimeKind.Utc));
        var localToday = SchoolDateTimeHelper.GetLocalToday("Pakistan Standard Time", clock);
        Assert.Equal(new DateTime(2026, 12, 1), localToday);
    }

    [Fact]
    public void GetLocalToday_YearEndTransition_ResolvesNextYearAtPktMidnight()
    {
        // Dec 31, 2026 19:01 UTC = Jan 1, 2027 00:01 PKT
        var clock = new FixedTimeProvider(new DateTime(2026, 12, 31, 19, 1, 0, DateTimeKind.Utc));
        var localToday = SchoolDateTimeHelper.GetLocalToday("Pakistan Standard Time", clock);
        Assert.Equal(new DateTime(2027, 1, 1), localToday);
    }

    [Fact]
    public void GetLocalToday_DaylightSavingTransition_AmericaNewYork()
    {
        // 2026-03-08 07:30 UTC: US Eastern springs forward at 02:00 EST (07:00 UTC) -> 03:30 EDT on 2026-03-08
        var clock = new FixedTimeProvider(new DateTime(2026, 3, 8, 7, 30, 0, DateTimeKind.Utc));
        var localNow = SchoolDateTimeHelper.GetLocalNow("Eastern Standard Time", clock);
        Assert.Equal(new DateTime(2026, 3, 8, 3, 30, 0), localNow);
    }

    [Fact]
    public void WorkingDaysDueDate_FridayPlusOneWorkingDay_SkipsWeekendToMonday()
    {
        var service = new TaskRecurrenceService();
        var friday = new DateTime(2026, 12, 4); // Friday
        Assert.Equal(DayOfWeek.Friday, friday.DayOfWeek);

        var due = service.CalculateDueDate(friday, 1);
        Assert.Equal(DayOfWeek.Monday, due.DayOfWeek);
        Assert.Equal(new DateTime(2026, 12, 7), due);
    }

    [Fact]
    public void WeeklyRecurrence_GeneratesExactSevenDayStepsAcrossMonthEnd()
    {
        var service = new TaskRecurrenceService();
        var start = new DateTime(2026, 12, 25);
        var next = service.CalculateNextOccurrenceDate(start, RecurrenceFrequency.Weekly, null);
        Assert.Equal(new DateTime(2027, 1, 1), next);
    }

    [Fact]
    public void PastDateGuard_At0230Pkt_RejectsUtcYesterdayAndAcceptsPktToday()
    {
        // 2026-12-03 21:30 UTC = 2026-12-04 02:30 PKT
        var clock = new FixedTimeProvider(new DateTime(2026, 12, 3, 21, 30, 0, DateTimeKind.Utc));
        var schoolToday = SchoolDateTimeHelper.GetLocalToday("Pakistan Standard Time", clock);
        var utcToday = clock.GetUtcNow().UtcDateTime.Date;

        Assert.True(utcToday < schoolToday); // UTC date is yesterday relative to PKT!
        Assert.Equal(new DateTime(2026, 12, 4), schoolToday);
    }
}
