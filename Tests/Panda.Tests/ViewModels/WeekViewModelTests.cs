using Panda.Core.Localization;

namespace Panda.Tests.ViewModels;

[Collection(TestApp.Collection)]
public sealed class WeekViewModelTests
{
    private const string Mopping = "home.mopping";

    private static readonly DateOnly Wednesday = TestHousehold.Monday.AddDays(2);

    [Fact]
    public async Task RefreshAsync_GroupsTheTicksByDayWithTheLatestDayFirst()
    {
        using var app = await TestApp.CreateAsync();
        var mopping = await app.FindChoreAsync(Mopping);
        await app.Household.TickOnAsync(app.Lea, Mopping, TestHousehold.Monday, hour: 9);
        await app.Household.TickOnAsync(app.Tom, Mopping, Wednesday, hour: 8);
        await app.Household.TickOnAsync(app.Lea, Mopping, Wednesday, hour: 10);

        await app.Week.RefreshAsync(TestContext.Current.CancellationToken);

        Assert.Equal(Strings.Week_Title_Current, app.Week.Title);
        Assert.False(app.Week.IsEmpty);
        Assert.False(app.Week.IsPast);
        Assert.Equal(["Mercredi 23 décembre", "Lundi 21 décembre"], app.Week.Days.Select(day => day.Title));
        Assert.Equal(TextFormat.Points(mopping.Points * 2), app.Week.Days[0].PointsText);
        Assert.Equal(2, app.Week.Days[0].Ticks.Count);
        Assert.Equal(["Tous", "Léa", "Tom"], app.Week.Filters.Select(filter => filter.Name));
        Assert.True(app.Week.Filters[0].IsSelected);
        Assert.Equal([TextFormat.Points(mopping.Points * 2), TextFormat.Points(mopping.Points)], app.Week.Totals.Select(total => total.PointsText));

        var tick = app.Week.Days[1].Ticks[0];
        Assert.Equal(mopping.Name, tick.ChoreName);
        Assert.Equal("Léa", tick.MemberName);
        Assert.Equal("home", tick.Icon);
        Assert.Equal("09:00", tick.Time);
        Assert.False(tick.HasComment);
    }

    [Fact]
    public async Task SelectFilterCommand_ShowsOnlyTheTicksOfThatMember()
    {
        using var app = await TestApp.CreateAsync();
        await app.Household.TickOnAsync(app.Lea, Mopping, TestHousehold.Monday);
        await app.Household.TickOnAsync(app.Tom, Mopping, Wednesday);
        await app.Week.RefreshAsync(TestContext.Current.CancellationToken);

        await app.Week.SelectFilterCommand.ExecuteAsync(app.Week.Filters.Single(filter => filter.MemberId == app.Tom.Id));

        var tick = Assert.Single(Assert.Single(app.Week.Days).Ticks);
        Assert.Equal("Tom", tick.MemberName);
        Assert.True(app.Week.Filters.Single(filter => filter.MemberId == app.Tom.Id).IsSelected);
        Assert.Equal(2, app.Week.Totals.Count);
    }

    [Fact]
    public async Task PreviousCommand_ShowsEarlierWeeksAndNextCommandStopsAtTheCurrentWeek()
    {
        using var app = await TestApp.CreateAsync();
        await app.Household.TickOnAsync(app.Lea, Mopping, TestHousehold.Monday.AddDays(-7));
        app.Household.Clock.Set(new DateTimeOffset(Wednesday.ToDateTime(new TimeOnly(10, 0)), TimeSpan.Zero));
        await app.Week.RefreshAsync(TestContext.Current.CancellationToken);

        Assert.True(app.Week.IsEmpty);
        Assert.Equal(Strings.Week_Empty_Current, app.Week.EmptyText);
        Assert.False(app.Week.NextCommand.CanExecute(null));

        await app.Week.PreviousCommand.ExecuteAsync(null);

        Assert.Equal(Strings.Week_Title_Previous, app.Week.Title);
        Assert.Equal("du lundi 14 au dimanche 20 décembre", app.Week.Dates);
        Assert.True(app.Week.IsPast);
        Assert.False(app.Week.IsEmpty);
        Assert.True(app.Week.NextCommand.CanExecute(null));

        await app.Week.PreviousCommand.ExecuteAsync(null);

        Assert.Equal(Strings.Week_Title_Past, app.Week.Title);
        Assert.Equal(Strings.Week_Empty_Past, app.Week.EmptyText);

        await app.Week.ShowCurrentCommand.ExecuteAsync(null);

        Assert.Equal(Strings.Week_Title_Current, app.Week.Title);
        Assert.False(app.Week.IsPast);
    }

    [Fact]
    public async Task RemoveCommand_RemovesTheTickFromTheWeek()
    {
        using var app = await TestApp.CreateAsync();
        await app.Household.TickOnAsync(app.Lea, Mopping, TestHousehold.Monday);
        await app.Household.TickOnAsync(app.Tom, Mopping, Wednesday);
        await app.Week.RefreshAsync(TestContext.Current.CancellationToken);

        await app.Week.RemoveCommand.ExecuteAsync(app.Week.Days[0].Ticks[0]);

        Assert.Equal("Lundi 21 décembre", Assert.Single(app.Week.Days).Title);
        Assert.Equal(TextFormat.Points(0), app.Week.Totals[1].PointsText);
    }

    [Fact]
    public async Task RefreshAsync_ShowsTheCommentOfAnOldTick()
    {
        using var app = await TestApp.CreateAsync();
        await app.Household.Ticks.AddAsync(app.Lea.Id, Mopping, TestContext.Current.CancellationToken);
        await app.Household.Database.ExecuteAsync("UPDATE ticks SET comment = 'Toute la maison';");

        await app.Week.RefreshAsync(TestContext.Current.CancellationToken);

        var tick = Assert.Single(Assert.Single(app.Week.Days).Ticks);
        Assert.True(tick.HasComment);
        Assert.Equal("Toute la maison", tick.Comment);
    }
}
