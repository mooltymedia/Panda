using System.Security.Cryptography;
using System.Text;
using Dapper;
using Microsoft.Data.Sqlite;
using Panda.Core.Catalog;
using Panda.Core.Configuration;
using Panda.Core.Data;
using Panda.Core.Data.Migrations;
using Panda.Core.Sync;

namespace Panda.Core.Cloud;

public sealed class CloudBackup(
    ICloudStore store,
    CloudBackupOptions options,
    ISqliteConnectionFactory connectionFactory,
    IDatabaseMigrator migrator,
    ICatalogSynchronizer catalog,
    DatabaseBackup localBackup,
    SyncService sync,
    IPandaSettingsStore settings,
    TimeProvider timeProvider) : IDisposable
{
    public const string BeforeRestoreLabel = "avant-reprise";

    private const string KeyPrefix = "backup.";

    private const string CountMembersSql = "SELECT COUNT(*) FROM members WHERE deleted_at IS NULL;";

    private const string ForgetActivitySql = "UPDATE sync_state SET last_synced_at = NULL, cursor_proof = NULL WHERE id = 1;";

    private const string ForgetLinkSql =
        """
        PRAGMA secure_delete = ON;
        UPDATE sync_state
        SET household_id = NULL, household_key = NULL, cursor = 0, is_tracking = 0
        WHERE id = 1;
        DELETE FROM sync_outbox;
        VACUUM;
        """;

    private readonly SemaphoreSlim _gate = new(1, 1);

    public event EventHandler? Changed
    {
        add => store.Changed += value;
        remove => store.Changed -= value;
    }

    public bool IsSupported => store.IsSupported;

    public bool IsFull { get; private set; }

    public bool IsOn => settings.Settings.KeepsBackup;

    public CloudBackupPlace Place => options.Place;

    private string OwnKey => KeyPrefix + options.InstallationId;

    public CloudBackupInfo? FindOwn() => store.IsSupported ? CloudBackupFile.ReadInfo(store.Read(OwnKey)) : null;

    public CloudBackupEntry? FindOther() => FindOthers().FirstOrDefault(entry => entry.Info.SchemaVersion <= migrator.LatestVersion);

    public async Task<CloudBackupSaveResult> SaveAsync(CancellationToken cancellationToken = default)
    {
        if (!store.IsSupported)
        {
            return CloudBackupSaveResult.Unsupported;
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            var result = await SaveCurrentAsync(cancellationToken);
            IsFull = result == CloudBackupSaveResult.TooLarge || store.IsFull;
            return result;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task EraseAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            foreach (var key in store.Keys.Where(key => key.StartsWith(KeyPrefix, StringComparison.Ordinal)))
            {
                store.Remove(key);
            }

            settings.Settings.KeepsBackup = false;
            settings.Save();
            IsFull = false;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task TurnOnAsync(CancellationToken cancellationToken = default)
    {
        settings.Settings.KeepsBackup = true;
        settings.Save();
        await SaveAsync(cancellationToken);
    }

    public async Task RestoreAsync(CloudBackupEntry entry, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entry);

        await _gate.WaitAsync(cancellationToken);
        try
        {
            var content = store.Read(entry.Key) ?? throw new InvalidDataException("The backup is no longer available.");
            var info = CloudBackupFile.ReadInfo(content) ?? throw new InvalidDataException("The backup cannot be read.");
            var path = GetWorkPath();
            try
            {
                await using (var file = File.Create(path))
                {
                    CloudBackupFile.Unpack(content, file);
                }

                await using var source = await OpenFileAsync(path, cancellationToken);
                await EnsureIsUsableAsync(source, cancellationToken);

                await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
                if (await CountAsync(connection, CountMembersSql, cancellationToken) > 0)
                {
                    await localBackup.CreateAsync(BeforeRestoreLabel, cancellationToken);
                }

                source.BackupDatabase(connection);
                await connection.ExecuteAsync(new CommandDefinition("PRAGMA journal_mode = WAL;", cancellationToken: cancellationToken));
            }
            finally
            {
                File.Delete(path);
            }

            await migrator.MigrateAsync(cancellationToken);
            await catalog.SynchronizeAsync(cancellationToken);
            settings.Settings.ActiveMemberId = info.ActiveMemberId;
            settings.Save();
            await sync.ReopenAsNewDeviceAsync(cancellationToken);

            if (await SaveCurrentAsync(cancellationToken) is CloudBackupSaveResult.Saved or CloudBackupSaveResult.Unchanged)
            {
                store.Remove(entry.Key);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public void Dispose() => _gate.Dispose();

    private static async Task<SqliteConnection> OpenFileAsync(string path, CancellationToken cancellationToken)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
        await connection.OpenAsync(cancellationToken);
        return connection;
    }

    private static Task<int> CountAsync(SqliteConnection connection, string sql, CancellationToken cancellationToken) =>
        connection.ExecuteScalarAsync<int>(new CommandDefinition(sql, cancellationToken: cancellationToken));

    private async Task<CloudBackupSaveResult> SaveCurrentAsync(CancellationToken cancellationToken)
    {
        if (!IsOn)
        {
            return CloudBackupSaveResult.TurnedOff;
        }

        var activeMemberId = settings.Settings.ActiveMemberId;
        List<string> members;
        int tickCount;
        int schemaVersion;
        bool wasShared;
        byte[] database;
        var path = GetWorkPath();
        try
        {
            await using (var connection = await connectionFactory.OpenConnectionAsync(cancellationToken))
            {
                if (await CountAsync(connection, CountMembersSql, cancellationToken) == 0)
                {
                    return CloudBackupSaveResult.NothingToSave;
                }

                await connection.ExecuteAsync(new CommandDefinition("VACUUM INTO @path", new { path }, cancellationToken: cancellationToken));
            }

            await using (var snapshot = await OpenFileAsync(path, cancellationToken))
            {
                wasShared = await CountAsync(snapshot, "SELECT COUNT(*) FROM sync_state WHERE household_id IS NOT NULL;", cancellationToken) > 0;
                await snapshot.ExecuteAsync(new CommandDefinition(ForgetActivitySql, cancellationToken: cancellationToken));
                if (!options.KeepsLink)
                {
                    await snapshot.ExecuteAsync(new CommandDefinition(ForgetLinkSql, cancellationToken: cancellationToken));
                }

                members = [.. await snapshot.QueryAsync<string>(new CommandDefinition(
                    "SELECT name FROM members WHERE deleted_at IS NULL ORDER BY position, id;", cancellationToken: cancellationToken))];
                tickCount = await CountAsync(snapshot, "SELECT COUNT(*) FROM ticks WHERE deleted_at IS NULL;", cancellationToken);
                schemaVersion = await CountAsync(snapshot, "PRAGMA user_version;", cancellationToken);
            }

            database = await File.ReadAllBytesAsync(path, cancellationToken);
        }
        finally
        {
            File.Delete(path);
        }

        var fingerprint = Convert.ToHexString(SHA256.HashData([.. database, .. Encoding.UTF8.GetBytes($"{activeMemberId}|{wasShared}")]));
        if (FindOwn()?.Fingerprint == fingerprint)
        {
            return CloudBackupSaveResult.Unchanged;
        }

        var content = CloudBackupFile.Pack(
            new CloudBackupInfo(
                timeProvider.GetUtcNow(), schemaVersion, members, tickCount, activeMemberId, wasShared, options.KeepsLink, fingerprint),
            database);
        if (content.Length > options.Capacity)
        {
            return CloudBackupSaveResult.TooLarge;
        }

        MakeRoom(content.Length);
        store.Write(OwnKey, content);
        return CloudBackupSaveResult.Saved;
    }

    private List<CloudBackupEntry> FindOthers() => store.IsSupported
        ? [.. store.Keys
            .Where(key => key.StartsWith(KeyPrefix, StringComparison.Ordinal) && key != OwnKey)
            .Select(key => (Key: key, Info: CloudBackupFile.ReadInfo(store.Read(key))))
            .Where(entry => entry.Info is not null)
            .Select(entry => new CloudBackupEntry(entry.Key, entry.Info!))
            .OrderByDescending(entry => entry.Info.SavedAt)]
        : [];

    private void MakeRoom(int length)
    {
        var used = length;
        foreach (var other in FindOthers())
        {
            used += store.Read(other.Key)?.Length ?? 0;
            if (used > options.Capacity)
            {
                store.Remove(other.Key);
            }
        }
    }

    private async Task EnsureIsUsableAsync(SqliteConnection source, CancellationToken cancellationToken)
    {
        var check = await source.ExecuteScalarAsync<string>(new CommandDefinition("PRAGMA quick_check;", cancellationToken: cancellationToken));
        if (check != "ok")
        {
            throw new InvalidDataException("The backup is damaged.");
        }

        var version = await CountAsync(source, "PRAGMA user_version;", cancellationToken);
        if (version == 0 || version > migrator.LatestVersion)
        {
            throw new InvalidDataException("The backup comes from another version of Panda.");
        }
    }

    private string GetWorkPath()
    {
        Directory.CreateDirectory(options.WorkDirectory);
        return Path.Combine(options.WorkDirectory, $"cloud-{Guid.NewGuid():N}.db");
    }
}
