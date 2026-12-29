using Panda.Core.Configuration;
using Panda.Core.Household;
using Panda.Core.Localization;
using Panda.Core.ViewModels;

namespace Panda.Tests.ViewModels;

[Collection(TestApp.Collection)]
public sealed class WelcomeAndMainViewModelTests
{
    [Fact]
    public async Task InitializeAsync_WithoutAnyMember_ShowsTheWelcomeScreen()
    {
        using var app = await TestApp.CreateAsync(withMembers: false);

        await app.Main.InitializeAsync(TestContext.Current.CancellationToken);

        Assert.True(app.Main.IsWelcomeVisible);
        Assert.Equal(["outdoors", "children", "pets", "paperwork", "sport"], app.Welcome.OptionalCategories.Select(category => category.Id));
        Assert.All(app.Welcome.OptionalCategories, category => Assert.False(category.IsSelected));
        Assert.False(app.Welcome.StartCommand.CanExecute(null));
        Assert.True(app.Welcome.First.Colors.Single(color => color.Key == MemberColors.Mandarin).IsTaken);
    }

    [Fact]
    public async Task StartCommand_CreatesTheTwoProfilesAndOpensTheHomeScreen()
    {
        using var app = await TestApp.CreateAsync(withMembers: false);
        await app.Main.InitializeAsync(TestContext.Current.CancellationToken);
        app.Welcome.First.Name = "Léa";
        app.Welcome.Second.Name = "Tom";
        app.Welcome.Second.ChooseColorCommand.Execute(app.Welcome.Second.Colors.Single(color => color.Key == MemberColors.Lilac));
        app.Welcome.OptionalCategories.Single(category => category.Id == "pets").ToggleCommand.Execute(null);

        Assert.True(app.Welcome.StartCommand.CanExecute(null));
        await app.Welcome.StartCommand.ExecuteAsync(null);
        await TestApp.WaitForAsync(() => !app.Main.IsWelcomeVisible);

        Assert.Equal(AppScreen.Home, app.Main.Screen);
        Assert.Equal("Léa", app.Home.Left?.Name);
        Assert.Equal("Tom", app.Home.Right?.Name);
        Assert.True(app.Home.Left?.IsActive);
        Assert.Equal(MemberColors.Find(MemberColors.Lilac).Main, app.Home.Right?.Main);
        Assert.Equal(7, app.Home.Categories.Count);
        Assert.Contains(app.Home.Categories, category => category.Id == "pets");
    }

