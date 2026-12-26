using Panda.Core.Household;
using Panda.Core.Sync;

namespace Panda.Tests.Sync;

public sealed class SyncStoreTests
{
    [Fact]
    public async Task NewDatabase_IsNotLinkedAndHasADeviceId()
    {
        using var device = await SyncedDevice.CreateAsync(null);

        var state = await device.Store.GetStateAsync(TestContext.Current.CancellationToken);

        Assert.False(state.IsLinked);
        Assert.Equal(32, state.DeviceId.Length);
        Assert.Equal(0, state.Cursor);
        Assert.False(device.Service.IsAvailable);
    }

    [Fact]
    public async Task Changes_BeforeSharing_AreNotQueued()
    {
        using var device = await SyncedDevice.CreateAsync(null);
        var cancellationToken = TestContext.Current.CancellationToken;

        var lea = await device.Household.Members.AddAsync("Léa", MemberColors.Bamboo, cancellationToken);
        await device.Household.TickOnAsync(lea, await FirstChoreAsync(device), TestHousehold.Monday);

        Assert.Equal(0, await device.Store.CountPendingAsync(cancellationToken));
    }

    [Fact]
    public async Task StartSharing_QueuesEveryRowParentsFirst()
    {
        using var device = await SyncedDevice.CreateAsync(null);
        var cancellationToken = TestContext.Current.CancellationToken;
        var lea = await device.Household.Members.AddAsync("Léa", MemberColors.Bamboo, cancellationToken);
        await device.Household.TickOnAsync(lea, await FirstChoreAsync(device), TestHousehold.Monday);

        await device.Store.StartSharingAsync(SyncCrypto.NewId(), SyncCrypto.NewKey(), cancellationToken);
        var batch = await device.Store.ReadOutboxAsync(10_000, cancellationToken);

        var rows = await device.Household.Database.ExecuteScalarAsync(
            "SELECT (SELECT COUNT(*) FROM categories) + (SELECT COUNT(*) FROM chores) + (SELECT COUNT(*) FROM members) + (SELECT COUNT(*) FROM ticks);");
        Assert.Equal(rows, batch.Records.Count);

        var order = batch.Records.Select(record => record.Entity).Distinct().ToList();
        Assert.Equal([SyncRecord.Category, SyncRecord.Chore, SyncRecord.Member, SyncRecord.Tick], order);

        var state = await device.Store.GetStateAsync(cancellationToken);
        Assert.True(state.IsLinked);
    }

    [Fact]
    public async Task Changes_AfterSharing_AreQueuedOncePerRow()
    {
        using var device = await SyncedDevice.CreateAsync(null);
        var cancellationToken = TestContext.Current.CancellationToken;
        await device.Store.StartSharingAsync(SyncCrypto.NewId(), SyncCrypto.NewKey(), cancellationToken);
        var start = (await device.Store.ReadOutboxAsync(10_000, cancellationToken)).LastSeq;
        await device.Store.AcknowledgeAsync(start, cancellationToken);

        var lea = await device.Household.Members.AddAsync("Léa", MemberColors.Bamboo, cancellationToken);
        await device.Household.Members.UpdateAsync(lea.Id, "Léa B.", MemberColors.Mandarin, cancellationToken);
        var tick = await device.Household.TickOnAsync(lea, await FirstChoreAsync(device), TestHousehold.Monday);
        await device.Household.Ticks.RemoveAsync(tick.Id, cancellationToken);

        Assert.Equal(4, await device.Store.CountPendingAsync(cancellationToken));

        var batch = await device.Store.ReadOutboxAsync(100, cancellationToken);
        Assert.Equal(2, batch.Records.Count);
        Assert.Equal("Léa B.", batch.Records.Single(record => record.Entity == SyncRecord.Member).Name);
        Assert.NotNull(batch.Records.Single(record => record.Entity == SyncRecord.Tick).DeletedAt);

        await device.Store.AcknowledgeAsync(batch.LastSeq, cancellationToken);
        Assert.Equal(0, await device.Store.CountPendingAsync(cancellationToken));
    }

