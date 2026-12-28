using Panda.Core.Household;
using Panda.Core.Localization;
using Panda.Core.Sync;
using Panda.Tests.Sync;

namespace Panda.Tests.ViewModels;

[Collection(TestApp.Collection)]
public sealed class SharingViewModelTests
{
    [Fact]
    public async Task WithoutAServer_NothingIsOffered()
    {
        using var app = await TestApp.CreateAsync();

        await app.Sharing.InviteCommand.ExecuteAsync(null);
        await app.Sharing.OpenJoinCommand.ExecuteAsync(null);

        Assert.False(app.Sharing.IsAvailable);
        Assert.False(app.Sharing.IsLinked);
        Assert.False(app.Sharing.IsPanelOpen);
        Assert.Equal(string.Empty, app.Sharing.Status);
    }

    [Fact]
    public async Task Invite_ShowsACodeThenCelebrates()
    {
        await using var server = await LocalServer.StartAsync();
        using var app = await TestApp.CreateAsync(server: server.CreateClient());
        using var guest = await SyncedDevice.CreateAsync(server.CreateClient());

        var inviting = app.InviteAsync();
        await TestApp.WaitForAsync(() => app.Sharing.InviteCode.Length > 0);

        Assert.True(app.Sharing.IsInviteVisible);
        Assert.True(app.Sharing.IsLinked);
        Assert.Equal(Strings.Sharing_Status_Synced, app.Sharing.Status);
        Assert.Matches("^[A-Z2-9]{4}-[A-Z2-9]{4}$", app.Sharing.InviteCode);
        Assert.Equal(Strings.Invite_Waiting, app.Sharing.InviteMessage);
        Assert.Contains("10:15", app.Sharing.InviteHint, StringComparison.Ordinal);
        Assert.False(app.Sharing.IsInviteDone);

        var outcome = await guest.Service.JoinAsync(app.Sharing.InviteCode, TestContext.Current.CancellationToken);
        await inviting;

        Assert.Equal(JoinOutcome.Joined, outcome);
        Assert.True(app.Sharing.IsInviteDone);
        Assert.Equal(Strings.Invite_Done, app.Sharing.InviteMessage);
        Assert.Equal(["Léa", "Tom"], await guest.NamesAsync());

        app.Main.ClosePanelCommand.Execute(null);
        Assert.False(app.Sharing.IsPanelOpen);
    }

    [Fact]
    public async Task Invite_AsksWhoFirst_ThenKeepsThatPerson()
    {
        await using var server = await LocalServer.StartAsync();
        using var app = await TestApp.CreateAsync(server: server.CreateClient());
        await app.Settings.RefreshAsync(TestContext.Current.CancellationToken);
        app.Session.SetActive(app.Tom.Id);

        await app.Sharing.InviteCommand.ExecuteAsync(null);
        Assert.True(app.Sharing.IsWhoVisible);
        app.Main.ClosePanelCommand.Execute(null);
        Assert.False(app.Sharing.IsWhoVisible);
        Assert.False(app.Sharing.IsLinked);
        Assert.Equal(app.Tom.Id, app.Session.ActiveMemberId);

        await app.Sharing.InviteCommand.ExecuteAsync(null);
        var inviting = app.Sharing.ChooseCommand.ExecuteAsync(app.Sharing.Profiles.Single(profile => profile.MemberId == app.Lea.Id));
        await TestApp.WaitForAsync(() => app.Sharing.InviteCode.Length > 0);
        Assert.False(app.Sharing.IsWhoVisible);
        Assert.True(app.Settings.IsMemberLocked);
        Assert.Equal([true, false], app.Settings.Members.Select(member => member.IsActive));
        Assert.Equal([true, false], app.Settings.Members.Select(member => member.CanActivate));

        app.Settings.Members[1].ActivateCommand.Execute(null);
        Assert.Equal(app.Lea.Id, app.Session.ActiveMemberId);

        app.Sharing.CloseCommand.Execute(null);
        await inviting.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        await app.Sharing.LeaveCommand.ExecuteAsync(null);
        Assert.False(app.Settings.IsMemberLocked);
        app.Settings.Members[1].ActivateCommand.Execute(null);
        Assert.Equal(app.Tom.Id, app.Session.ActiveMemberId);
    }

