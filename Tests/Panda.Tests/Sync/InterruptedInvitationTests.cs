using System.Net;
using Panda.Core.Household;
using Panda.Core.Sync;

namespace Panda.Tests.Sync;

public sealed class InterruptedInvitationTests
{
    [Fact]
    public async Task Host_KeepsTheInvitationWhenTheConnectionDrops()
    {
        await using var server = await LocalServer.StartAsync();
        using var line = new FragileLine(server.Address);
        using var host = await CreateHostAsync(line.Client);
        using var guest = await SyncedDevice.CreateAsync(server.CreateClient());
        var cancellationToken = TestContext.Current.CancellationToken;
        using var invitation = await host.Service.InviteAsync(cancellationToken);

        line.IsCut = _ => true;
        var waiting = host.Service.WaitForGuestAsync(invitation, cancellationToken);
        var joining = guest.Service.JoinAsync(invitation.DisplayCode, cancellationToken);
        await Task.Delay(1500, cancellationToken);
        Assert.False(waiting.IsCompleted);
        Assert.False(joining.IsCompleted);
        line.IsCut = _ => false;

        Assert.Equal(JoinOutcome.Joined, await joining);
        Assert.True(await waiting);
        Assert.Equal(["Léa"], await guest.NamesAsync());
    }

    [Fact]
    public async Task Host_KnowsTheGuestJoinedWhenTheConfirmationIsLost()
    {
        await using var server = await LocalServer.StartAsync();
        using var line = new FragileLine(server.Address);
        using var host = await CreateHostAsync(line.Client);
        using var guest = await SyncedDevice.CreateAsync(server.CreateClient());
        var cancellationToken = TestContext.Current.CancellationToken;
        using var invitation = await host.Service.InviteAsync(cancellationToken);

        line.LosesAnswer = request => request.Method == HttpMethod.Put;
        var waiting = host.Service.WaitForGuestAsync(invitation, cancellationToken);

        Assert.Equal(JoinOutcome.Joined, await guest.Service.JoinAsync(invitation.DisplayCode, cancellationToken));
        Assert.True(await waiting);
    }

    [Theory]
    [InlineData("/answer")]
    [InlineData("/changes")]
    public async Task Guest_CanTryTheSameCodeAgain(string cutPath)
    {
        await using var server = await LocalServer.StartAsync();
        using var line = new FragileLine(server.Address);
        using var host = await CreateHostAsync(server.CreateClient());
        using var guest = await SyncedDevice.CreateAsync(line.Client);
        var cancellationToken = TestContext.Current.CancellationToken;
        using var invitation = await host.Service.InviteAsync(cancellationToken);
        var waiting = host.Service.WaitForGuestAsync(invitation, cancellationToken);

        line.IsCut = request => request.RequestUri!.AbsolutePath.EndsWith(cutPath, StringComparison.Ordinal);
        Assert.Equal(JoinOutcome.Offline, await guest.Service.JoinAsync(invitation.DisplayCode, cancellationToken));
        Assert.False(guest.Service.IsLinked);
        line.IsCut = _ => false;

        Assert.Equal(JoinOutcome.Joined, await guest.Service.JoinAsync(invitation.DisplayCode, cancellationToken));
        Assert.True(await waiting);
        Assert.Equal(["Léa"], await guest.NamesAsync());
    }

    [Theory]
    [InlineData(502)]
    [InlineData(521)]
    [InlineData(522)]
    [InlineData(530)]
    public async Task AnUnreachableServerBehindItsProxy_CountsAsOffline(int status)
    {
        using var client = new HttpClient(new FixedAnswer((HttpStatusCode)status)) { BaseAddress = new Uri("https://panda.example.org/") };
        var server = new HttpSyncServer(client);

        var failure = await Assert.ThrowsAsync<SyncServerException>(
            () => server.CreateHouseholdAsync("household", "hash", TestContext.Current.CancellationToken));

        Assert.Equal(SyncFailure.Offline, failure.Failure);
    }

    private static async Task<SyncedDevice> CreateHostAsync(ISyncServer server)
    {
        var host = await SyncedDevice.CreateAsync(server);
        await host.Household.Members.AddAsync("Léa", MemberColors.Bamboo, TestContext.Current.CancellationToken);
        return host;
    }

    private sealed class FixedAnswer(HttpStatusCode status) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(status));
    }

    private sealed class FragileLine : DelegatingHandler
    {
        private readonly HttpClient _http;

        public FragileLine(string address)
            : base(new SocketsHttpHandler())
        {
            _http = new HttpClient(this, disposeHandler: false) { BaseAddress = HttpSyncServer.ParseAddress(address) };
            Client = new HttpSyncServer(_http);
        }

        public HttpSyncServer Client { get; }

        public Func<HttpRequestMessage, bool> IsCut { get; set; } = _ => false;

        public Func<HttpRequestMessage, bool> LosesAnswer { get; set; } = _ => false;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (IsCut(request))
            {
                throw new HttpRequestException("The connection was lost.");
            }

            var response = await base.SendAsync(request, cancellationToken);
            if (LosesAnswer(request))
            {
                response.Dispose();
                throw new HttpRequestException("The connection was lost.");
            }

            return response;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _http.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
