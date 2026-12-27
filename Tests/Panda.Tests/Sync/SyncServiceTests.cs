using Panda.Core.Household;
using Panda.Core.Sync;
using Panda.Core.Weeks;

namespace Panda.Tests.Sync;

public sealed class SyncServiceTests
{
    [Fact]
    public async Task Share_SendsTheWholeHousehold()
    {
        await using var server = await LocalServer.StartAsync();
        using var lea = await SyncedDevice.CreateAsync(server.CreateClient());
        var cancellationToken = TestContext.Current.CancellationToken;
        var member = await lea.Household.Members.AddAsync("Léa", MemberColors.Bamboo, cancellationToken);
        await lea.Household.TickOnAsync(member, await FirstChoreAsync(lea), TestHousehold.Monday);

        await lea.Service.ShareAsync(cancellationToken);

        Assert.True(lea.Service.IsLinked);
        Assert.Equal(0, await lea.Store.CountPendingAsync(cancellationToken));

        await lea.Service.ShareAsync(cancellationToken);
        var state = await lea.Store.GetStateAsync(cancellationToken);
        var page = await server.CreateClient().PullAsync(
            state.HouseholdId!, SyncCrypto.AccessToken(state.HouseholdKey), SyncCrypto.NewId(), 0, 0, cancellationToken);

        Assert.True(page.Payloads.Count > 50);
        Assert.All(page.Payloads, payload => Assert.DoesNotContain("Léa", System.Text.Encoding.UTF8.GetString(payload), StringComparison.Ordinal));
    }

    [Fact]
    public async Task InviteAndJoin_GiveTheSecondDeviceTheSameHousehold()
    {
        await using var server = await LocalServer.StartAsync();
        using var lea = await SyncedDevice.CreateAsync(server.CreateClient());
        using var tom = await SyncedDevice.CreateAsync(server.CreateClient());
        var cancellationToken = TestContext.Current.CancellationToken;
        var first = await lea.Household.Members.AddAsync("Léa", MemberColors.Bamboo, cancellationToken);
        await lea.Household.Members.AddAsync("Tom", MemberColors.Mandarin, cancellationToken);
        await lea.Household.TickOnAsync(first, await FirstChoreAsync(lea), TestHousehold.Monday);

        await LinkAsync(lea, tom);

        Assert.True(tom.Service.IsLinked);
        Assert.Equal(["Léa", "Tom"], await tom.NamesAsync());
        Assert.Equal(1, await tom.LiveTicksAsync());
        Assert.Equal(await lea.PointsAsync(), await tom.PointsAsync());
        Assert.Equal(
            await lea.Household.Database.ExecuteScalarAsync("SELECT COUNT(*) FROM chores;"),
            await tom.Household.Database.ExecuteScalarAsync("SELECT COUNT(*) FROM chores;"));
        Assert.Equal(0, await tom.Store.CountPendingAsync(cancellationToken));
        Assert.Empty(Directory.Exists(tom.Household.Database.BackupsDirectory)
            ? Directory.GetFiles(tom.Household.Database.BackupsDirectory, $"*{SyncService.BackupLabel}*")
            : []);
    }

    [Fact]
    public async Task Join_ReplacesAnExistingHouseholdAfterABackup()
    {
        await using var server = await LocalServer.StartAsync();
        using var lea = await SyncedDevice.CreateAsync(server.CreateClient());
        using var tom = await SyncedDevice.CreateAsync(server.CreateClient());
        var cancellationToken = TestContext.Current.CancellationToken;
        await lea.Household.Members.AddAsync("Léa", MemberColors.Bamboo, cancellationToken);
        await tom.Household.Members.AddAsync("Essai", MemberColors.Mandarin, cancellationToken);

        await LinkAsync(lea, tom);

        Assert.Equal(["Léa"], await tom.NamesAsync());
        Assert.Single(Directory.GetFiles(tom.Household.Database.BackupsDirectory, $"*{SyncService.BackupLabel}*"));
    }