    [Fact]
    public async Task Join_ClosedWithoutAnswering_AllowsOneChoiceInTheHousehold()
    {
        await using var server = await LocalServer.StartAsync();
        using var host = await TestApp.CreateAsync(server: server.CreateClient());
        using var guest = await TestApp.CreateAsync(withMembers: false, server: server.CreateClient());
        var inviting = host.InviteAsync();
        await TestApp.WaitForAsync(() => host.Sharing.InviteCode.Length > 0);
        await guest.Sharing.OpenJoinCommand.ExecuteAsync(null);
        guest.Sharing.JoinCode = host.Sharing.InviteCode;
        await guest.Sharing.JoinCommand.ExecuteAsync(null);
        await inviting;

        guest.Sharing.CloseCommand.Execute(null);
        await guest.Settings.RefreshAsync(TestContext.Current.CancellationToken);
        Assert.False(guest.Settings.IsMemberLocked);
        Assert.All(guest.Settings.Members, member => Assert.True(member.CanActivate));

        guest.Settings.Members[1].ActivateCommand.Execute(null);
        Assert.True(guest.Settings.IsMemberLocked);
        Assert.Equal(["Tom", "Léa"], guest.Settings.Members.Select(member => member.Name));
        guest.Settings.Members[1].ActivateCommand.Execute(null);
        Assert.Equal(host.Tom.Id, guest.Session.ActiveMemberId);
    }

    [Fact]
    public async Task Invite_Closed_StopsWaiting()
    {
        await using var server = await LocalServer.StartAsync();
        using var app = await TestApp.CreateAsync(server: server.CreateClient());

        var inviting = app.InviteAsync();
        await TestApp.WaitForAsync(() => app.Sharing.InviteCode.Length > 0);
        app.Sharing.CloseCommand.Execute(null);
        await inviting.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        Assert.False(app.Sharing.IsInviteVisible);
        Assert.False(app.Sharing.IsInviteDone);
        Assert.True(app.Sharing.IsLinked);
    }

    [Fact]
    public async Task Invite_WithoutConnection_SaysSo()
    {
        await using var server = await LocalServer.StartAsync();
        using var app = await TestApp.CreateAsync(server: server.CreateClient());
        await server.StopAsync();

        await app.InviteAsync();

        Assert.True(app.Sharing.IsInviteVisible);
        Assert.Equal(string.Empty, app.Sharing.InviteCode);
        Assert.Equal(Strings.Sharing_Error_Offline, app.Sharing.InviteMessage);
        Assert.False(app.Sharing.IsLinked);
    }

    [Fact]
    public async Task Join_FromTheWelcomeScreen_OpensTheSharedHousehold()
    {
        await using var server = await LocalServer.StartAsync();
        using var host = await SyncedDevice.CreateAsync(server.CreateClient());
        using var app = await TestApp.CreateAsync(withMembers: false, server: server.CreateClient());
        var cancellationToken = TestContext.Current.CancellationToken;
        var lea = await host.Household.Members.AddAsync("Léa", MemberColors.Bamboo, cancellationToken);
        var tom = await host.Household.Members.AddAsync("Tom", MemberColors.Mandarin, cancellationToken);
        await host.Household.TickOnAsync(lea, (await host.Household.Database.QueryStringsAsync("SELECT id FROM chores ORDER BY id LIMIT 1;"))[0], TestHousehold.Monday);
        await app.Main.InitializeAsync(cancellationToken);
        Assert.True(app.Main.IsWelcomeVisible);

        await app.Sharing.OpenJoinCommand.ExecuteAsync(null);
        Assert.True(app.Sharing.IsJoinVisible);
        Assert.False(app.Sharing.WillReplace);
        Assert.False(app.Sharing.JoinCommand.CanExecute(null));

        using var invitation = await host.Service.InviteAsync(cancellationToken);
        var waiting = host.Service.WaitForGuestAsync(invitation, cancellationToken);
        app.Sharing.JoinCode = invitation.DisplayCode.ToLowerInvariant();
        Assert.True(app.Sharing.JoinCommand.CanExecute(null));
        await app.Sharing.JoinCommand.ExecuteAsync(null);

        Assert.True(await waiting);
        Assert.Equal(string.Empty, app.Sharing.JoinError);
        Assert.False(app.Sharing.IsJoinVisible);
        Assert.True(app.Sharing.IsWhoVisible);
        Assert.True(app.Sharing.IsLinked);
        Assert.Equal(["Léa", "Tom"], app.Sharing.Profiles.Select(profile => profile.Name));
        await TestApp.WaitForAsync(() => !app.Main.IsWelcomeVisible);
        await TestApp.WaitForAsync(() => app.Home.Left is not null && app.Home.Right is not null);
        Assert.Equal(1, app.Home.Left!.Points + app.Home.Right!.Points > 0 ? 1 : 0);

        app.Sharing.ChooseCommand.Execute(app.Sharing.Profiles[1]);

        Assert.False(app.Sharing.IsPanelOpen);
        Assert.Equal(tom.Id, app.Session.ActiveMemberId);
        Assert.Equal(tom.Id, app.Store.Settings.ActiveMemberId);
        Assert.True(app.Session.IsMemberLocked);
        await app.Settings.RefreshAsync(cancellationToken);
        Assert.Equal(["Tom", "Léa"], app.Settings.Members.Select(member => member.Name));
        Assert.Equal([true, false], app.Settings.Members.Select(member => member.CanActivate));
    }

