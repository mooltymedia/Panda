using Panda.Core.Chores;
using Panda.Core.Cloud;
using Panda.Core.Configuration;
using Panda.Core.Household;
using Panda.Core.Localization;
using Panda.Core.Catalog;
using Panda.Core.Data;
using Panda.Core.Sounds;
using Panda.Core.Sync;
using Panda.Core.ViewModels;

namespace Panda.Tests.ViewModels;

internal sealed class TestApp : IDisposable
{
    public const string Collection = "Textes";

    private TestApp(TestHousehold household, ISyncServer? server, Func<SyncService, IPandaSettingsStore, CloudBackup>? createBackup)
    {
        Household = household;
        Store = new RecordingSettingsStore();
        Sounds = new RecordingSoundPlayer();
        Preferences = new AppPreferences(Store);
        Sync = new SyncService(
            new SyncStore(household.Database.ConnectionFactory, household.Clock),
            server,
            new CatalogSynchronizer(household.Database.ConnectionFactory, ChoreCatalog.Embedded, household.Clock),
            new DatabaseBackup(household.Database.ConnectionFactory, household.Database.BackupsDirectory, household.Clock),
            household.Clock);
        Session = new HouseholdSession(household.Members, Store, Sync);
        Home = new HomeViewModel(Session, household.Chores, household.Ticks, household.Stats, Store, Sounds, household.Clock);
        Week = new WeekViewModel(Session, household.Chores, household.Ticks, household.Stats, household.Clock);
        Ranking = new RankingViewModel(Session, household.Chores, household.Stats, household.Clock);
        Sharing = new SharingViewModel(Sync, Session, household.Clock);
        var copies = createBackup?.Invoke(Sync, Store);
        Backup = new BackupViewModel(household.Clock, copies);
        Settings = new HouseholdViewModel(Session, household.Members, household.Chores, Sharing, new HouseholdReset(
            household.Database.ConnectionFactory,
            new CatalogSynchronizer(household.Database.ConnectionFactory, ChoreCatalog.Embedded, household.Clock),
            new DatabaseBackup(household.Database.ConnectionFactory, household.Database.BackupsDirectory, household.Clock),
            Store,
            copies));
        Welcome = new WelcomeViewModel(Session, household.Members, household.Chores, Sharing, Backup);
        Launcher = new RecordingLauncher();
        About = new AboutViewModel(
            new AppDetails("Panda", "1.2.3", "Auteur", "© Auteur", "Essai"),
            new PandaPaths(AppContext.BaseDirectory),
            Launcher);
        Main = new MainViewModel(Session, Preferences, Home, Week, Ranking, Settings, Welcome, About, Sharing, Backup);
    }

    public TestHousehold Household { get; }

    public RecordingSettingsStore Store { get; }

    public RecordingSoundPlayer Sounds { get; }

    public HouseholdSession Session { get; }

    public AppPreferences Preferences { get; }

    public HomeViewModel Home { get; }

    public WeekViewModel Week { get; }

    public RankingViewModel Ranking { get; }

    public HouseholdViewModel Settings { get; }

    public WelcomeViewModel Welcome { get; }

    public RecordingLauncher Launcher { get; }

    public AboutViewModel About { get; }

    public SyncService Sync { get; }

    public SharingViewModel Sharing { get; }

    public BackupViewModel Backup { get; }

    public MainViewModel Main { get; }

    public Member Lea { get; private set; } = null!;

    public Member Tom { get; private set; } = null!;

    public static async Task<TestApp> CreateAsync(bool withMembers = true, ISyncServer? server = null, Func<TestHousehold, SyncService, IPandaSettingsStore, CloudBackup>? createBackup = null)
    {
        TextFormat.Use(AppLanguages.FromCode(AppLanguages.French));

        var household = await TestHousehold.CreateAsync();
        var app = new TestApp(household, server, createBackup is null ? null : (sync, store) => createBackup(household, sync, store));
        await app.Sync.InitializeAsync(TestContext.Current.CancellationToken);
        app.Sharing.Refresh();
        app.Store.Settings.Language = AppLanguages.French;

        if (withMembers)
        {
            var cancellationToken = TestContext.Current.CancellationToken;
            app.Lea = await app.Household.Members.AddAsync("Léa", MemberColors.Bamboo, cancellationToken);
            app.Tom = await app.Household.Members.AddAsync("Tom", MemberColors.Mandarin, cancellationToken);
            await app.Session.ReloadAsync(cancellationToken);
        }

        return app;
    }

    public static async Task WaitForAsync(Func<bool> condition)
    {
        for (var attempt = 0; attempt < 200 && !condition(); attempt++)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        Assert.True(condition());
    }

    public async Task InviteAsync()
    {
        await Sharing.InviteCommand.ExecuteAsync(null);
        if (Sharing.IsWhoVisible)
        {
            await Sharing.ChooseCommand.ExecuteAsync(Sharing.Profiles.Single(profile => profile.MemberId == Session.ActiveMemberId));
        }
    }

    public async Task<Chore> FindChoreAsync(string choreId)
    {
        var categories = await Household.Chores.GetCategoriesAsync(AppLanguages.French, includeHidden: true, TestContext.Current.CancellationToken);
        return categories.SelectMany(category => category.Chores).Single(chore => chore.Id == choreId);
    }

    public void Dispose()
    {
        Home.Dispose();
        Sharing.Dispose();
        Sync.Dispose();
        Household.Dispose();
    }
}

internal sealed class RecordingSettingsStore : IPandaSettingsStore
{
    public PandaSettings Settings { get; } = new();

    public int SaveCount { get; private set; }

    public void Save() => SaveCount++;
}

internal sealed class RecordingSoundPlayer : ISoundPlayer
{
    public List<SoundEffect> Played { get; } = [];

    public void Play(SoundEffect effect) => Played.Add(effect);
}

internal sealed class RecordingLauncher : IShellLauncher
{
    public List<string> Opened { get; } = [];

    public void Open(string target) => Opened.Add(target);
}
