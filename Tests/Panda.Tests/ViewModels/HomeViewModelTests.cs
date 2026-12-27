using Panda.Core.Localization;
using Panda.Core.Sounds;
using Panda.Core.ViewModels;
using Panda.Core.Weeks;
using Panda.Tests.Sync;

namespace Panda.Tests.ViewModels;

[Collection(TestApp.Collection)]
public sealed class HomeViewModelTests
{
    private const string Mopping = "home.mopping";

    [Fact]
    public async Task RefreshAsync_ShowsBothPlayersAndTheVisibleCategories()
    {
        using var app = await TestApp.CreateAsync();

        await app.Home.RefreshAsync(TestContext.Current.CancellationToken);

        Assert.Equal("Léa", app.Home.Left?.Name);
        Assert.Equal("Tom", app.Home.Right?.Name);
        Assert.True(app.Home.Left?.IsActive);
        Assert.False(app.Home.Right?.IsActive);
        Assert.Equal(6, app.Home.Categories.Count);
        Assert.Same(app.Home.Categories[0], app.Home.SelectedCategory);
        Assert.True(app.Home.Categories[0].IsSelected);
        Assert.Equal(Strings.Home_Standing_Start, app.Home.Standing);
        Assert.Equal(0.5, app.Home.LeftShare);
        Assert.Equal("du lundi 21 au dimanche 27 décembre", app.Home.Dates);
        Assert.False(app.Home.IsCelebrationVisible);
    }

    [Fact]
    public async Task TickCommand_GivesThePointsToTheActivePlayerAndAnnouncesIt()
    {
        using var app = await TestApp.CreateAsync();
        await app.Home.RefreshAsync(TestContext.Current.CancellationToken);
        var chore = app.Home.SelectedCategory!.Chores[0];
        TickedEventArgs? ticked = null;
        app.Home.Ticked += (_, e) => ticked = e;

        await app.Home.TickCommand.ExecuteAsync(chore);

        Assert.Equal(chore.Points, app.Home.Left!.Points);
        Assert.Equal(0, app.Home.Right!.Points);
        Assert.True(app.Home.Left.IsLeader);
        Assert.Equal(PandaMood.Delighted, app.Home.Left.Mood);
        Assert.Equal(1, app.Home.LeftShare);
        Assert.True(app.Home.IsToastVisible);
        Assert.Equal(chore.Name, app.Home.ToastTitle);
        Assert.Equal($"+{chore.Points} pour Léa", app.Home.ToastDetail);
        Assert.Equal(TextFormat.Fill(TextFormat.IsSingular(chore.Points) ? Strings.Home_Standing_Lead_One : Strings.Home_Standing_Lead_Other, "Léa", chore.Points), app.Home.Standing);
        Assert.Equal([SoundEffect.Lead], app.Sounds.Played);
        Assert.NotNull(ticked);
        Assert.True(ticked.LeadChanged);
        Assert.Equal(app.Lea.Id, ticked.MemberId);
        Assert.Equal(chore.Points, ticked.Points);
    }

    [Fact]
    public async Task TickCommand_WhenTheLeaderDoesNotChange_PlaysTheSoundOfTheTick()
    {
        using var app = await TestApp.CreateAsync();
        await app.Home.RefreshAsync(TestContext.Current.CancellationToken);
        var chores = app.Home.SelectedCategory!.Chores;
        var small = chores.First(chore => chore.Points < 5);
        var big = chores.First(chore => chore.Points >= 5);

        await app.Home.TickCommand.ExecuteAsync(small);
        await app.Home.TickCommand.ExecuteAsync(small);
        await app.Home.TickCommand.ExecuteAsync(big);

        Assert.Equal([SoundEffect.Lead, SoundEffect.Tick, SoundEffect.BigTick], app.Sounds.Played);
        Assert.Equal((small.Points * 2) + big.Points, app.Home.Left!.Points);
    }

