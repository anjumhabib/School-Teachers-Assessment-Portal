using EduScope.Application.Common.Helpers;
using EduScope.Application.Services;
using Xunit;

namespace EduScope.UnitTests;

public class Phase83InstitutionSettingsUnitTests
{
    [Fact]
    public void ParseAndNormalizeWorkingDays_ValidatesAndOrdersDays()
    {
        var normalized = SchoolSettingsPolicyHelper.NormalizeWorkingDays(["Fri", "Mon", "Wednesday", "Sat"]);
        Assert.Equal("Mon,Wed,Fri,Sat", normalized);

        var parsed = SchoolSettingsPolicyHelper.ParseWorkingDays(normalized);
        Assert.Contains(DayOfWeek.Monday, parsed);
        Assert.Contains(DayOfWeek.Wednesday, parsed);
        Assert.Contains(DayOfWeek.Friday, parsed);
        Assert.Contains(DayOfWeek.Saturday, parsed);
        Assert.DoesNotContain(DayOfWeek.Tuesday, parsed);

        Assert.Throws<InvalidOperationException>(() => SchoolSettingsPolicyHelper.NormalizeWorkingDays([]));
        Assert.Throws<InvalidOperationException>(() => SchoolSettingsPolicyHelper.NormalizeWorkingDays(["Funday"]));
    }

    [Fact]
    public void NormalizeHolidaysJson_DeduplicatesSortsAndRejectsInvalidDates()
    {
        var json = SchoolSettingsPolicyHelper.NormalizeHolidaysJson(["2026-12-25", "2026-08-14", "2026-08-14"]);
        Assert.Equal("[\"2026-08-14\",\"2026-12-25\"]", json);

        var parsed = SchoolSettingsPolicyHelper.ParseHolidays(json);
        Assert.Equal(2, parsed.Count);
        Assert.Contains(new DateTime(2026, 8, 14), parsed);
        Assert.Contains(new DateTime(2026, 12, 25), parsed);

        Assert.Throws<InvalidOperationException>(() => SchoolSettingsPolicyHelper.NormalizeHolidaysJson(["14-08-2026"]));
    }

    [Fact]
    public void ValidateEscalationRole_EnforcesAllowedValues()
    {
        Assert.Equal("Principal", SchoolSettingsPolicyHelper.ValidateEscalationRole("Principal"));
        Assert.Equal("SeniorCoordinator", SchoolSettingsPolicyHelper.ValidateEscalationRole("SeniorCoordinator"));
        Assert.Equal("Both", SchoolSettingsPolicyHelper.ValidateEscalationRole("Both"));
        Assert.Throws<InvalidOperationException>(() => SchoolSettingsPolicyHelper.ValidateEscalationRole("Teacher"));
    }

    [Fact]
    public void TaskRecurrenceService_CalculateDueDate_SkipsConfiguredHolidaysAndNonWorkingDays()
    {
        var svc = new TaskRecurrenceService();
        // Monday Dec 21, 2026 + 2 working days, with Wednesday Dec 23 as a holiday -> Thursday Dec 24
        var workingDays = new HashSet<DayOfWeek> { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday };
        var holidays = new HashSet<DateTime> { new(2026, 12, 23) };

        var due = svc.CalculateDueDate(new DateTime(2026, 12, 21), 2, holidays, workingDays);
        Assert.Equal(new DateTime(2026, 12, 24), due);
    }

    [Fact]
    public void ValidateTimeZone_SupportsPktAndOtherZones()
    {
        Assert.Equal("Pakistan Standard Time", SchoolSettingsPolicyHelper.ValidateTimeZone(null));
        Assert.Equal("Asia/Karachi", SchoolSettingsPolicyHelper.ValidateTimeZone("Asia/Karachi"));
        Assert.Equal("UTC", SchoolSettingsPolicyHelper.ValidateTimeZone("UTC"));
    }

    [Fact]
    public void CalculateNextOccurrenceDate_RespectsSundayToThursdayAndConsecutiveHolidays()
    {
        var svc = new TaskRecurrenceService();
        var sunToThu = SchoolSettingsPolicyHelper.ParseWorkingDays("Sun,Mon,Tue,Wed,Thu");
        // Thursday Dec 17, 2026 -> Fri/Sat off -> Sunday Dec 20 is holiday, Monday Dec 21 is holiday -> Tuesday Dec 22
        var holidays = new HashSet<DateTime> { new(2026, 12, 20), new(2026, 12, 21) };

        var nextDaily = svc.CalculateNextOccurrenceDate(
            new DateTime(2026, 12, 17),
            Domain.Enums.RecurrenceFrequency.Daily,
            null,
            holidays,
            sunToThu);
        Assert.Equal(new DateTime(2026, 12, 22), nextDaily);

        // Weekly from Sunday Dec 13 -> Dec 20 is holiday -> moves to Tuesday Dec 22
        var nextWeekly = svc.CalculateNextOccurrenceDate(
            new DateTime(2026, 12, 13),
            Domain.Enums.RecurrenceFrequency.Weekly,
            null,
            holidays,
            sunToThu);
        Assert.Equal(new DateTime(2026, 12, 22), nextWeekly);
    }
}
