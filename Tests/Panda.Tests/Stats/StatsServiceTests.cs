using Panda.Core.Household;
using Panda.Core.Stats;
using Panda.Core.Weeks;

namespace Panda.Tests.Stats;

public sealed class StatsServiceTests
{
    private static readonly DateOnly Monday = TestHousehold.Monday;
    private static readonly DateOnly Today = Monday.AddDays(2);
    private static readonly Week CurrentWeek = Week.Of(Monday);

    [Fact]
    public async Task GetWeekScoresAsync_AddsThePointsOfTheWeekForEachMember()
    {
        using var household = await TestHousehold.CreateAsync();
        var (lea, tom) = await AddThreeWeeksAsync(household);

        var scores = await household.Stats.GetWeekScoresAsync(CurrentWeek, Today, TestContext.Current.CancellationToken);

        Assert.Equal([new MemberScore(lea.Id, 4, 0), new MemberScore(tom.Id, 8, 2)], scores);
        Assert.Equal(new WeekStanding(tom.Id, 4), WeekStanding.From(scores));
    }

    [Fact]
    public async Task GetWeekScoresAsync_WithoutAnyTick_ShowsEveryMemberAtZero()
    {
        using var household = await TestHousehold.CreateAsync();
        var lea = await household.Members.AddAsync("Léa", cancellationToken: TestContext.Current.CancellationToken);
        var tom = await household.Members.AddAsync("Tom", cancellationToken: TestContext.Current.CancellationToken);

        var scores = await household.Stats.GetWeekScoresAsync(CurrentWeek, Today, TestContext.Current.CancellationToken);

        Assert.Equal([new MemberScore(lea.Id, 0, 0), new MemberScore(tom.Id, 0, 0)], scores);
        Assert.True(WeekStanding.From(scores).IsTie);
    }

    [Fact]
    public async Task GetWeekScoresAsync_IgnoresRemovedTicks()
    {
        using var household = await TestHousehold.CreateAsync();
        var (lea, tom) = await AddThreeWeeksAsync(household);
        var mistake = await household.TickOnAsync(lea, "home.mopping", Today);

        await household.Ticks.RemoveAsync(mistake.Id, TestContext.Current.CancellationToken);

        var scores = await household.Stats.GetWeekScoresAsync(CurrentWeek, Today, TestContext.Current.CancellationToken);
        Assert.Equal([new MemberScore(lea.Id, 4, 0), new MemberScore(tom.Id, 8, 2)], scores);
    }

    [Fact]
    public async Task GetWeeklySeriesAsync_GivesTheLastFiveWeeksLikeTheOriginalPanda()
    {
        using var household = await TestHousehold.CreateAsync();
        var (lea, tom) = await AddThreeWeeksAsync(household);

        var series = await household.Stats.GetWeeklySeriesAsync(CurrentWeek, 5, TestContext.Current.CancellationToken);

        Assert.Equal(
            [new DateOnly(2026, 11, 23), new DateOnly(2026, 11, 30), new DateOnly(2026, 12, 7), new DateOnly(2026, 12, 14), Monday],
            series.Select(week => week.Week.Start));
        Assert.Equal([0, 0, 8, 10, 4], series.Select(week => week.For(lea.Id)));
        Assert.Equal([0, 0, 3, 8, 8], series.Select(week => week.For(tom.Id)));
    }

    [Fact]
    public async Task GetCumulativeSeriesAsync_AddsEverythingDoneBeforeEachWeekEnds()
    {
        using var household = await TestHousehold.CreateAsync();
        var (lea, tom) = await AddThreeWeeksAsync(household);

        var series = await household.Stats.GetCumulativeSeriesAsync(CurrentWeek, 5, TestContext.Current.CancellationToken);

        Assert.Equal([0, 0, 8, 18, 22], series.Select(week => week.For(lea.Id)));
        Assert.Equal([0, 0, 3, 11, 19], series.Select(week => week.For(tom.Id)));
    }

    [Fact]
    public async Task GetCumulativeSeriesAsync_CountsWhatWasDoneBeforeTheFirstWeekShown()
    {
        using var household = await TestHousehold.CreateAsync();
        var (lea, tom) = await AddThreeWeeksAsync(household);

        var series = await household.Stats.GetCumulativeSeriesAsync(CurrentWeek, 2, TestContext.Current.CancellationToken);

        Assert.Equal([18, 22], series.Select(week => week.For(lea.Id)));
        Assert.Equal([11, 19], series.Select(week => week.For(tom.Id)));
    }