    [Fact]
    public async Task UndoCommand_RemovesTheLastTick()
    {
        using var app = await TestApp.CreateAsync();
        await app.Home.RefreshAsync(TestContext.Current.CancellationToken);
        await app.Home.TickCommand.ExecuteAsync(app.Home.SelectedCategory!.Chores[0]);

        await app.Home.UndoCommand.ExecuteAsync(null);

        Assert.Equal(0, app.Home.Left!.Points);
        Assert.False(app.Home.IsToastVisible);
        Assert.Equal(Strings.Home_Standing_Start, app.Home.Standing);
        Assert.Equal(SoundEffect.Undo, app.Sounds.Played[^1]);
        Assert.Empty(await app.Household.Ticks.GetWeekAsync(Week.Of(TestHousehold.Monday), AppLanguages.French, cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task SelectPlayerCommand_ChangesWhoTicksAndRemembersIt()
    {
        using var app = await TestApp.CreateAsync();
        await app.Home.RefreshAsync(TestContext.Current.CancellationToken);
        var chore = app.Home.SelectedCategory!.Chores[0];

        app.Home.SelectPlayerCommand.Execute(app.Home.Right);
        await app.Home.TickCommand.ExecuteAsync(chore);

        Assert.True(app.Home.Right!.IsActive);
        Assert.False(app.Home.Left!.IsActive);
        Assert.Equal(chore.Points, app.Home.Right.Points);
        Assert.Equal(0, app.Home.Left.Points);
        Assert.Equal(app.Tom.Id, app.Store.Settings.ActiveMemberId);
        Assert.Contains("Tom", app.Home.Hint, StringComparison.Ordinal);
        Assert.Contains("Tom", app.Home.TouchHint, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SharedHousehold_KeepsMeOnTheLeftAndTicksOnlyForMe()
    {
        await using var server = await LocalServer.StartAsync();
        using var app = await TestApp.CreateAsync(server: server.CreateClient());
        var cancellationToken = TestContext.Current.CancellationToken;
        app.Session.SetActive(app.Tom.Id);
        await app.Home.RefreshAsync(cancellationToken);
        Assert.Equal("Léa", app.Home.Left?.Name);
        Assert.True(app.Home.CanSwitchPlayer);

        using var invitation = await app.Sync.InviteAsync(cancellationToken);
        await app.Home.RefreshAsync(cancellationToken);

        Assert.Equal("Tom", app.Home.Left?.Name);
        Assert.Equal("Léa", app.Home.Right?.Name);
        Assert.True(app.Home.Left!.IsActive);
        Assert.False(app.Home.CanSwitchPlayer);

        app.Home.SelectPlayerCommand.Execute(app.Home.Right);
        await app.Home.TickCommand.ExecuteAsync(app.Home.SelectedCategory!.Chores[0]);

        Assert.Equal(app.Tom.Id, app.Session.ActiveMemberId);
        Assert.True(app.Home.Left.Points > 0);
        Assert.Equal(0, app.Home.Right!.Points);

        await app.Week.RefreshAsync(cancellationToken);
        Assert.Equal("Tom", app.Week.Totals[0].Name);

        app.Session.SetActive(app.Lea.Id);
        await app.Home.RefreshAsync(cancellationToken);
        Assert.Equal("Léa", app.Home.Left?.Name);
    }
    [Fact]
    public async Task SelectCategoryCommand_ShowsTheChoresOfThatCategoryAndKeepsItAfterARefresh()
    {
        using var app = await TestApp.CreateAsync();
        await app.Home.RefreshAsync(TestContext.Current.CancellationToken);
        var kitchen = app.Home.Categories.Single(category => category.Id == "kitchen");

        app.Home.SelectCategoryCommand.Execute(kitchen);
        await app.Home.RefreshAsync(TestContext.Current.CancellationToken);

        Assert.Equal("kitchen", app.Home.SelectedCategory?.Id);
        Assert.Single(app.Home.Categories, category => category.IsSelected);
    }

    [Fact]
    public async Task RefreshAsync_WhenAPlayerIsFarBehind_MotivatesThatPlayer()
    {
        using var app = await TestApp.CreateAsync();
        await app.Household.TickOnAsync(app.Lea, Mopping, TestHousehold.Monday);
        await app.Household.TickOnAsync(app.Lea, Mopping, TestHousehold.Monday.AddDays(1));

        await app.Home.RefreshAsync(TestContext.Current.CancellationToken);

        Assert.Equal(PandaMood.Delighted, app.Home.Left!.Mood);
        Assert.Equal(PandaMood.Motivated, app.Home.Right!.Mood);
    }

    [Fact]
    public async Task RefreshAsync_OnANewWeek_CelebratesTheWinnerOfLastWeekOnlyOnce()
    {
        using var app = await TestApp.CreateAsync();
        var mopping = await app.FindChoreAsync(Mopping);
        var lastMonday = TestHousehold.Monday.AddDays(-7);
        await app.Household.TickOnAsync(app.Tom, Mopping, lastMonday);
        await app.Household.TickOnAsync(app.Tom, Mopping, lastMonday.AddDays(2));
        await app.Household.TickOnAsync(app.Lea, Mopping, lastMonday.AddDays(3));
        app.Household.Clock.Set(new DateTimeOffset(TestHousehold.Monday.ToDateTime(new TimeOnly(9, 0)), TimeSpan.Zero));

        await app.Home.RefreshAsync(TestContext.Current.CancellationToken);

        Assert.True(app.Home.IsCelebrationVisible);
        Assert.Equal("Tom", app.Home.Champion?.Name);
        Assert.Equal("Tom a gagné la semaine dernière !", app.Home.CelebrationTitle);
        Assert.Equal($"{mopping.Points * 2} à {mopping.Points}", app.Home.CelebrationScore);
        Assert.Equal(SoundEffect.Celebration, Assert.Single(app.Sounds.Played));

        app.Home.DismissCelebrationCommand.Execute(null);
        await app.Home.RefreshAsync(TestContext.Current.CancellationToken);

        Assert.False(app.Home.IsCelebrationVisible);
        Assert.Equal("2026-12-14", app.Store.Settings.CelebratedWeek);
        Assert.Single(app.Sounds.Played);
    }

    [Fact]
    public async Task RefreshAsync_AfterATie_DoesNotCelebrate()
    {
        using var app = await TestApp.CreateAsync();
        var lastMonday = TestHousehold.Monday.AddDays(-7);
        await app.Household.TickOnAsync(app.Tom, Mopping, lastMonday);
        await app.Household.TickOnAsync(app.Lea, Mopping, lastMonday);
        app.Household.Clock.Set(new DateTimeOffset(TestHousehold.Monday.ToDateTime(new TimeOnly(9, 0)), TimeSpan.Zero));

        await app.Home.RefreshAsync(TestContext.Current.CancellationToken);

        Assert.False(app.Home.IsCelebrationVisible);
        Assert.Equal(Strings.Home_Standing_Start, app.Home.Standing);
    }
}
