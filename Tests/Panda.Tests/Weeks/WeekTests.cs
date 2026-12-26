using Panda.Core.Weeks;

namespace Panda.Tests.Weeks;

public sealed class WeekTests
{
    [Theory]
    [InlineData(2026, 12, 21)]
    [InlineData(2026, 12, 23)]
    [InlineData(2026, 12, 27)]
    public void Of_AnyDayFromMondayToSunday_GivesTheSameWeek(int year, int month, int day)
    {
        var week = Week.Of(new DateOnly(year, month, day));

        Assert.Equal(new DateOnly(2026, 12, 21), week.Start);
        Assert.Equal(new DateOnly(2026, 12, 27), week.End);
        Assert.Equal(new DateOnly(2026, 12, 28), week.EndExclusive);
    }

    [Fact]
    public void Of_Monday_StartsANewWeek()
    {
        Assert.NotEqual(Week.Of(new DateOnly(2026, 12, 27)), Week.Of(new DateOnly(2026, 12, 28)));
    }

    [Fact]
    public void Of_AcrossNewYear_KeepsTheWeekWhole()
    {
        var week = Week.Of(new DateOnly(2027, 1, 2));

        Assert.Equal(new DateOnly(2026, 12, 28), week.Start);
        Assert.Equal(new DateOnly(2027, 1, 3), week.End);
    }

    [Fact]
    public void PreviousAndNext_MoveBySevenDays()
    {
        var week = Week.Of(new DateOnly(2026, 12, 23));

        Assert.Equal(new DateOnly(2026, 12, 14), week.Previous.Start);
        Assert.Equal(new DateOnly(2026, 12, 28), week.Next.Start);
        Assert.Equal(week, week.AddWeeks(4).AddWeeks(-4));
    }

    [Fact]
    public void Contains_IsTrueOnlyInsideTheWeek()
    {
        var week = Week.Of(new DateOnly(2026, 12, 23));

        Assert.True(week.Contains(new DateOnly(2026, 12, 21)));
        Assert.True(week.Contains(new DateOnly(2026, 12, 27)));
        Assert.False(week.Contains(new DateOnly(2026, 12, 20)));
        Assert.False(week.Contains(new DateOnly(2026, 12, 28)));
    }
}