    [Fact]
    public async Task Join_WithAWrongCode_ExplainsAndStaysOpen()
    {
        await using var server = await LocalServer.StartAsync();
        using var app = await TestApp.CreateAsync(server: server.CreateClient());

        await app.Sharing.OpenJoinCommand.ExecuteAsync(null);
        Assert.True(app.Sharing.WillReplace);

        app.Sharing.JoinCode = "AAAA-AAA";
        Assert.False(app.Sharing.JoinCommand.CanExecute(null));

        app.Sharing.JoinCode = "AAAA-AAAA";
        await app.Sharing.JoinCommand.ExecuteAsync(null);

        Assert.Equal(Strings.Join_Error_Unknown, app.Sharing.JoinError);
        Assert.True(app.Sharing.IsJoinVisible);
        Assert.False(app.Sharing.IsJoining);
        Assert.False(app.Sharing.IsLinked);
        Assert.Equal(2, app.Session.Members.Count);

        app.Main.ClosePanelCommand.Execute(null);
        Assert.False(app.Sharing.IsJoinVisible);
    }

    [Fact]
    public async Task Scan_OfTheInvitationQrCode_JoinsTheHousehold()
    {
        await using var server = await LocalServer.StartAsync();
        using var host = await TestApp.CreateAsync(server: server.CreateClient());
        using var guest = await TestApp.CreateAsync(withMembers: false, server: server.CreateClient());

        var inviting = host.InviteAsync();
        await TestApp.WaitForAsync(() => host.Sharing.InviteQr is not null);
        var scanned = QrReader.Read(host.Sharing.InviteQr!);
        Assert.Equal($"PANDA:{host.Sharing.InviteCode}", scanned);

        await guest.Sharing.OpenJoinCommand.ExecuteAsync(null);
        await guest.Sharing.AcceptScanAsync(scanned);
        await inviting;

        Assert.Equal(string.Empty, guest.Sharing.JoinError);
        Assert.False(guest.Sharing.IsJoinVisible);
        Assert.True(guest.Sharing.IsLinked);
        Assert.Equal(["Léa", "Tom"], guest.Sharing.Profiles.Select(profile => profile.Name));
        Assert.True(host.Sharing.IsInviteDone);
    }

    [Fact]
    public async Task Scan_OfSomethingElse_ExplainsAndStaysOpen()
    {
        await using var server = await LocalServer.StartAsync();
        using var app = await TestApp.CreateAsync(server: server.CreateClient());

        await app.Sharing.AcceptScanAsync("PANDA:ABCD-EFGH");
        Assert.Equal(string.Empty, app.Sharing.JoinCode);

        await app.Sharing.OpenJoinCommand.ExecuteAsync(null);
        await app.Sharing.AcceptScanAsync("https://example.com");

        Assert.Equal(Strings.Join_Error_Scan, app.Sharing.JoinError);
        Assert.Equal(string.Empty, app.Sharing.JoinCode);
        Assert.True(app.Sharing.IsJoinVisible);
        Assert.False(app.Sharing.IsLinked);

        app.Sharing.ReportScanUnavailable();
        Assert.Equal(Strings.Join_Error_NoScanner, app.Sharing.JoinError);
    }

