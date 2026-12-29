using Panda.Tests.Sync;

namespace Panda.Tests.ViewModels;

[Collection(TestApp.Collection)]
public sealed class HouseholdSessionTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AfterAnUpdate_OnlyASharedHouseholdKeepsTheLastProfile(bool isShared)
    {
        await using var server = await LocalServer.StartAsync();
        using var app = await TestApp.CreateAsync(server: server.CreateClient());
        var cancellationToken = TestContext.Current.CancellationToken;
        if (isShared)
        {
            await app.Sync.ShareAsync(cancellationToken);
        }

        app.Store.Settings.ActiveMemberId = app.Tom.Id;
        app.Store.Settings.IsMemberSettled = false;
        await app.Session.ReloadAsync(cancellationToken);

        var expected = isShared ? app.Tom : app.Lea;
        Assert.Equal(expected.Id, app.Session.ActiveMemberId);
        Assert.Equal(expected.Id, app.Store.Settings.ActiveMemberId);
        Assert.Equal(expected.Name, app.Session.Players[0].Name);
        Assert.True(app.Store.Settings.IsMemberSettled);
        Assert.True(app.Session.IsMemberLocked);
    }

    [Fact]
    public async Task OnceSettled_LeavingTheHouseholdKeepsMyProfile()
    {
        using var app = await TestApp.CreateAsync();
        app.Store.Settings.ActiveMemberId = app.Tom.Id;

        await app.Session.ReloadAsync(TestContext.Current.CancellationToken);

        Assert.Equal(app.Tom.Id, app.Session.ActiveMemberId);
        Assert.Equal("Tom", app.Session.Players[0].Name);
    }
}
