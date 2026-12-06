using EduScope.Application.Common.Helpers;
using EduScope.Domain.Entities.Quality;
using EduScope.Domain.Enums;
using Xunit;

namespace EduScope.UnitTests;

public class Phase63CorrectiveActionsUnitTests
{
    [Fact]
    public void CorrectiveAction_Defaults_AreInitializedSafely()
    {
        var action = new CorrectiveAction();

        Assert.Equal(ActionPriority.Medium, action.Priority);
        Assert.Equal(ActionStatus.Open, action.Status);
        Assert.False(action.WasClosedLate);
        Assert.Empty(action.RowVersion);
        Assert.NotNull(action.Updates);
        Assert.NotNull(action.History);
    }

    [Fact]
    public void ActionStatus_PreservesLegacyValues_AndIncludesPhase63States()
    {
        Assert.Equal(1, (int)ActionStatus.Open);
        Assert.Equal(2, (int)ActionStatus.InProgress);
        Assert.Equal(3, (int)ActionStatus.UnderReview);
        Assert.Equal(4, (int)ActionStatus.Resolved);
        Assert.Equal(5, (int)ActionStatus.Closed);
        Assert.Equal(6, (int)ActionStatus.ReturnedForWork);
        Assert.Equal(7, (int)ActionStatus.Cancelled);
    }

    [Fact]
    public void OverdueCalculation_UsesSchoolLocalDate_NotUtc()
    {
        // 2026-12-06 20:00 UTC is 2026-12-07 01:00 PKT (UTC+5)
        var utcTime = new DateTimeOffset(2026, 12, 6, 20, 0, 0, TimeSpan.Zero);
        var provider = new FixedTimeProvider(utcTime);

        var localToday = SchoolDateTimeHelper.GetLocalToday("Pakistan Standard Time", provider);
        Assert.Equal(new DateTime(2026, 12, 7), localToday);

        var dueDec6 = new DateTime(2026, 12, 6);
        var dueDec7 = new DateTime(2026, 12, 7);

        Assert.True(dueDec6.Date < localToday);
        Assert.False(dueDec7.Date < localToday);
    }

    private sealed class FixedTimeProvider : TimeProvider
    {
        private readonly DateTimeOffset _now;
        public FixedTimeProvider(DateTimeOffset now) => _now = now;
        public override DateTimeOffset GetUtcNow() => _now;
    }
}