    [Fact]
    public async Task Ticks_TravelBothWays()
    {
        await using var server = await LocalServer.StartAsync();
        using var lea = await SyncedDevice.CreateAsync(server.CreateClient());
        using var tom = await SyncedDevice.CreateAsync(server.CreateClient());
        var cancellationToken = TestContext.Current.CancellationToken;
        var first = await lea.Household.Members.AddAsync("Léa", MemberColors.Bamboo, cancellationToken);
        var second = await lea.Household.Members.AddAsync("Tom", MemberColors.Mandarin, cancellationToken);
        var chore = await FirstChoreAsync(lea);
        await LinkAsync(lea, tom);
        var leaChanges = 0;
        lea.Service.RemoteChangesApplied += (_, _) => leaChanges++;

        var tomTick = await tom.Household.TickOnAsync(second, chore, TestHousehold.Monday);
        await tom.SyncAsync();
        await lea.SyncAsync();

        Assert.Equal(1, await lea.LiveTicksAsync());
        Assert.Equal(1, leaChanges);
        Assert.Equal(0, await lea.Store.CountPendingAsync(cancellationToken));

        await lea.Household.TickOnAsync(first, chore, TestHousehold.Monday.AddDays(1));
        await lea.Household.Ticks.RemoveAsync(tomTick.Id, cancellationToken);
        await lea.SyncAsync();
        await tom.SyncAsync();

        Assert.Equal(1, await tom.LiveTicksAsync());
        Assert.Equal(await lea.PointsAsync(), await tom.PointsAsync());

        var week = Week.Of(TestHousehold.Monday);
        var leaScores = await lea.Household.Stats.GetWeekScoresAsync(week, TestHousehold.Monday.AddDays(6), cancellationToken);
        var tomScores = await tom.Household.Stats.GetWeekScoresAsync(week, TestHousehold.Monday.AddDays(6), cancellationToken);
        Assert.Equal(leaScores.Select(score => (score.MemberId, score.Points)), tomScores.Select(score => (score.MemberId, score.Points)));

        await tom.SyncAsync();
        await lea.SyncAsync();
        Assert.Equal(1, leaChanges);
    }

    [Fact]
    public async Task ProfilesAndChoreSettings_TravelToo()
    {
        await using var server = await LocalServer.StartAsync();
        using var lea = await SyncedDevice.CreateAsync(server.CreateClient());
        using var tom = await SyncedDevice.CreateAsync(server.CreateClient());
        var cancellationToken = TestContext.Current.CancellationToken;
        var first = await lea.Household.Members.AddAsync("Léa", MemberColors.Bamboo, cancellationToken);
        var chore = await FirstChoreAsync(lea);
        await LinkAsync(lea, tom);

        tom.Household.Clock.Advance(TimeSpan.FromMinutes(1));
        await tom.Household.Members.UpdateAsync(first.Id, "Léa B.", MemberColors.Mandarin, cancellationToken);
        await tom.Household.Members.AddAsync("Tom", MemberColors.Bamboo, cancellationToken);
        var points = (int)((await tom.Household.Database.ExecuteScalarAsync($"SELECT points FROM chores WHERE id = '{chore}';")) % 10) + 1;
        await tom.Household.Chores.SetChorePointsAsync(chore, points, cancellationToken);
        await tom.Household.Chores.SetChoreHiddenAsync(chore, true, cancellationToken);
        var custom = await tom.Household.Chores.AddChoreAsync(
            (await tom.Household.Database.QueryStringsAsync("SELECT id FROM categories ORDER BY id LIMIT 1;"))[0], "Arroser le bonsaï", 7, cancellationToken);
        await tom.SyncAsync();
        await lea.SyncAsync();

        Assert.Equal(["Léa B.", "Tom"], await lea.NamesAsync());
        Assert.Equal(points, await lea.Household.Database.ExecuteScalarAsync($"SELECT points FROM chores WHERE id = '{chore}';"));
        Assert.Equal(1, await lea.Household.Database.ExecuteScalarAsync($"SELECT is_hidden FROM chores WHERE id = '{chore}';"));
        Assert.Equal(
            ["Arroser le bonsaï"], await lea.Household.Database.QueryStringsAsync($"SELECT name FROM chores WHERE id = '{custom.Id}';"));
    }

