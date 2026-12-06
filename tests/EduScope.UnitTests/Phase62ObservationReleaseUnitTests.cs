using EduScope.Application.Common.Helpers;
using EduScope.Contracts.Observations;
using EduScope.Domain.Entities.Assessments;
using EduScope.Domain.Entities.Tenancy;
using EduScope.Domain.Enums;
using Xunit;

namespace EduScope.UnitTests;

public class Phase62ObservationReleaseUnitTests
{
    [Fact]
    public void School_DefaultsToAutoOnApproval()
    {
        var school = new School();
        Assert.Equal(ObservationReleaseMode.AutoOnApproval, school.ObservationReleaseMode);
    }

    [Fact]
    public void AssessmentInstance_DefaultsToUnreleasedAndUnacknowledged()
    {
        var inst = new AssessmentInstance();
        Assert.False(inst.IsReleased);
        Assert.Null(inst.ReleasedAtUtc);
        Assert.Null(inst.ReleasedByUserId);
        Assert.Null(inst.ReleasePolicySnapshot);
        Assert.Null(inst.AcknowledgedAtUtc);
        Assert.Null(inst.AcknowledgedByUserId);
        Assert.Null(inst.TeacherReflectionNotes);
    }

    [Fact]
    public void ObservationReleaseMode_ContainsExpectedValues()
    {
        Assert.Equal(1, (int)ObservationReleaseMode.AutoOnApproval);
        Assert.Equal(2, (int)ObservationReleaseMode.ManualRelease);
        Assert.True(Enum.IsDefined(typeof(ObservationReleaseMode), ObservationReleaseMode.AutoOnApproval));
        Assert.True(Enum.IsDefined(typeof(ObservationReleaseMode), ObservationReleaseMode.ManualRelease));
    }

    [Fact]
    public void ObservationSummaryDto_DefaultFlagsAreSafe()
    {
        var dto = new ObservationSummaryDto();
        Assert.False(dto.IsReleased);
        Assert.False(dto.IsAcknowledged);
        Assert.False(dto.CanRelease);
        Assert.False(dto.CanAcknowledge);
        Assert.False(dto.IsHistoricalCompatibilityRecord);
    }

    [Fact]
    public void SchoolDateTimeHelper_ConvertsUtcToPakistanLocalTime()
    {
        var utc = new DateTime(2026, 12, 5, 20, 30, 0, DateTimeKind.Utc);
        var tz = SchoolDateTimeHelper.ResolveTimeZone("Pakistan Standard Time");
        var local = TimeZoneInfo.ConvertTimeFromUtc(utc, tz);
        Assert.Equal(new DateTime(2026, 12, 6, 1, 30, 0), local);
    }
}
