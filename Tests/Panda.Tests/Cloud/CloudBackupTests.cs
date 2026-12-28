using System.Text;
using Panda.Core.Catalog;
using Panda.Core.Cloud;
using Panda.Core.Configuration;
using Panda.Core.Data;
using Panda.Core.Data.Migrations;
using Panda.Core.Household;
using Panda.Core.Localization;
using Panda.Core.Sync;
using Panda.Core.ViewModels;
using Panda.Tests.Sync;
using Panda.Tests.ViewModels;

namespace Panda.Tests.Cloud;

[Collection(TestApp.Collection)]
public sealed class CloudBackupTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "panda-tests", $"copies-{Guid.NewGuid():N}");

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(CloudBackupPlace.ICloud)]
    [InlineData(CloudBackupPlace.Documents)]
    public async Task Restore_BringsBackAHouseholdUsedAlone(CloudBackupPlace place)
    {
        using var old = await CreateHouseholdAsync(null);
        using var oldBackup = Open(old, place, "ancien", out var oldSettings);
        oldSettings.Settings.ActiveMemberId = (await old.Household.Members.GetAllAsync(CancellationToken))[1].Id;
        Assert.Equal(CloudBackupSaveResult.Saved, await oldBackup.SaveAsync(CancellationToken));

        using var fresh = await SyncedDevice.CreateAsync(null);
        using var backup = Open(fresh, place, "nouveau", out var settings);
        var entry = backup.FindOther();
        Assert.Equal(["Léa", "Tom"], entry!.Info.Members);
        Assert.Equal(2, entry.Info.TickCount);
        await backup.RestoreAsync(entry, CancellationToken);

        Assert.Equal(await old.NamesAsync(), await fresh.NamesAsync());
        Assert.Equal(await old.PointsAsync(), await fresh.PointsAsync());
        Assert.Equal(oldSettings.Settings.ActiveMemberId, settings.Settings.ActiveMemberId);
        Assert.False(fresh.Service.IsLinked);
        Assert.Null(backup.FindOther());
        Assert.NotNull(backup.FindOwn());
        Assert.Equal(["wal"], await fresh.Household.Database.QueryStringsAsync("PRAGMA journal_mode;"));
    }

    [Fact]
    public async Task ICloudCopy_RejoinsTheSharedHouseholdWithoutLosingNorDoublingTicks()
    {
        await using var server = await LocalServer.StartAsync();
        using var phone = await CreateHouseholdAsync(server);
        using var partner = await SyncedDevice.CreateAsync(server.CreateClient());
        await SyncServiceTests.LinkAsync(phone, partner);
        await SaveAsync(phone, CloudBackupPlace.ICloud);

        await TickAsync(phone, 0, 14);
        await TickAsync(partner, 1, 15);
        await SyncAllAsync(phone, partner);
        Assert.Equal(4, await partner.LiveTicksAsync());

        using var fresh = await SyncedDevice.CreateAsync(server.CreateClient());
        await RestoreAsync(fresh, CloudBackupPlace.ICloud);
        Assert.True(fresh.Service.IsLinked);
        await SyncAllAsync(fresh, partner);
        await TickAsync(fresh, 0, 16);
        await SyncAllAsync(fresh, partner, phone);

        Assert.Equal(5, await fresh.LiveTicksAsync());
        Assert.Equal(await TicksAsync(partner), await TicksAsync(fresh));
        Assert.Equal(await TicksAsync(partner), await TicksAsync(phone));
    }

    [Fact]
    public async Task ICloudCopy_KeepsUndoneTicksUndone()
    {
        await using var server = await LocalServer.StartAsync();
        using var phone = await CreateHouseholdAsync(server);
        using var partner = await SyncedDevice.CreateAsync(server.CreateClient());
        await SyncServiceTests.LinkAsync(phone, partner);
        await SaveAsync(phone, CloudBackupPlace.ICloud);
        phone.Household.Clock.Advance(TimeSpan.FromHours(1));
        await phone.Household.Ticks.RemoveAsync((await TicksAsync(phone))[0], CancellationToken);
        await SyncAllAsync(phone, partner);

        using var fresh = await SyncedDevice.CreateAsync(server.CreateClient());
        await RestoreAsync(fresh, CloudBackupPlace.ICloud);
        await SyncAllAsync(fresh, partner);

        Assert.Equal(1, await fresh.LiveTicksAsync());
        Assert.Equal(1, await partner.LiveTicksAsync());
    }

    [Fact]
    public async Task ICloudCopy_OfAnErasedHousehold_KeepsTheDataButNoLongerShares()
    {
        await using var server = await LocalServer.StartAsync();
        using var phone = await CreateHouseholdAsync(server);
        await phone.Service.ShareAsync(CancellationToken);
        await phone.Service.PullAsync(0, CancellationToken);
        await SaveAsync(phone, CloudBackupPlace.ICloud);
        await phone.Service.EraseAsync(CancellationToken);

        using var fresh = await SyncedDevice.CreateAsync(server.CreateClient());
        await RestoreAsync(fresh, CloudBackupPlace.ICloud);
        await fresh.Service.RepairAsync(CancellationToken);

        Assert.False(fresh.Service.IsLinked);
        Assert.Equal(2, await fresh.LiveTicksAsync());
    }

    [Fact]
    public async Task DocumentsCopy_HoldsNoHouseholdKeyAndRejoinsByInvitationWithoutDoubles()
    {
        await using var server = await LocalServer.StartAsync();
        using var computer = await CreateHouseholdAsync(server);
        using var partner = await SyncedDevice.CreateAsync(server.CreateClient());
        await SyncServiceTests.LinkAsync(computer, partner);
        var state = await computer.Store.GetStateAsync(CancellationToken);
        await SaveAsync(computer, CloudBackupPlace.Documents);

        using var content = new MemoryStream();
        CloudBackupFile.Unpack(await File.ReadAllBytesAsync(Assert.Single(Directory.GetFiles(_directory)), CancellationToken), content);
        var bytes = content.ToArray();
        Assert.Equal(-1, bytes.AsSpan().IndexOf(state.HouseholdKey));
        Assert.Equal(-1, bytes.AsSpan().IndexOf(Encoding.UTF8.GetBytes(state.HouseholdId!)));

        await TickAsync(partner, 1, 15);
        await SyncAllAsync(partner);
        using var fresh = await SyncedDevice.CreateAsync(server.CreateClient());
        await RestoreAsync(fresh, CloudBackupPlace.Documents);
        Assert.False(fresh.Service.IsLinked);
        Assert.Equal(2, await fresh.LiveTicksAsync());
        Assert.Equal(0, await fresh.Store.CountPendingAsync(CancellationToken));

        await SyncServiceTests.LinkAsync(partner, fresh);
        await SyncAllAsync(fresh, partner);

        Assert.Equal(3, await fresh.LiveTicksAsync());
        Assert.Equal(await TicksAsync(partner), await TicksAsync(fresh));
    }

    [Fact]
    public async Task RestoredPhone_WithANewIdentity_ReceivesItsOwnLastTicks()
    {
        await using var server = await LocalServer.StartAsync();
        using var phone = await CreateHouseholdAsync(server);
        await phone.Service.ShareAsync(CancellationToken);
        await phone.Service.PullAsync(0, CancellationToken);
        var saved = Path.Combine(phone.Household.Database.Directory, "telephone.db");
        await phone.Household.Database.ExecuteAsync($"VACUUM INTO '{saved}';");
        await TickAsync(phone, 0, 18);
        await SyncAllAsync(phone);

        using var fresh = await SyncedDevice.CreateAsync(server.CreateClient());
        await using (var source = await new SqliteConnectionFactory(saved).OpenConnectionAsync(CancellationToken))
        await using (var target = await fresh.Household.Database.ConnectionFactory.OpenConnectionAsync(CancellationToken))
        {
            source.BackupDatabase(target);
        }

        await fresh.Store.RenewDeviceAsync(CancellationToken);
        await fresh.Service.InitializeAsync(CancellationToken);
        await SyncAllAsync(fresh);

        Assert.Equal(3, await fresh.LiveTicksAsync());
    }

    [Fact]
    public async Task Save_WritesOnlyWhenSomethingChanged()
    {
        await using var server = await LocalServer.StartAsync();
        using var phone = await CreateHouseholdAsync(server);
        await phone.Service.ShareAsync(CancellationToken);
        await phone.Service.PullAsync(0, CancellationToken);
        using var backup = Open(phone, CloudBackupPlace.ICloud, "ancien", out var settings);
        Assert.Equal(CloudBackupSaveResult.Saved, await backup.SaveAsync(CancellationToken));

        phone.Household.Clock.Advance(TimeSpan.FromMinutes(5));
        await phone.Service.PullAsync(0, CancellationToken);
        Assert.Equal(CloudBackupSaveResult.Unchanged, await backup.SaveAsync(CancellationToken));

        settings.Settings.ActiveMemberId = "autre";
        Assert.Equal(CloudBackupSaveResult.Saved, await backup.SaveAsync(CancellationToken));
        await TickAsync(phone, 0, 18);
        Assert.Equal(CloudBackupSaveResult.Saved, await backup.SaveAsync(CancellationToken));
    }

    [Fact]
    public async Task Save_WithoutAnyProfile_LeavesTheOlderCopyAlone()
    {
        using var old = await CreateHouseholdAsync(null);
        await SaveAsync(old, CloudBackupPlace.ICloud);
        using var fresh = await SyncedDevice.CreateAsync(null);
        using var backup = Open(fresh, CloudBackupPlace.ICloud, "nouveau", out _);

        Assert.Equal(CloudBackupSaveResult.NothingToSave, await backup.SaveAsync(CancellationToken));
        Assert.NotNull(backup.FindOther());
    }

    [Fact]
    public async Task Save_TooLargeForICloud_SaysSo()
    {
        using var phone = await CreateHouseholdAsync(null);
        using var backup = Open(phone, CloudBackupPlace.ICloud, "ancien", out _, capacity: 100);

        Assert.Equal(CloudBackupSaveResult.TooLarge, await backup.SaveAsync(CancellationToken));
        Assert.True(backup.IsFull);
        Assert.Null(backup.FindOwn());
    }

    [Fact]
    public async Task YearsOfTicks_FitInICloud()
    {
        using var phone = await CreateHouseholdAsync(null);
        await phone.Household.Database.ExecuteAsync(
            """
            WITH RECURSIVE days(n) AS (SELECT 1 UNION ALL SELECT n + 1 FROM days WHERE n < 12000)
            INSERT INTO ticks (id, member_id, chore_id, points, done_on, done_at, comment, created_at, updated_at, deleted_at)
            SELECT lower(hex(randomblob(16))), t.member_id, t.chore_id, t.points, date('2020-01-01', '+' || (n / 6) || ' days'),
                   strftime('%Y-%m-%dT%H:%M:%fZ', '2020-01-01', '+' || (n * 4) || ' hours'), t.comment, t.created_at, t.updated_at, NULL
            FROM days, (SELECT * FROM ticks LIMIT 1) AS t;
            """);
        using var backup = Open(phone, CloudBackupPlace.ICloud, "ancien", out _);

        Assert.Equal(CloudBackupSaveResult.Saved, await backup.SaveAsync(CancellationToken));
        TestContext.Current.SendDiagnosticMessage($"{new FileInfo(Directory.GetFiles(_directory)[0]).Length} octets");
    }

    [Fact]
    public async Task Restore_OfADamagedCopy_ChangesNothing()
    {
        using var old = await CreateHouseholdAsync(null);
        await SaveAsync(old, CloudBackupPlace.ICloud);
        var path = Assert.Single(Directory.GetFiles(_directory));
        var content = await File.ReadAllBytesAsync(path, CancellationToken);
        await File.WriteAllBytesAsync(path, content[..(content.Length / 2)], CancellationToken);

        using var fresh = await SyncedDevice.CreateAsync(null);
        using var backup = Open(fresh, CloudBackupPlace.ICloud, "nouveau", out var settings);
        await Assert.ThrowsAnyAsync<Exception>(() => backup.RestoreAsync(backup.FindOther()!, CancellationToken));

        Assert.Empty(await fresh.NamesAsync());
        Assert.Equal(0, settings.SaveCount);
        Assert.True(File.Exists(path));
    }

    [Fact]
    public async Task Welcome_OffersTheCopyAndOpensTheHouseholdFound()
    {
        using var old = await CreateHouseholdAsync(null);
        using (var oldBackup = Open(old, CloudBackupPlace.Documents, "ancien", out var oldSettings))
        {
            oldSettings.Settings.ActiveMemberId = (await old.Household.Members.GetAllAsync(CancellationToken))[1].Id;
            await oldBackup.SaveAsync(CancellationToken);
        }

        using var app = await TestApp.CreateAsync(
            withMembers: false,
            createBackup: (household, sync, store) => Create(household, sync, store, CloudBackupPlace.Documents, "nouveau"));
        await app.Main.InitializeAsync(CancellationToken);
        Assert.True(app.Main.IsWelcomeVisible);
        Assert.True(app.Welcome.Backup.HasOffer);
        Assert.StartsWith("Léa · Tom · copie du ", app.Welcome.Backup.OfferText, StringComparison.Ordinal);
        Assert.Empty(app.Welcome.Backup.OfferHint);

        await app.Welcome.Backup.RestoreCommand.ExecuteAsync(null);
        await TestApp.WaitForAsync(() => !app.Main.IsWelcomeVisible);

        Assert.Equal(["Léa", "Tom"], app.Session.Members.Select(member => member.Name));
        Assert.Equal("Tom", app.Session.ActiveMember?.Name);
        Assert.False(app.Welcome.Backup.HasOffer);
        await app.Backup.RefreshStatusAsync();
        Assert.True(app.Backup.IsAvailable);
        Assert.StartsWith("Dernière copie", app.Backup.Status, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Erase_RemovesEveryCopyAndStopsSavingUntilTurnedOn()
    {
        using var old = await CreateHouseholdAsync(null);
        await SaveAsync(old, CloudBackupPlace.ICloud);
        using var phone = await CreateHouseholdAsync(null);
        using var backup = Open(phone, CloudBackupPlace.ICloud, "nouveau", out var settings);
        await backup.SaveAsync(CancellationToken);
        Assert.Equal(2, Directory.GetFiles(_directory).Length);

        await backup.EraseAsync(CancellationToken);

        Assert.Empty(Directory.GetFiles(_directory));
        Assert.False(settings.Settings.KeepsBackup);
        Assert.Equal(1, settings.SaveCount);
        await TickAsync(phone, 0, 18);
        Assert.Equal(CloudBackupSaveResult.TurnedOff, await backup.SaveAsync(CancellationToken));
        Assert.Empty(Directory.GetFiles(_directory));
        Assert.Equal(3, await phone.LiveTicksAsync());

        await backup.TurnOnAsync(CancellationToken);

        Assert.True(settings.Settings.KeepsBackup);
        Assert.Equal(3, backup.FindOwn()!.TickCount);
    }

    [Theory]
    [InlineData(CloudBackupPlace.ICloud, "Effacer la copie iCloud")]
    [InlineData(CloudBackupPlace.Documents, "Effacer la copie")]
    public async Task Settings_AskBeforeErasingTheCopy(CloudBackupPlace place, string erase)
    {
        using var app = await TestApp.CreateAsync(
            createBackup: (household, sync, store) => Create(household, sync, store, place, "nouveau"));
        await app.Main.InitializeAsync(CancellationToken);
        await app.Backup.RefreshStatusAsync();
        Assert.True(app.Backup.CanAskErase);
        Assert.Equal(erase, app.Backup.EraseText);
        Assert.Contains("réinstallation", app.Backup.EraseWarning, StringComparison.Ordinal);

        app.Backup.AskEraseCommand.Execute(null);
        Assert.True(app.Backup.IsEraseAsked);
        Assert.False(app.Backup.CanAskErase);
        app.Backup.CancelEraseCommand.Execute(null);
        Assert.Single(Directory.GetFiles(_directory));

        await app.Backup.EraseCommand.ExecuteAsync(null);
        Assert.Empty(Directory.GetFiles(_directory));
        Assert.False(app.Backup.IsOn);
        Assert.False(app.Backup.CanAskErase);
        Assert.Equal(Strings.Backup_Off, app.Backup.Status);

        await app.Backup.TurnOnCommand.ExecuteAsync(null);
        Assert.True(app.Backup.CanAskErase);
        Assert.Single(Directory.GetFiles(_directory));
        Assert.StartsWith("Dernière copie", app.Backup.Status, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Settings_WhenErasingFails_KeepTheCopyOnAndSaySo()
    {
        using var app = await TestApp.CreateAsync(
            createBackup: (household, sync, store) => Create(household, sync, store, CloudBackupPlace.Documents, "nouveau"));
        await app.Main.InitializeAsync(CancellationToken);
        await app.Backup.RefreshStatusAsync();

        await using (File.Open(Directory.GetFiles(_directory)[0], FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            await app.Backup.EraseCommand.ExecuteAsync(null);
        }

        Assert.Equal(Strings.Backup_Change_Error, app.Backup.EraseError);
        Assert.True(app.Backup.IsOn);
        Assert.Single(Directory.GetFiles(_directory));
    }

    [Fact]
    public async Task Welcome_WithoutACopy_OffersNothing()
    {
        using var app = await TestApp.CreateAsync(withMembers: false);
        await app.Main.InitializeAsync(CancellationToken);

        Assert.False(app.Welcome.Backup.HasOffer);
        Assert.False(app.Welcome.Backup.RestoreCommand.CanExecute(null));
    }

    [Fact]
    public void Texts_AreValidInEveryLanguage()
    {
        try
        {
            foreach (var language in AppLanguages.All)
            {
                TextFormat.Use(language);
                var date = new DateTimeOffset(2026, 12, 28, 14, 5, 0, TimeSpan.Zero);
                Assert.Contains("2026", TextFormat.Fill(Strings.Backup_Offer_Format, "Léa", date), StringComparison.Ordinal);
                Assert.Contains("05", TextFormat.Fill(Strings.Backup_Last_Format, date), StringComparison.Ordinal);
            }
        }
        finally
        {
            TextFormat.Use(AppLanguages.FromCode(AppLanguages.French));
        }
    }

    [Fact]
    public void Installation_IsNewOnlyOnce()
    {
        var path = Path.Combine(_directory, "installation", Installation.FileName);

        var first = Installation.Load(path);
        var second = Installation.Load(path);

        Assert.True(first.IsNew);
        Assert.False(second.IsNew);
        Assert.Equal(first.Id, second.Id);
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    private static async Task<SyncedDevice> CreateHouseholdAsync(LocalServer? server)
    {
        var device = await SyncedDevice.CreateAsync(server?.CreateClient());
        await device.Household.Members.AddAsync("Léa", MemberColors.Bamboo, CancellationToken);
        await device.Household.Members.AddAsync("Tom", MemberColors.Mandarin, CancellationToken);
        await TickAsync(device, 0, 10);
        await TickAsync(device, 1, 11);
        return device;
    }

    private static async Task TickAsync(SyncedDevice device, int member, int hour)
    {
        var members = await device.Household.Members.GetAllAsync(CancellationToken);
        var chore = (await device.Household.Database.QueryStringsAsync("SELECT id FROM chores ORDER BY id LIMIT 1;"))[0];
        await device.Household.TickOnAsync(members[member], chore, TestHousehold.Monday, hour);
    }

    private static Task<List<string>> TicksAsync(SyncedDevice device) =>
        device.Household.Database.QueryStringsAsync("SELECT id FROM ticks WHERE deleted_at IS NULL ORDER BY id;");

    private static async Task SyncAllAsync(params SyncedDevice[] devices)
    {
        for (var round = 0; round < 2; round++)
        {
            foreach (var device in devices)
            {
                await device.SyncAsync();
            }
        }
    }

    private async Task SaveAsync(SyncedDevice device, CloudBackupPlace place)
    {
        using var backup = Open(device, place, "ancien", out _);
        Assert.Equal(CloudBackupSaveResult.Saved, await backup.SaveAsync(CancellationToken));
    }

    private async Task RestoreAsync(SyncedDevice device, CloudBackupPlace place)
    {
        using var backup = Open(device, place, "nouveau", out _);
        await backup.RestoreAsync(backup.FindOther()!, CancellationToken);
    }

    private CloudBackup Open(SyncedDevice device, CloudBackupPlace place, string id, out RecordingSettingsStore settings, int? capacity = null)
    {
        settings = new RecordingSettingsStore();
        return Create(device.Household, device.Service, settings, place, id, capacity);
    }

    private CloudBackup Create(
        TestHousehold household, SyncService sync, IPandaSettingsStore settings, CloudBackupPlace place, string id, int? capacity = null)
    {
        var options = new CloudBackupOptions(place, id, Path.Combine(household.Database.Directory, "travail"));
        var factory = household.Database.ConnectionFactory;
        return new CloudBackup(
            new FolderCloudStore(_directory),
            capacity is { } limit ? options with { Capacity = limit } : options,
            factory,
            new DatabaseMigrator(factory, household.Database.BackupsDirectory, household.Clock),
            new CatalogSynchronizer(factory, ChoreCatalog.Embedded, household.Clock),
            new DatabaseBackup(factory, household.Database.BackupsDirectory, household.Clock),
            sync,
            settings,
            household.Clock);
    }
}