    [Fact]
    public async Task TwoEditsOfTheSameProfile_EndWithTheLatestOnBothDevices()
    {
        await using var server = await LocalServer.StartAsync();
        using var lea = await SyncedDevice.CreateAsync(server.CreateClient());
        using var tom = await SyncedDevice.CreateAsync(server.CreateClient());
        var cancellationToken = TestContext.Current.CancellationToken;
        var first = await lea.Household.Members.AddAsync("Léa", MemberColors.Bamboo, cancellationToken);
        await LinkAsync(lea, tom);

        lea.Household.Clock.Advance(TimeSpan.FromSeconds(10));
        tom.Household.Clock.Advance(TimeSpan.FromSeconds(20));
        await lea.Household.Members.UpdateAsync(first.Id, "Première", MemberColors.Bamboo, cancellationToken);
        await tom.Household.Members.UpdateAsync(first.Id, "Dernière", MemberColors.Bamboo, cancellationToken);

        await lea.SyncAsync();
        await tom.SyncAsync();
        await lea.SyncAsync();
        await tom.SyncAsync();

        Assert.Equal(["Dernière"], await lea.NamesAsync());
        Assert.Equal(["Dernière"], await tom.NamesAsync());
    }

    [Fact]
    public async Task Offline_KeepsTheChangesAndSendsThemLater()
    {
        await using var server = await LocalServer.StartAsync();
        using var lea = await SyncedDevice.CreateAsync(server.CreateClient());
        using var tom = await SyncedDevice.CreateAsync(server.CreateClient());
        var cancellationToken = TestContext.Current.CancellationToken;
        var first = await lea.Household.Members.AddAsync("Léa", MemberColors.Bamboo, cancellationToken);
        var chore = await FirstChoreAsync(lea);
        await LinkAsync(lea, tom);

        await server.StopAsync();
        await tom.Household.TickOnAsync(first, chore, TestHousehold.Monday);
        await tom.Household.TickOnAsync(first, chore, TestHousehold.Monday.AddDays(1));

        var failure = await Assert.ThrowsAsync<SyncServerException>(() => tom.Service.PushAsync(cancellationToken));
        Assert.Equal(SyncFailure.Offline, failure.Failure);
        Assert.Equal(2, await tom.Store.CountPendingAsync(cancellationToken));
        Assert.Equal(2, await tom.LiveTicksAsync());

        await server.RestartAsync();
        await tom.SyncAsync();
        await lea.SyncAsync();

        Assert.Equal(0, await tom.Store.CountPendingAsync(cancellationToken));
        Assert.Equal(2, await lea.LiveTicksAsync());
    }

    [Fact]
    public async Task Run_SyncsInTheBackground()
    {
        await using var server = await LocalServer.StartAsync();
        using var lea = await SyncedDevice.CreateAsync(server.CreateClient());
        using var tom = await SyncedDevice.CreateAsync(server.CreateClient());
        var cancellationToken = TestContext.Current.CancellationToken;
        var first = await lea.Household.Members.AddAsync("Léa", MemberColors.Bamboo, cancellationToken);
        var chore = await FirstChoreAsync(lea);
        await LinkAsync(lea, tom);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var changed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        lea.Service.RemoteChangesApplied += (_, _) => changed.TrySetResult();
        var leaLoop = lea.Service.RunAsync(stop.Token);

        await Task.Delay(300, cancellationToken);
        await tom.Household.TickOnAsync(first, chore, TestHousehold.Monday);
        await tom.Service.PushAsync(cancellationToken);
        await changed.Task.WaitAsync(TimeSpan.FromSeconds(15), cancellationToken);

        Assert.Equal(1, await lea.LiveTicksAsync());
        Assert.False(lea.Service.IsOffline);

        await stop.CancelAsync();
        await leaLoop.WaitAsync(TimeSpan.FromSeconds(15), cancellationToken);
    }

