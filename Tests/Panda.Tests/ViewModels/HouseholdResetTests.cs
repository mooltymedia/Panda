using Panda.Core.Cloud;
using Panda.Core.Household;
using Panda.Core.Localization;
using Panda.Core.ViewModels;
using Panda.Tests.Sync;

namespace Panda.Tests.ViewModels;

[Collection(TestApp.Collection)]
public sealed class HouseholdResetTests : IDisposable
{
    private const string Mopping = "home.mopping";

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "panda-tests", $"remise-{Guid.NewGuid():N}");

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ErasePoints_KeepsTheNamesAndTheChores()
    {
        CloudBackup? copies = null;
        using var app = await CreateAsync(copy => copies = copy);
        var chores = await CountAsync(app, "chores");
        await app.Main.NavigateCommand.ExecuteAsync(AppScreen.Household);

        app.Settings.AskResetCommand.Execute(null);
        Assert.True(app.Main.IsConfirming);
        Assert.Equal(Strings.Reset_Question, app.Settings.ResetText);
        app.Main.ClosePanelCommand.Execute(null);
        Assert.False(app.Settings.IsResetAsked);
        await app.Settings.ErasePointsCommand.ExecuteAsync(null);
        Assert.Equal(2, await CountAsync(app, "ticks"));

        app.Settings.AskResetCommand.Execute(null);
        await app.Settings.ErasePointsCommand.ExecuteAsync(null);
        await TestApp.WaitForAsync(() => app.Main.Screen == AppScreen.Home);

        Assert.Equal(0, await CountAsync(app, "ticks"));
        Assert.Equal(chores, await CountAsync(app, "chores"));
        Assert.Equal(["Léa", "Tom"], app.Session.Members.Select(member => member.Name));
        Assert.False(app.Main.IsWelcomeVisible);
        Assert.False(app.Settings.IsResetAsked);
        Assert.Equal(0, copies!.FindOwn()!.TickCount);
        Assert.Contains(
            Directory.GetFiles(app.Household.Database.BackupsDirectory),
            file => file.Contains(HouseholdReset.BeforeResetLabel, StringComparison.Ordinal));
    }

    [Fact]
    public async Task EraseHousehold_ReturnsToAnEmptyWelcomeWithoutTheOldCopy()
    {
        CloudBackup? copies = null;
        using var app = await CreateAsync(copy => copies = copy);
        await app.Household.Chores.AddChoreAsync("home", "Repassage du dimanche", 4, CancellationToken);
        app.Welcome.First.Name = "Léa";
        await copies!.SaveAsync(CancellationToken);
        Assert.NotNull(copies.FindOwn());
        await app.Main.NavigateCommand.ExecuteAsync(AppScreen.Household);

        app.Settings.AskResetCommand.Execute(null);
        await app.Settings.EraseHouseholdCommand.ExecuteAsync(null);
        await TestApp.WaitForAsync(() => app.Main.IsWelcomeVisible);

        Assert.Equal(0, await CountAsync(app, "ticks"));
        Assert.Equal(0, await CountAsync(app, "members"));
        Assert.Equal(0, await CountAsync(app, "chores WHERE is_custom = 1"));
        Assert.True(await CountAsync(app, "chores") > 0);
        Assert.Null(copies.FindOwn());
        Assert.False(app.Welcome.Backup.HasOffer);
        Assert.Equal(string.Empty, app.Welcome.First.Name);
        Assert.Equal(string.Empty, app.Store.Settings.ActiveMemberId);

        app.Welcome.First.Name = "Zoé";
        app.Welcome.Second.Name = "Max";
        await app.Welcome.StartCommand.ExecuteAsync(null);
        await TestApp.WaitForAsync(() => !app.Main.IsWelcomeVisible);
        Assert.Equal(["Zoé", "Max"], app.Session.Members.Select(member => member.Name));
        Assert.Equal("Zoé", app.Session.ActiveMember?.Name);
    }

    [Fact]
    public async Task ASharedHousehold_CannotBeResetUntilItIsLeft()
    {
        await using var server = await LocalServer.StartAsync();
        using var app = await CreateAsync(_ => { }, server);
        await app.Sync.ShareAsync(CancellationToken);
        app.Sharing.Refresh();

        app.Settings.AskResetCommand.Execute(null);
        Assert.False(app.Settings.IsResetAsked);

        app.Sharing.AskLeaveCommand.Execute(null);
        Assert.True(app.Main.IsConfirming);
        await app.Sharing.LeaveCommand.ExecuteAsync(null);
        Assert.True(app.Settings.IsResetAsked);
        Assert.Equal(Strings.Reset_Left_Text, app.Settings.ResetText);
        Assert.Equal(Strings.Reset_Keep, app.Settings.ResetCancelText);

        app.Settings.CancelResetCommand.Execute(null);
        Assert.Equal(2, await CountAsync(app, "ticks"));
    }

    [Fact]
    public async Task ResettingADevice_LeavesThePointsOfTheOther()
    {
        await using var server = await LocalServer.StartAsync();
        using var phone = await SyncedDevice.CreateAsync(server.CreateClient());
        using var app = await CreateAsync(_ => { }, server);
        using var invitation = await app.Sync.InviteAsync(CancellationToken);
        var waiting = app.Sync.WaitForGuestAsync(invitation, CancellationToken);
        Assert.Equal(Panda.Core.Sync.JoinOutcome.Joined, await phone.Service.JoinAsync(invitation.DisplayCode, CancellationToken));
        Assert.True(await waiting);
        await phone.Service.PullAsync(0, CancellationToken);
        Assert.Equal(2, await phone.LiveTicksAsync());

        await app.Sharing.LeaveCommand.ExecuteAsync(null);
        await app.Settings.ErasePointsCommand.ExecuteAsync(null);
        await app.Sync.PushAsync(CancellationToken);
        await phone.Service.PullAsync(0, CancellationToken);

        Assert.Equal(0, await CountAsync(app, "ticks"));
        Assert.Equal(2, await phone.LiveTicksAsync());
    }

    [Fact]
    public async Task WhenSharingStartsBehindTheQuestion_NothingIsErased()
    {
        await using var server = await LocalServer.StartAsync();
        using var app = await CreateAsync(_ => { }, server);
        app.Settings.AskResetCommand.Execute(null);
        await app.Sync.ShareAsync(CancellationToken);

        await app.Settings.EraseHouseholdCommand.ExecuteAsync(null);

        Assert.Equal(Strings.Reset_Error, app.Settings.ResetError);
        Assert.True(app.Settings.IsResetAsked);
        Assert.Equal(2, await CountAsync(app, "ticks"));
        Assert.Equal(2, await CountAsync(app, "members"));
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, true);
        }
    }

    private static async Task<int> CountAsync(TestApp app, string table) =>
        int.Parse((await app.Household.Database.QueryStringsAsync($"SELECT CAST(COUNT(*) AS TEXT) FROM {table};"))[0], System.Globalization.CultureInfo.InvariantCulture);

    private async Task<TestApp> CreateAsync(Action<CloudBackup> created, LocalServer? server = null)
    {
        var app = await TestApp.CreateAsync(
            server: server?.CreateClient(),
            createBackup: (household, sync, store) =>
            {
                var copy = new CloudBackup(
                    new FolderCloudStore(_directory),
                    new CloudBackupOptions(CloudBackupPlace.Documents, "essai", Path.Combine(_directory, "travail")),
                    household.Database.ConnectionFactory,
                    new Panda.Core.Data.Migrations.DatabaseMigrator(household.Database.ConnectionFactory, household.Database.BackupsDirectory, household.Clock),
                    new Panda.Core.Catalog.CatalogSynchronizer(household.Database.ConnectionFactory, Panda.Core.Catalog.ChoreCatalog.Embedded, household.Clock),
                    new Panda.Core.Data.DatabaseBackup(household.Database.ConnectionFactory, household.Database.BackupsDirectory, household.Clock),
                    sync,
                    store,
                    household.Clock);
                created(copy);
                return copy;
            });
        await app.Household.TickOnAsync(app.Lea, Mopping, TestHousehold.Monday);
        await app.Household.TickOnAsync(app.Tom, Mopping, TestHousehold.Monday.AddDays(2));
        await app.Main.InitializeAsync(CancellationToken);
        return app;
    }
}