    [Fact]
    public async Task Apply_WritesNewerRowsWithoutQueuingThemAgain()
    {
        using var device = await SyncedDevice.CreateAsync(null);
        var cancellationToken = TestContext.Current.CancellationToken;
        var householdId = await ShareAndDrainAsync(device);

        var applied = await device.Store.ApplyAsync(
            householdId, [MemberRecord("m1", "Tom", "2026-12-23T10:00:00.000Z")], 7, cancellationToken);

        Assert.Equal(1, applied);
        Assert.Equal(["Tom"], await device.NamesAsync());
        Assert.Equal(0, await device.Store.CountPendingAsync(cancellationToken));

        var state = await device.Store.GetStateAsync(cancellationToken);
        Assert.Equal(7, state.Cursor);
        Assert.NotNull(state.LastSyncedAt);
    }

    [Fact]
    public async Task Apply_KeepsTheMostRecentVersion()
    {
        using var device = await SyncedDevice.CreateAsync(null);
        var cancellationToken = TestContext.Current.CancellationToken;
        var householdId = await ShareAndDrainAsync(device);

        await device.Store.ApplyAsync(householdId, [MemberRecord("m1", "Tom", "2026-12-23T10:00:05.000Z")], 1, cancellationToken);
        var older = await device.Store.ApplyAsync(householdId, [MemberRecord("m1", "Ancien", "2026-12-23T10:00:04.999Z")], 2, cancellationToken);
        var same = await device.Store.ApplyAsync(householdId, [MemberRecord("m1", "Tom", "2026-12-23T10:00:05.000Z")], 3, cancellationToken);
        var newer = await device.Store.ApplyAsync(householdId, [MemberRecord("m1", "Thomas", "2026-12-23T10:00:05.001Z")], 4, cancellationToken);

        Assert.Equal(0, older);
        Assert.Equal(0, same);
        Assert.Equal(1, newer);
        Assert.Equal(["Thomas"], await device.NamesAsync());
    }

    [Fact]
    public async Task Apply_WithTheSameInstant_PicksTheSameWinnerOnBothSides()
    {
        using var first = await SyncedDevice.CreateAsync(null);
        using var second = await SyncedDevice.CreateAsync(null);
        var cancellationToken = TestContext.Current.CancellationToken;
        var firstId = await ShareAndDrainAsync(first);
        var secondId = await ShareAndDrainAsync(second);
        const string instant = "2026-12-23T10:00:05.000Z";

        await first.Store.ApplyAsync(firstId, [MemberRecord("m1", "Alpha", instant)], 1, cancellationToken);
        await first.Store.ApplyAsync(firstId, [MemberRecord("m1", "Bravo", instant)], 2, cancellationToken);
        await second.Store.ApplyAsync(secondId, [MemberRecord("m1", "Bravo", instant)], 1, cancellationToken);
        await second.Store.ApplyAsync(secondId, [MemberRecord("m1", "Alpha", instant)], 2, cancellationToken);

        Assert.Equal(await first.NamesAsync(), await second.NamesAsync());
    }

    [Fact]
    public async Task Apply_SkipsWhatItCannotUse()
    {
        using var device = await SyncedDevice.CreateAsync(null);
        var cancellationToken = TestContext.Current.CancellationToken;
        var householdId = await ShareAndDrainAsync(device);
        var orphan = new SyncRecord
        {
            Entity = SyncRecord.Tick,
            Id = "t1",
            MemberId = "inconnu",
            ChoreId = await FirstChoreAsync(device),
            Points = 5,
            DoneOn = "2026-12-21",
            DoneAt = "2026-12-21T10:00:00.000Z",
            CreatedAt = "2026-12-21T10:00:00.000Z",
            UpdatedAt = "2026-12-21T10:00:00.000Z",
        };

        var applied = await device.Store.ApplyAsync(
            householdId,
            [
                new SyncRecord { Entity = "autre", Id = "x", CreatedAt = "2026-12-23T10:00:00Z", UpdatedAt = "2026-12-23T10:00:00Z" },
                MemberRecord("m0", "Sans date", "hier"),
                orphan,
                MemberRecord("m1", "Tom", "2026-12-23T10:00:00.000Z"),
            ],
            9,
            cancellationToken);

        Assert.Equal(1, applied);
        Assert.Equal(["Tom"], await device.NamesAsync());
        Assert.Equal(0, await device.LiveTicksAsync());
        Assert.Equal(9, (await device.Store.GetStateAsync(cancellationToken)).Cursor);
    }