    [Fact]
    public async Task Repair_RebuildsTheHouseholdWhenTheServerLostEverything()
    {
        await using var server = await LocalServer.StartAsync();
        using var lea = await SyncedDevice.CreateAsync(server.CreateClient());
        using var tom = await SyncedDevice.CreateAsync(server.CreateClient());
        var cancellationToken = TestContext.Current.CancellationToken;
        var first = await lea.Household.Members.AddAsync("Léa", MemberColors.Bamboo, cancellationToken);
        var second = await lea.Household.Members.AddAsync("Tom", MemberColors.Mandarin, cancellationToken);
        var chore = await FirstChoreAsync(lea);
        await LinkAsync(lea, tom);
        await lea.Household.TickOnAsync(first, chore, TestHousehold.Monday);
        await lea.SyncAsync();
        await tom.SyncAsync();
        Assert.False(await lea.Service.RepairAsync(cancellationToken));
        Assert.False(await tom.Service.RepairAsync(cancellationToken));

        await tom.Household.TickOnAsync(second, chore, TestHousehold.Monday.AddDays(1));
        await tom.Service.PushAsync(cancellationToken);
        await server.LoseDataAsync();
        await lea.Household.TickOnAsync(first, chore, TestHousehold.Monday.AddDays(2));

        var failure = await Assert.ThrowsAsync<SyncServerException>(() => lea.Service.PullAsync(0, cancellationToken));
        Assert.Equal(SyncFailure.Refused, failure.Failure);

        Assert.True(await lea.Service.RepairAsync(cancellationToken));
        await lea.SyncAsync();
        Assert.True(await tom.Service.RepairAsync(cancellationToken));
        await tom.SyncAsync();
        await lea.SyncAsync();

        Assert.Equal(3, await lea.LiveTicksAsync());
        Assert.Equal(3, await tom.LiveTicksAsync());
        Assert.Equal(["Léa", "Tom"], await tom.NamesAsync());
        Assert.False(await lea.Service.RepairAsync(cancellationToken));
        Assert.False(await tom.Service.RepairAsync(cancellationToken));
        Assert.Equal(0, await lea.Store.CountPendingAsync(cancellationToken));
    }

    [Fact]
    public async Task Repair_NoticesAnOldBackupEvenWhenTheNumbersMatchAgain()
    {
        await using var server = await LocalServer.StartAsync();
        using var lea = await SyncedDevice.CreateAsync(server.CreateClient());
        using var tom = await SyncedDevice.CreateAsync(server.CreateClient());
        var cancellationToken = TestContext.Current.CancellationToken;
        var first = await lea.Household.Members.AddAsync("Léa", MemberColors.Bamboo, cancellationToken);
        var second = await lea.Household.Members.AddAsync("Tom", MemberColors.Mandarin, cancellationToken);
        var chore = await FirstChoreAsync(lea);
        await LinkAsync(lea, tom);
        await lea.SyncAsync();
        await tom.SyncAsync();
        var backup = await server.SaveDataAsync();

        await tom.Household.TickOnAsync(second, chore, TestHousehold.Monday);
        await tom.SyncAsync();
        await server.RestoreDataAsync(backup);
        await lea.Household.TickOnAsync(first, chore, TestHousehold.Monday.AddDays(1));
        await lea.SyncAsync();
        await tom.Service.PullAsync(0, cancellationToken);
        Assert.Equal(1, await tom.LiveTicksAsync());

        Assert.True(await tom.Service.RepairAsync(cancellationToken));
        await tom.SyncAsync();
        await lea.SyncAsync();

        Assert.Equal(2, await tom.LiveTicksAsync());
        Assert.Equal(2, await lea.LiveTicksAsync());
    }

    [Fact]
    public async Task Run_RebuildsALostHouseholdInTheBackground()
    {
        await using var server = await LocalServer.StartAsync();
        using var lea = await SyncedDevice.CreateAsync(server.CreateClient());
        using var tom = await SyncedDevice.CreateAsync(server.CreateClient());
        var cancellationToken = TestContext.Current.CancellationToken;
        var first = await lea.Household.Members.AddAsync("Léa", MemberColors.Bamboo, cancellationToken);
        var chore = await FirstChoreAsync(lea);
        await LinkAsync(lea, tom);
        await lea.Household.TickOnAsync(first, chore, TestHousehold.Monday);
        await lea.SyncAsync();
        await server.LoseDataAsync();
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var loops = Task.WhenAll(lea.Service.RunAsync(stop.Token), tom.Service.RunAsync(stop.Token));

        for (var attempt = 0; attempt < 200 && await tom.LiveTicksAsync() == 0; attempt++)
        {
            lea.Household.Clock.Advance(TimeSpan.FromSeconds(1));
            tom.Household.Clock.Advance(TimeSpan.FromSeconds(1));
            await Task.Delay(50, cancellationToken);
        }

        Assert.Equal(1, await tom.LiveTicksAsync());

        await stop.CancelAsync();
        await loops.WaitAsync(TimeSpan.FromSeconds(15), cancellationToken);
    }

