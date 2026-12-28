using Dapper;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Panda.Core.Catalog;
using Panda.Core.Data;
using Panda.Core.Sync;
using Panda.Server;

namespace Panda.Tests.Sync;

internal sealed class LocalServer : IAsyncDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "panda-tests", $"serveur-{Guid.NewGuid():N}");
    private readonly List<HttpClient> _clients = [];
    private WebApplication? _app;

    public string Address { get; private set; } = string.Empty;

    public static async Task<LocalServer> StartAsync(params (string Key, string Value)[] settings)
    {
        var server = new LocalServer();
        await server.RestartAsync(settings);
        return server;
    }

    public async Task RestartAsync(params (string Key, string Value)[] settings)
    {
        var values = new Dictionary<string, string?> { ["Panda:DataDirectory"] = _directory };
        foreach (var (key, value) in settings)
        {
            values[$"Panda:{key}"] = value;
        }

        _app = PandaServer.Create([], builder =>
        {
            builder.WebHost.UseUrls(Address.Length == 0 ? "http://127.0.0.1:0" : Address);
            builder.Logging.ClearProviders();
            builder.Configuration.AddInMemoryCollection(values);
        });

        await _app.StartAsync(TestContext.Current.CancellationToken);
        Address = _app.Urls.First();
    }

    public async Task StopAsync()
    {
        if (_app is not null)
        {
            await _app.StopAsync(TestContext.Current.CancellationToken);
            await _app.DisposeAsync();
            _app = null;
        }
    }

    public async Task<List<string>> ReadInvitesAsync()
    {
        await using var connection = new SqliteConnection($"Data Source={Path.Combine(_directory, ServerStore.DatabaseFileName)};Mode=ReadOnly");
        return [.. await connection.QueryAsync<string>("SELECT code_hash FROM invites ORDER BY code_hash;")];
    }

    public async Task LoseDataAsync()
    {
        await StopAsync();
        SqliteConnection.ClearAllPools();
        Directory.Delete(_directory, recursive: true);
        await RestartAsync();
    }

    public async Task<byte[]> SaveDataAsync()
    {
        await StopAsync();
        SqliteConnection.ClearAllPools();
        var data = await File.ReadAllBytesAsync(Path.Combine(_directory, ServerStore.DatabaseFileName), TestContext.Current.CancellationToken);
        await RestartAsync();
        return data;
    }

    public async Task RestoreDataAsync(byte[] data)
    {
        await StopAsync();
        SqliteConnection.ClearAllPools();
        Directory.Delete(_directory, recursive: true);
        Directory.CreateDirectory(_directory);
        await File.WriteAllBytesAsync(Path.Combine(_directory, ServerStore.DatabaseFileName), data, TestContext.Current.CancellationToken);
        await RestartAsync();
    }

    public HttpClient CreateHttpClient()
    {
        var client = new HttpClient { BaseAddress = HttpSyncServer.ParseAddress(Address), Timeout = TimeSpan.FromSeconds(60) };
        _clients.Add(client);
        return client;
    }

    public HttpSyncServer CreateClient() => new(CreateHttpClient());

    public async ValueTask DisposeAsync()
    {
        foreach (var client in _clients)
        {
            client.Dispose();
        }

        if (_app is not null)
        {
            await _app.StopAsync();
            await _app.DisposeAsync();
        }

        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }
}

internal sealed class SyncedDevice : IDisposable
{
    private SyncedDevice(TestHousehold household, ISyncServer? server)
    {
        Household = household;
        Store = new SyncStore(household.Database.ConnectionFactory, household.Clock);
        Service = new SyncService(
            Store,
            server,
            new CatalogSynchronizer(household.Database.ConnectionFactory, ChoreCatalog.Embedded, household.Clock),
            new DatabaseBackup(household.Database.ConnectionFactory, household.Database.BackupsDirectory, household.Clock),
            household.Clock);
    }

    public TestHousehold Household { get; }

    public SyncStore Store { get; }

    public SyncService Service { get; }

    public static async Task<SyncedDevice> CreateAsync(ISyncServer? server)
    {
        var device = new SyncedDevice(await TestHousehold.CreateAsync(), server);
        await device.Service.InitializeAsync(TestContext.Current.CancellationToken);
        return device;
    }

    public async Task SyncAsync()
    {
        await Service.PushAsync(TestContext.Current.CancellationToken);
        await Service.PullAsync(0, TestContext.Current.CancellationToken);
    }

    public Task<List<string>> NamesAsync() =>
        Household.Database.QueryStringsAsync("SELECT name FROM members WHERE deleted_at IS NULL ORDER BY position, id;");

    public Task<long> LiveTicksAsync() =>
        Household.Database.ExecuteScalarAsync("SELECT COUNT(*) FROM ticks WHERE deleted_at IS NULL;");

    public Task<long> PointsAsync() =>
        Household.Database.ExecuteScalarAsync("SELECT COALESCE(SUM(points), 0) FROM ticks WHERE deleted_at IS NULL;");

    public void Dispose()
    {
        Service.Dispose();
        Household.Dispose();
    }
}