    [Fact]
    public async Task StartCommand_WithTwiceTheSameName_AsksForDifferentNames()
    {
        using var app = await TestApp.CreateAsync(withMembers: false);
        await app.Main.InitializeAsync(TestContext.Current.CancellationToken);
        app.Welcome.First.Name = "Léa";
        app.Welcome.Second.Name = " léa ";

        await app.Welcome.StartCommand.ExecuteAsync(null);

        Assert.Equal(Strings.Welcome_Error_SameName, app.Welcome.Error);
        Assert.True(app.Main.IsWelcomeVisible);
        Assert.Empty(await app.Household.Members.GetAllAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task InitializeAsync_WithMembers_OpensTheHomeScreenDirectly()
    {
        using var app = await TestApp.CreateAsync();

        await app.Main.InitializeAsync(TestContext.Current.CancellationToken);

        Assert.False(app.Main.IsWelcomeVisible);
        Assert.Equal(AppScreen.Home, app.Main.Screen);
        Assert.Equal("Léa", app.Home.Left?.Name);
    }

    [Fact]
    public async Task NavigateCommand_LoadsTheScreenItOpens()
    {
        using var app = await TestApp.CreateAsync();
        await app.Main.InitializeAsync(TestContext.Current.CancellationToken);

        await app.Main.NavigateCommand.ExecuteAsync(AppScreen.Week);
        Assert.Equal(AppScreen.Week, app.Main.Screen);
        Assert.Equal(3, app.Week.Filters.Count);

        await app.Main.NavigateCommand.ExecuteAsync(AppScreen.Ranking);
        Assert.Equal(5, app.Ranking.Labels.Count);

        await app.Main.NavigateCommand.ExecuteAsync(AppScreen.Household);
        Assert.Equal(2, app.Settings.Members.Count);
    }

    [Fact]
    public async Task Screen_WhenItChangesWithoutTheCommand_LoadsThatScreenToo()
    {
        using var app = await TestApp.CreateAsync();
        await app.Main.InitializeAsync(TestContext.Current.CancellationToken);

        app.Main.Screen = AppScreen.Household;

        await TestApp.WaitForAsync(() => app.Settings.Members.Count == 2 && app.Settings.Categories.Count == 11);
    }

    [Fact]
    public async Task Panels_OpenOneAtATimeAndClose()
    {
        using var app = await TestApp.CreateAsync();
        await app.Main.InitializeAsync(TestContext.Current.CancellationToken);

        app.Main.OpenSettingsCommand.Execute(null);
        Assert.True(app.Main.IsSettingsVisible);

        app.Main.OpenAboutCommand.Execute(null);
        Assert.True(app.Main.IsAboutVisible);
        Assert.False(app.Main.IsSettingsVisible);

        app.Main.ClosePanelCommand.Execute(null);
        Assert.False(app.Main.IsAboutVisible);
        Assert.False(app.Main.IsSettingsVisible);
    }

    [Fact]
    public async Task Settings_StayClosedDuringTheWelcome()
    {
        using var app = await TestApp.CreateAsync(withMembers: false);
        await app.Main.InitializeAsync(TestContext.Current.CancellationToken);

        app.Main.OpenSettingsCommand.Execute(null);
        app.Main.OpenAboutCommand.Execute(null);

        Assert.False(app.Main.IsSettingsVisible);
        Assert.True(app.Main.IsAboutVisible);
    }

    [Fact]
    public async Task About_ShowsTheAppDetailsAndOpensTheDataFolder()
    {
        using var app = await TestApp.CreateAsync();

        Assert.Equal("1.2.3", app.About.Version);
        Assert.Equal("Auteur", app.About.Author);

        app.About.OpenDataDirectoryCommand.Execute(null);

        Assert.Equal([app.About.DataDirectory], app.Launcher.Opened);
    }

    [Fact]
    public async Task Preferences_OfferSixLanguages()
    {
        using var app = await TestApp.CreateAsync();

        Assert.Equal(["fr", "en", "es", "pt", "de", "it"], app.Preferences.Languages.Select(language => language.Code));
    }

    [Fact]
    public async Task Preferences_SaveEachChange()
    {
        using var app = await TestApp.CreateAsync();
        var savesBefore = app.Store.SaveCount;

        app.Preferences.ToggleThemeCommand.Execute(null);
        app.Preferences.Sounds = false;
        app.Preferences.Animations = false;

        Assert.Equal(AppThemes.Dark, app.Store.Settings.Theme);
        Assert.False(app.Store.Settings.Sounds);
        Assert.False(app.Store.Settings.Animations);
        Assert.Equal(3, app.Store.SaveCount - savesBefore);
    }

    [Fact]
    public async Task Preferences_ChangingTheLanguage_TranslatesTheTexts()
    {
        using var app = await TestApp.CreateAsync();

        try
        {
            app.Preferences.Language = AppLanguages.FromCode(AppLanguages.English);
            await app.Home.RefreshAsync(TestContext.Current.CancellationToken);

            Assert.Equal(AppLanguages.English, app.Store.Settings.Language);
            Assert.Equal("Home", app.Home.Categories[0].Name);
            Assert.Equal("Monday December 21 to Sunday 27", app.Home.Dates);
            Assert.Equal("A new week begins!", app.Home.Standing);
            Assert.Equal("0 points", TextFormat.Points(0));
        }
        finally
        {
            TextFormat.Use(AppLanguages.FromCode(AppLanguages.French));
        }
    }
}