    [Fact]
    public async Task Invite_Expired_RemovesTheQrCode()
    {
        await using var server = await LocalServer.StartAsync();
        using var app = await TestApp.CreateAsync(server: server.CreateClient());

        var inviting = app.InviteAsync();
        await TestApp.WaitForAsync(() => app.Sharing.InviteQr is not null);
        Assert.Equal(21, app.Sharing.InviteQr!.Size);

        app.Sharing.InviteCode = string.Empty;
        Assert.Null(app.Sharing.InviteQr);

        app.Sharing.CloseCommand.Execute(null);
        await inviting.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Leave_AsksFirst()
    {
        await using var server = await LocalServer.StartAsync();
        using var app = await TestApp.CreateAsync(server: server.CreateClient());
        await app.Sync.ShareAsync(TestContext.Current.CancellationToken);
        app.Sharing.Refresh();
        Assert.True(app.Sharing.IsLinked);

        app.Sharing.AskLeaveCommand.Execute(null);
        Assert.True(app.Sharing.IsLeaveAsked);
        app.Sharing.CancelLeaveCommand.Execute(null);
        Assert.False(app.Sharing.IsLeaveAsked);
        Assert.True(app.Sharing.IsLinked);

        app.Sharing.AskLeaveCommand.Execute(null);
        await app.Sharing.LeaveCommand.ExecuteAsync(null);

        Assert.False(app.Sharing.IsLinked);
        Assert.False(app.Sharing.IsLeaveAsked);
        Assert.Equal(string.Empty, app.Sharing.Status);
        Assert.Equal(2, app.Session.Members.Count);
    }

    [Fact]
    public async Task Erase_SaysWhenTheServerIsUnreachableThenWorks()
    {
        await using var server = await LocalServer.StartAsync();
        using var app = await TestApp.CreateAsync(server: server.CreateClient());
        await app.Sync.ShareAsync(TestContext.Current.CancellationToken);
        app.Sharing.Refresh();
        app.Sharing.AskLeaveCommand.Execute(null);

        await server.StopAsync();
        await app.Sharing.EraseCommand.ExecuteAsync(null);

        Assert.Equal(Strings.Sharing_Error_Offline, app.Sharing.LeaveError);
        Assert.True(app.Sharing.IsLinked);
        Assert.True(app.Sharing.IsLeaveAsked);

        await server.RestartAsync();
        await app.Sharing.EraseCommand.ExecuteAsync(null);

        Assert.Equal(string.Empty, app.Sharing.LeaveError);
        Assert.False(app.Sharing.IsLinked);
        Assert.False(app.Sharing.IsLeaveAsked);
    }

    [Fact]
    public async Task ChangesFromTheOtherDevice_ShowAfterAReload()
    {
        await using var server = await LocalServer.StartAsync();
        using var app = await TestApp.CreateAsync(server: server.CreateClient());
        using var guest = await SyncedDevice.CreateAsync(server.CreateClient());
        var cancellationToken = TestContext.Current.CancellationToken;
        await app.Main.InitializeAsync(cancellationToken);
        using (var invitation = await app.Sync.InviteAsync(cancellationToken))
        {
            var waiting = app.Sync.WaitForGuestAsync(invitation, cancellationToken);
            Assert.Equal(JoinOutcome.Joined, await guest.Service.JoinAsync(invitation.Code, cancellationToken));
            Assert.True(await waiting);
        }

        var chore = (await guest.Household.Database.QueryStringsAsync("SELECT id FROM chores WHERE is_hidden = 0 ORDER BY id LIMIT 1;"))[0];
        await guest.Household.TickOnAsync(app.Tom, chore, TestHousehold.Monday);
        guest.Household.Clock.Set(new DateTimeOffset(2026, 12, 23, 12, 0, 0, TimeSpan.Zero));
        await guest.Household.Members.UpdateAsync(app.Tom.Id, "Thomas", MemberColors.Lagoon, cancellationToken);
        await guest.SyncAsync();

        Assert.True(await app.Sync.PullAsync(0, cancellationToken) > 0);
        await app.Main.ReloadAsync(cancellationToken);

        var tom = new[] { app.Home.Left, app.Home.Right }.Single(player => player?.MemberId == app.Tom.Id)!;
        Assert.Equal("Thomas", tom.Name);
        Assert.True(tom.Points > 0);
    }

    [Fact]
    public async Task Offline_IsShownInTheStatus()
    {
        await using var server = await LocalServer.StartAsync();
        using var app = await TestApp.CreateAsync(server: server.CreateClient());
        var cancellationToken = TestContext.Current.CancellationToken;
        await app.Sync.ShareAsync(cancellationToken);
        await server.StopAsync();
        using var runner = new SyncRunner(app.Sync);

        runner.Start();
        await TestApp.WaitForAsync(() => app.Sync.IsOffline);
        app.Sharing.Refresh();

        Assert.True(runner.IsRunning);
        Assert.True(app.Sharing.IsOffline);
        Assert.Equal(Strings.Sharing_Status_Offline, app.Sharing.Status);
    }
}
