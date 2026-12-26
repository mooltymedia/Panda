using Panda.Core.Localization;

namespace Panda.Tests.ViewModels;

[Collection(TestApp.Collection)]
public sealed class RankingViewModelTests
{
    private const string Mopping = "home.mopping";
    private const string Dishes = "kitchen.dishes";

    [Fact]
    public async Task RefreshAsync_BuildsTheSeriesOfTheLastFiveWeeks()
    {
        using var app = await TestApp.CreateAsync();
        var mopping = await app.FindChoreAsync(Mopping);
        await AddHistoryAsync(app);

        await app.Ranking.RefreshAsync(TestContext.Current.CancellationToken);

        Assert.Equal(["23/11", "30/11", "07/12", "14/12", "21/12"], app.Ranking.Labels);
        Assert.Equal(["Léa", "Tom"], app.Ranking.WeeklySeries.Select(series => series.Name));
        Assert.Equal([0, 0, 0, mopping.Points * 2, mopping.Points], app.Ranking.WeeklySeries[0].Values);
        Assert.Equal([0, 0, 0, mopping.Points, 0], app.Ranking.WeeklySeries[1].Values);
        Assert.Equal([0, 0, 0, mopping.Points * 2, mopping.Points * 3], app.Ranking.CumulativeSeries[0].Values);
        Assert.Equal([TextFormat.Points(mopping.Points * 3), TextFormat.Points(mopping.Points)], app.Ranking.Totals.Select(total => total.PointsText));
        Assert.Equal([true, false, false], app.Ranking.Periods.Select(period => period.IsSelected));
    }

    [Fact]
    public async Task RefreshAsync_NamesTheWinnerOfLastWeek()
    {
        using var app = await TestApp.CreateAsync();
        var mopping = await app.FindChoreAsync(Mopping);
        await AddHistoryAsync(app);

        await app.Ranking.RefreshAsync(TestContext.Current.CancellationToken);

        Assert.Equal("Léa", app.Ranking.Champion?.Name);
        Assert.Equal("Léa a gagné la semaine dernière", app.Ranking.LastWeekTitle);
        Assert.Equal($"Léa {mopping.Points * 2}  ·  Tom {mopping.Points}", app.Ranking.LastWeekScore);
        Assert.Equal(string.Empty, app.Ranking.StreakText);
    }

    [Fact]
    public async Task RefreshAsync_WithoutAnyTick_SaysThatNoWeekIsFinished()
    {
        using var app = await TestApp.CreateAsync();

        await app.Ranking.RefreshAsync(TestContext.Current.CancellationToken);

        Assert.Null(app.Ranking.Champion);
        Assert.Equal(Strings.Ranking_LastWeek_None, app.Ranking.LastWeekTitle);
        Assert.Equal(string.Empty, app.Ranking.LastWeekScore);
        Assert.False(app.Ranking.HasCategories);
    }

    [Fact]
    public async Task RefreshAsync_SharesEachCategoryBetweenTheTwoMembers()
    {
        using var app = await TestApp.CreateAsync();
        var mopping = await app.FindChoreAsync(Mopping);
        var dishes = await app.FindChoreAsync(Dishes);
        await AddHistoryAsync(app);
        await app.Household.TickOnAsync(app.Tom, Dishes, TestHousehold.Monday);

        await app.Ranking.RefreshAsync(TestContext.Current.CancellationToken);

        Assert.True(app.Ranking.HasCategories);
        Assert.Equal(["Maison", "Cuisine"], app.Ranking.Categories.Select(category => category.Name));
        Assert.Equal((mopping.Points * 3).ToString(TextFormat.Culture), app.Ranking.Categories[0].LeftText);
        Assert.Equal(0.75, app.Ranking.Categories[0].LeftShare);
        Assert.Equal(dishes.Points.ToString(TextFormat.Culture), app.Ranking.Categories[1].RightText);
        Assert.Equal(0, app.Ranking.Categories[1].LeftShare);
    }

    [Fact]
    public async Task SelectPeriodCommand_ShowsThirteenWeeks()
    {
        using var app = await TestApp.CreateAsync();
        await AddHistoryAsync(app);
        await app.Ranking.RefreshAsync(TestContext.Current.CancellationToken);

        await app.Ranking.SelectPeriodCommand.ExecuteAsync(app.Ranking.Periods[1]);

        Assert.Equal(13, app.Ranking.Labels.Count);
        Assert.Equal(13, app.Ranking.WeeklySeries[0].Values.Count);
        Assert.Equal([false, true, false], app.Ranking.Periods.Select(period => period.IsSelected));
    }

    private static async Task AddHistoryAsync(TestApp app)
    {
        var lastMonday = TestHousehold.Monday.AddDays(-7);
        await app.Household.TickOnAsync(app.Lea, Mopping, lastMonday);
        await app.Household.TickOnAsync(app.Lea, Mopping, lastMonday.AddDays(3));
        await app.Household.TickOnAsync(app.Tom, Mopping, lastMonday.AddDays(1));
        await app.Household.TickOnAsync(app.Lea, Mopping, TestHousehold.Monday);
        app.Household.Clock.Set(new DateTimeOffset(TestHousehold.Monday.AddDays(2).ToDateTime(new TimeOnly(10, 0)), TimeSpan.Zero));
    }
}