    [Fact]
    public async Task Apply_ForAnotherHousehold_DoesNothing()
    {
        using var device = await SyncedDevice.CreateAsync(null);
        var cancellationToken = TestContext.Current.CancellationToken;
        await ShareAndDrainAsync(device);

        var applied = await device.Store.ApplyAsync(
            SyncCrypto.NewId(), [MemberRecord("m1", "Tom", "2026-12-23T10:00:00.000Z")], 5, cancellationToken);

        Assert.Equal(0, applied);
        Assert.Empty(await device.NamesAsync());
        Assert.Equal(0, (await device.Store.GetStateAsync(cancellationToken)).Cursor);
    }

    [Fact]
    public async Task ReplaceWithHousehold_SwapsTheLocalDataAndLinks()
    {
        using var device = await SyncedDevice.CreateAsync(null);
        var cancellationToken = TestContext.Current.CancellationToken;
        await device.Household.Members.AddAsync("Ancien profil", MemberColors.Bamboo, cancellationToken);
        var householdId = SyncCrypto.NewId();

        await device.Store.ReplaceWithHouseholdAsync(
            householdId, SyncCrypto.NewKey(), [MemberRecord("m1", "Léa", "2026-12-23T10:00:00.000Z")], 12, cancellationToken);

        var state = await device.Store.GetStateAsync(cancellationToken);
        Assert.Equal(householdId, state.HouseholdId);
        Assert.Equal(12, state.Cursor);
        Assert.Equal(["Léa"], await device.NamesAsync());
        Assert.Equal(0, await device.Store.CountPendingAsync(cancellationToken));

        await device.Household.Members.AddAsync("Tom", MemberColors.Mandarin, cancellationToken);
        Assert.Equal(1, await device.Store.CountPendingAsync(cancellationToken));
    }

    [Fact]
    public async Task Leave_KeepsTheDataAndStopsQueuing()
    {
        using var device = await SyncedDevice.CreateAsync(null);
        var cancellationToken = TestContext.Current.CancellationToken;
        await device.Household.Members.AddAsync("Léa", MemberColors.Bamboo, cancellationToken);
        await device.Store.StartSharingAsync(SyncCrypto.NewId(), SyncCrypto.NewKey(), cancellationToken);

        await device.Store.LeaveAsync(cancellationToken);
        await device.Household.Members.AddAsync("Tom", MemberColors.Mandarin, cancellationToken);

        Assert.False((await device.Store.GetStateAsync(cancellationToken)).IsLinked);
        Assert.Equal(0, await device.Store.CountPendingAsync(cancellationToken));
        Assert.Equal(["Léa", "Tom"], await device.NamesAsync());
    }

    [Fact]
    public void SyncRecord_Json_LeavesOutWhatIsEmptyAndSurvivesGarbage()
    {
        var json = System.Text.Encoding.UTF8.GetString(MemberRecord("m1", "Léa", "2026-12-23T10:00:00.000Z").ToJson());

        Assert.Contains("\"entity\":\"member\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("choreId", json, StringComparison.Ordinal);
        Assert.DoesNotContain("null", json, StringComparison.Ordinal);
        Assert.Null(SyncRecord.FromJson("pas du json"u8));
        Assert.Equal("Léa", SyncRecord.FromJson(System.Text.Encoding.UTF8.GetBytes(json))?.Name);
    }

    private static SyncRecord MemberRecord(string id, string name, string updatedAt) => new()
    {
        Entity = SyncRecord.Member,
        Id = id,
        Name = name,
        Color = MemberColors.Bamboo,
        Position = 0,
        CreatedAt = "2026-12-23T10:00:00.000Z",
        UpdatedAt = updatedAt,
    };

    private static async Task<string> ShareAndDrainAsync(SyncedDevice device)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var householdId = SyncCrypto.NewId();

        await device.Store.StartSharingAsync(householdId, SyncCrypto.NewKey(), cancellationToken);
        await device.Store.AcknowledgeAsync(long.MaxValue, cancellationToken);
        return householdId;
    }

    private static async Task<string> FirstChoreAsync(SyncedDevice device) =>
        (await device.Household.Database.QueryStringsAsync("SELECT id FROM chores ORDER BY id LIMIT 1;"))[0];
}