    [Fact]
    public async Task GetCategoryPointsAsync_SplitsThePeriodByCategoryInBoardOrder()
    {
        using var household = await TestHousehold.CreateAsync();
        var (lea, tom) = await AddThreeWeeksAsync(household);

        var categories = await household.Stats.GetCategoryPointsAsync(CurrentWeek.Start, CurrentWeek.End, TestContext.Current.CancellationToken);

        Assert.Equal(["kitchen", "shopping"], categories.Select(category => category.CategoryId));
        Assert.Equal(4, categories[0].For(lea.Id));
        Assert.Equal(2, categories[0].For(tom.Id));
        Assert.Equal(6, categories[0].Total);
        Assert.Equal(0, categories[1].For(lea.Id));
        Assert.Equal(6, categories[1].For(tom.Id));
    }

    [Fact]
    public async Task GetWinStreakAsync_CountsTheWeeksWonInARowBeforeTheCurrentOne()
    {
        using var household = await TestHousehold.CreateAsync();
        var (lea, _) = await AddThreeWeeksAsync(household);

        var streak = await household.Stats.GetWinStreakAsync(CurrentWeek, TestContext.Current.CancellationToken);

        Assert.Equal(new WinStreak(lea.Id, 2), streak);
    }

    [Fact]
    public async Task GetWinStreakAsync_StopsAtATie()
    {
        using var household = await TestHousehold.CreateAsync();
        var (lea, tom) = await AddThreeWeeksAsync(household);
        await household.TickOnAsync(tom, "kitchen.fridge", Monday.AddDays(-14));

        var streak = await household.Stats.GetWinStreakAsync(CurrentWeek, TestContext.Current.CancellationToken);

        Assert.Equal(new WinStreak(lea.Id, 1), streak);
    }

    [Fact]
    public async Task GetWinStreakAsync_WhenLastWeekHadNoWinner_IsEmpty()
    {
        using var household = await TestHousehold.CreateAsync();
        var lea = await household.Members.AddAsync("Léa", cancellationToken: TestContext.Current.CancellationToken);
        await household.Members.AddAsync("Tom", cancellationToken: TestContext.Current.CancellationToken);
        await household.TickOnAsync(lea, "home.mopping", Monday.AddDays(-14));
        await household.TickOnAsync(lea, "home.mopping", Monday);

        Assert.Null(await household.Stats.GetWinStreakAsync(CurrentWeek, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Stats_LeaveOutAMemberWhoLeftTheHousehold()
    {
        using var household = await TestHousehold.CreateAsync();
        var (lea, tom) = await AddThreeWeeksAsync(household);

        await household.Members.RemoveAsync(tom.Id, TestContext.Current.CancellationToken);

        var scores = await household.Stats.GetWeekScoresAsync(CurrentWeek, Today, TestContext.Current.CancellationToken);
        var series = await household.Stats.GetWeeklySeriesAsync(CurrentWeek, 1, TestContext.Current.CancellationToken);
        Assert.Equal([new MemberScore(lea.Id, 4, 0)], scores);
        Assert.Equal([lea.Id], series[0].Points.Keys);
    }

    [Theory]
    [InlineData(10, 4, "a", 6)]
    [InlineData(4, 10, "b", 6)]
    [InlineData(7, 7, null, 0)]
    [InlineData(0, 0, null, 0)]
    public void WeekStanding_NamesTheLeaderAndTheGap(int first, int second, string? leader, int gap)
    {
        var standing = WeekStanding.From([new MemberScore("a", first, 0), new MemberScore("b", second, 0)]);

        Assert.Equal(new WeekStanding(leader, gap), standing);
    }

    private static async Task<(Member Lea, Member Tom)> AddThreeWeeksAsync(TestHousehold household)
    {
        var lea = await household.Members.AddAsync("Léa", cancellationToken: TestContext.Current.CancellationToken);
        var tom = await household.Members.AddAsync("Tom", cancellationToken: TestContext.Current.CancellationToken);

        await household.TickOnAsync(lea, "home.mopping", Monday.AddDays(-14));
        await household.TickOnAsync(tom, "kitchen.dishes", Monday.AddDays(-13));

        await household.TickOnAsync(lea, "kitchen.fridge", Monday.AddDays(-7));
        await household.TickOnAsync(lea, "home.vacuuming", Monday.AddDays(-1), hour: 23);
        await household.TickOnAsync(tom, "home.mopping", Monday.AddDays(-5));

        await household.TickOnAsync(lea, "kitchen.dishwasher", Monday, hour: 0);
        await household.TickOnAsync(tom, "shopping.big", Monday.AddDays(1));
        await household.TickOnAsync(tom, "kitchen.meal", Today);

        return (lea, tom);
    }
}