    [Fact]
    public async Task Join_WithAWrongCode_ChangesNothing()
    {
        await using var server = await LocalServer.StartAsync();
        using var tom = await SyncedDevice.CreateAsync(server.CreateClient());
        var cancellationToken = TestContext.Current.CancellationToken;
        await tom.Household.Members.AddAsync("Tom", MemberColors.Mandarin, cancellationToken);

        Assert.Equal(JoinOutcome.UnknownCode, await tom.Service.JoinAsync("AAAA-AAAA", cancellationToken));
        Assert.Equal(JoinOutcome.UnknownCode, await tom.Service.JoinAsync("pas un code", cancellationToken));
        Assert.False(tom.Service.IsLinked);
        Assert.Equal(["Tom"], await tom.NamesAsync());
    }

    [Fact]
    public async Task Join_WithoutAServer_SaysOffline()
    {
        await using var server = await LocalServer.StartAsync();
        using var tom = await SyncedDevice.CreateAsync(server.CreateClient());
        await server.StopAsync();

        Assert.Equal(JoinOutcome.Offline, await tom.Service.JoinAsync("AAAA-AAAA", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task AnInviteCode_WorksOnlyOnce()
    {
        await using var server = await LocalServer.StartAsync();
        using var lea = await SyncedDevice.CreateAsync(server.CreateClient());
        using var tom = await SyncedDevice.CreateAsync(server.CreateClient());
        using var stranger = await SyncedDevice.CreateAsync(server.CreateClient());
        var cancellationToken = TestContext.Current.CancellationToken;
        await lea.Household.Members.AddAsync("Léa", MemberColors.Bamboo, cancellationToken);

        var code = await LinkAsync(lea, tom);

        Assert.Equal(JoinOutcome.UnknownCode, await stranger.Service.JoinAsync(code, cancellationToken));
        Assert.False(stranger.Service.IsLinked);
    }

    [Fact]
    public async Task Leave_StopsTheExchangeButKeepsTheData()
    {
        await using var server = await LocalServer.StartAsync();
        using var lea = await SyncedDevice.CreateAsync(server.CreateClient());
        using var tom = await SyncedDevice.CreateAsync(server.CreateClient());
        var cancellationToken = TestContext.Current.CancellationToken;
        var first = await lea.Household.Members.AddAsync("Léa", MemberColors.Bamboo, cancellationToken);
        var chore = await FirstChoreAsync(lea);
        await LinkAsync(lea, tom);

        await tom.Service.LeaveAsync(cancellationToken);
        await lea.Household.TickOnAsync(first, chore, TestHousehold.Monday);
        await lea.SyncAsync();
        await tom.SyncAsync();

        Assert.False(tom.Service.IsLinked);
        Assert.Equal(["Léa"], await tom.NamesAsync());
        Assert.Equal(0, await tom.LiveTicksAsync());
        Assert.False(await tom.Service.PushAsync(cancellationToken));
    }

    [Fact]
    public async Task Erase_ClosesTheHouseholdForEveryoneAndKeepsLocalData()
    {
        await using var server = await LocalServer.StartAsync();
        using var lea = await SyncedDevice.CreateAsync(server.CreateClient());
        using var tom = await SyncedDevice.CreateAsync(server.CreateClient());
        var cancellationToken = TestContext.Current.CancellationToken;
        var first = await lea.Household.Members.AddAsync("Léa", MemberColors.Bamboo, cancellationToken);
        await lea.Household.TickOnAsync(first, await FirstChoreAsync(lea), TestHousehold.Monday);
        await LinkAsync(lea, tom);
        await tom.SyncAsync();

        await lea.Service.EraseAsync(cancellationToken);

        Assert.False(lea.Service.IsLinked);
        Assert.Equal(1, await lea.LiveTicksAsync());
        var refusal = await Assert.ThrowsAsync<SyncServerException>(() => tom.Service.PullAsync(0, cancellationToken));
        Assert.Equal(SyncFailure.Refused, refusal.Failure);

        Assert.False(await tom.Service.RepairAsync(cancellationToken));
        Assert.False(tom.Service.IsLinked);
        Assert.Equal(1, await tom.LiveTicksAsync());

        await LinkAsync(tom, lea);
        Assert.Equal(1, await lea.LiveTicksAsync());
    }

    [Fact]
    public async Task Erase_ByBothDevices_Works()
    {
        await using var server = await LocalServer.StartAsync();
        using var lea = await SyncedDevice.CreateAsync(server.CreateClient());
        using var tom = await SyncedDevice.CreateAsync(server.CreateClient());
        var cancellationToken = TestContext.Current.CancellationToken;
        await lea.Household.Members.AddAsync("Léa", MemberColors.Bamboo, cancellationToken);
        await LinkAsync(lea, tom);

        await lea.Service.EraseAsync(cancellationToken);
        await tom.Service.EraseAsync(cancellationToken);
        await tom.Service.EraseAsync(cancellationToken);

        Assert.False(lea.Service.IsLinked);
        Assert.False(tom.Service.IsLinked);
    }

    [Fact]
    public async Task Join_AfterLeaving_BringsBackWhatThisDeviceHadShared()
    {
        await using var server = await LocalServer.StartAsync();
        using var lea = await SyncedDevice.CreateAsync(server.CreateClient());
        using var tom = await SyncedDevice.CreateAsync(server.CreateClient());
        var cancellationToken = TestContext.Current.CancellationToken;
        var first = await lea.Household.Members.AddAsync("Léa", MemberColors.Bamboo, cancellationToken);
        await lea.Household.Members.AddAsync("Tom", MemberColors.Mandarin, cancellationToken);
        await lea.Household.TickOnAsync(first, await FirstChoreAsync(lea), TestHousehold.Monday);
        await LinkAsync(lea, tom);

        await lea.Service.LeaveAsync(cancellationToken);
        await LinkAsync(tom, lea);

        Assert.True(lea.Service.IsLinked);
        Assert.Equal(["Léa", "Tom"], await lea.NamesAsync());
        Assert.Equal(1, await lea.LiveTicksAsync());
        Assert.Equal(await tom.PointsAsync(), await lea.PointsAsync());

        await lea.Household.TickOnAsync(first, await FirstChoreAsync(lea), TestHousehold.Monday.AddDays(1));
        await lea.SyncAsync();
        await tom.SyncAsync();

        Assert.Equal(2, await lea.LiveTicksAsync());
        Assert.Equal(2, await tom.LiveTicksAsync());
    }

    [Fact]
    public async Task WithoutAServer_NothingIsAvailable()
    {
        using var device = await SyncedDevice.CreateAsync(null);
        var cancellationToken = TestContext.Current.CancellationToken;

        Assert.False(device.Service.IsAvailable);
        Assert.False(await device.Service.PushAsync(cancellationToken));
        Assert.Equal(0, await device.Service.PullAsync(0, cancellationToken));
        await Assert.ThrowsAsync<InvalidOperationException>(() => device.Service.ShareAsync(cancellationToken));
    }

    internal static async Task<string> LinkAsync(SyncedDevice host, SyncedDevice guest)
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        using var invitation = await host.Service.InviteAsync(cancellationToken);
        Assert.Equal(9, invitation.DisplayCode.Length);

        var waiting = host.Service.WaitForGuestAsync(invitation, cancellationToken);
        var outcome = await guest.Service.JoinAsync(invitation.DisplayCode.ToLowerInvariant(), cancellationToken);

        Assert.Equal(JoinOutcome.Joined, outcome);
        Assert.True(await waiting);
        return invitation.Code;
    }

    private static async Task<string> FirstChoreAsync(SyncedDevice device) =>
        (await device.Household.Database.QueryStringsAsync("SELECT id FROM chores ORDER BY id LIMIT 1;"))[0];
}
