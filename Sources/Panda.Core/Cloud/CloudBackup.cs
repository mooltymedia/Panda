using System.Diagnostics;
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

public sealed class CloudBackup : IDisposable
{
    public const string BeforeRestoreLabel = "avant-reprise";

    private const string KeyPrefix = "backup.";

    private const string CountMembersSql = "SELECT COUNT(*) FROM members WHERE deleted_at IS NULL;";

    private const string CountSharedSql = "SELECT COUNT(*) FROM sync_state WHERE household_id IS NOT NULL;";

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

    private readonly ICloudStore _store;
    private readonly CloudBackupOptions _options;
    private readonly ISqliteConnectionFactory _connectionFactory;
    private readonly IDatabaseMigrator _migrator;
    private readonly ICatalogSynchronizer _catalog;
    private readonly DatabaseBackup _localBackup;
    private readonly SyncService _sync;
    private readonly IPandaSettingsStore _settings;
    private readonly TimeProvider _timeProvider;
    private readonly IBackupKeyring? _keyring;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public CloudBackup(
        ICloudStore store,
        CloudBackupOptions options,
        ISqliteConnectionFactory connectionFactory,
        IDatabaseMigrator migrator,
        ICatalogSynchronizer catalog,
        DatabaseBackup localBackup,
        SyncService sync,
        IPandaSettingsStore settings,
        TimeProvider timeProvider,
        IBackupKeyring? keyring = null)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(options);
        if (options.IsEncrypted)
        {
            ArgumentNullException.ThrowIfNull(keyring);
        }

        _store = store;
        _options = options;
        _connectionFactory = connectionFactory;
        _migrator = migrator;
        _catalog = catalog;
        _localBackup = localBackup;
        _sync = sync;
        _settings = settings;
        _timeProvider = timeProvider;
        _keyring = keyring;
        store.Changed += OnStoreChanged;
    }

    public event EventHandler? Changed
    {
        add => _store.Changed += value;
        remove => _store.Changed -= value;
    }

    public bool IsSupported => _store.IsSupported;

    public bool IsFull => _settings.Settings.IsBackupRefused;

    public bool IsOn => _settings.Settings.KeepsBackup;

    public CloudBackupPlace Place => _options.Place;

    private string OwnKey => KeyPrefix + _options.InstallationId;

    public CloudBackupInfo? FindOwn() => _store.IsSupported ? CloudBackupFile.ReadInfo(Open(_store.Read(OwnKey))) : null;

    public CloudBackupEntry? FindOther() => FindOthers().FirstOrDefault(entry => entry.Info.SchemaVersion <= _migrator.LatestVersion);

    public bool HasLockedCopy() => _store.IsSupported && OtherKeys().Any(key => IsLocked(_store.Read(key)));

    public async Task<bool> IsSharedAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        return await CountAsync(connection, CountSharedSql, cancellationToken) > 0;
    }

    public async Task<CloudBackupSaveResult> SaveAsync(CancellationToken cancellationToken = default)
    {
        if (!_store.IsSupported)
        {
            return CloudBackupSaveResult.Unsupported;
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            var result = await SaveCurrentAsync(cancellationToken);
            if (result == CloudBackupSaveResult.TooLarge)
            {
                RememberRefusal(true);
            }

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
            foreach (var key in _store.Keys.Where(key => key.StartsWith(KeyPrefix, StringComparison.Ordinal)))
            {
                _store.Remove(key);
            }

            _keyring?.Clear();
            _settings.Settings.KeepsBackup = false;
            _settings.Settings.IsBackupRefused = false;
            _settings.Save();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task ForgetOwnAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (_store.IsSupported)
            {
                _store.Remove(OwnKey);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task TurnOnAsync(CancellationToken cancellationToken = default)
    {
        _settings.Settings.KeepsBackup = true;
        _settings.Save();
        await SaveAsync(cancellationToken);
    }

    public async Task RestoreAsync(CloudBackupEntry entry, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entry);

        await _gate.WaitAsync(cancellationToken);
        try
        {
            var content = Open(_store.Read(entry.Key)) ?? throw new InvalidDataException("The backup is no longer available.");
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

                await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
                if (await CountAsync(connection, CountMembersSql, cancellationToken) > 0)
                {
                    if (await CountAsync(connection, CountSharedSql, cancellationToken) > 0)
                    {
                        throw new InvalidOperationException("A shared household cannot be replaced.");
                    }

                    await _localBackup.CreateAsync(BeforeRestoreLabel, cancellationToken);
                }

                source.BackupDatabase(connection);
                await connection.ExecuteAsync(new CommandDefinition("PRAGMA journal_mode = WAL;", cancellationToken: cancellationToken));
            }
            finally
            {
                File.Delete(path);
            }

            await _migrator.MigrateAsync(cancellationToken);
            await _catalog.SynchronizeAsync(cancellationToken);
            _settings.Settings.ActiveMemberId = info.ActiveMemberId;
            _settings.Settings.IsMemberSettled = true;
            _settings.Save();
            await _sync.ReopenAsNewDeviceAsync(cancellationToken);

            await ReplaceEntryAsync(entry, cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }

    public void Dispose()
    {
        _store.Changed -= OnStoreChanged;
        _gate.Dispose();
    }

    private static async Task<SqliteConnection> OpenFileAsync(string path, CancellationToken cancellationToken)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
        await connection.OpenAsync(cancellationToken);
        return connection;
    }

    private static Task<int> CountAsync(SqliteConnection connection, string sql, CancellationToken cancellationToken) =>
        connection.ExecuteScalarAsync<int>(new CommandDefinition(sql, cancellationToken: cancellationToken));

    private async Task ReplaceEntryAsync(CloudBackupEntry entry, CancellationToken cancellationToken)
    {
        try
        {
            if (await SaveCurrentAsync(cancellationToken) is CloudBackupSaveResult.Saved or CloudBackupSaveResult.Unchanged)
            {
                _store.Remove(entry.Key);
            }
        }
        catch (Exception exception)
        {
            Trace.TraceError(exception.ToString());
        }
    }

    private void OnStoreChanged(object? sender, EventArgs e)
    {
        if (_store.IsFull)
        {
            RememberRefusal(true);
        }
    }

    private void RememberRefusal(bool isRefused)
    {
        if (_settings.Settings.IsBackupRefused == isRefused)
        {
            return;
        }

        _settings.Settings.IsBackupRefused = isRefused;
        try
        {
            _settings.Save();
        }
        catch (Exception exception)
        {
            Trace.TraceError(exception.ToString());
        }
    }

    private List<string> OtherKeys() =>
        [.. _store.Keys.Where(key => key.StartsWith(KeyPrefix, StringComparison.Ordinal) && key != OwnKey)];

    private byte[]? Open(byte[]? content)
    {
        if (content is null || !CloudBackupSeal.IsSealed(content))
        {
            return content;
        }

        return _keyring?.Read(CloudBackupSeal.ReadKeyId(content)) is { } key ? CloudBackupSeal.Open(content, key) : null;
    }

    private bool IsLocked(byte[]? content)
    {
        if (content is null || !CloudBackupSeal.IsSealed(content))
        {
            return false;
        }

        try
        {
            return _keyring?.Read(CloudBackupSeal.ReadKeyId(content)) is null;
        }
        catch (Exception exception)
        {
            Trace.TraceError(exception.ToString());
            return true;
        }
    }

    private byte[] Protect(byte[] content)
    {
        if (!_options.IsEncrypted || _keyring is null)
        {
            return content;
        }

        var own = _store.Read(OwnKey);
        if (own is not null && CloudBackupSeal.IsSealed(own))
        {
            var ownId = CloudBackupSeal.ReadKeyId(own);
            if (_keyring.Read(ownId) is { } ownKey && CloudBackupSeal.Open(own, ownKey) is not null)
            {
                return CloudBackupSeal.Seal(content, ownId, ownKey);
            }
        }

        var id = CloudBackupSeal.CreateKeyId();
        var key = CloudBackupSeal.CreateKey();
        _keyring.Write(id, key);
        if (_keyring.Read(id) is not { } saved || !saved.AsSpan().SequenceEqual(key))
        {
            throw new InvalidOperationException("The backup key was not kept.");
        }

        return CloudBackupSeal.Seal(content, id, key);
    }

    private void ProtectOldCopies()
    {
        if (!_options.IsEncrypted || _keyring is null)
        {
            return;
        }

        var own = _store.Read(OwnKey);
        if (own is null || !CloudBackupSeal.IsSealed(own))
        {
            return;
        }

        var id = CloudBackupSeal.ReadKeyId(own);
        foreach (var key in OtherKeys())
        {
            if (_store.Read(key) is { } content && CloudBackupFile.ReadInfo(content) is not null && _keyring.Read(id) is { } secret)
            {
                _store.Write(key, CloudBackupSeal.Seal(content, id, secret));
            }
        }
    }

    private async Task<CloudBackupSaveResult> SaveCurrentAsync(CancellationToken cancellationToken)
    {
        if (!IsOn)
        {
            return CloudBackupSaveResult.TurnedOff;
        }

        var activeMemberId = _settings.Settings.ActiveMemberId;
        List<string> members;
        int tickCount;
        int schemaVersion;
        bool wasShared;
        byte[] database;
        var path = GetWorkPath();
        try
        {
            await using (var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken))
            {
                if (await CountAsync(connection, CountMembersSql, cancellationToken) == 0)
                {
                    return CloudBackupSaveResult.NothingToSave;
                }

                await connection.ExecuteAsync(new CommandDefinition("VACUUM INTO @path", new { path }, cancellationToken: cancellationToken));
            }

            await using (var snapshot = await OpenFileAsync(path, cancellationToken))
            {
                wasShared = await CountAsync(snapshot, CountSharedSql, cancellationToken) > 0;
                await snapshot.ExecuteAsync(new CommandDefinition(ForgetActivitySql, cancellationToken: cancellationToken));
                if (!_options.KeepsLink)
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
        if (!IsFull
            && CloudBackupSeal.IsSealed(_store.Read(OwnKey)) == _options.IsEncrypted
            && FindOwn()?.Fingerprint == fingerprint)
        {
            ProtectOldCopies();
            return CloudBackupSaveResult.Unchanged;
        }

        var packed = CloudBackupFile.Pack(
            new CloudBackupInfo(
                _timeProvider.GetUtcNow(), schemaVersion, members, tickCount, activeMemberId, wasShared, _options.KeepsLink, fingerprint),
            database);
        if (packed.Length + (_options.IsEncrypted ? CloudBackupSeal.Overhead : 0) > _options.Capacity)
        {
            return CloudBackupSaveResult.TooLarge;
        }

        var content = Protect(packed);
        MakeRoom(content.Length);
        RememberRefusal(false);
        _store.Write(OwnKey, content);
        ProtectOldCopies();
        return CloudBackupSaveResult.Saved;
    }

    private List<CloudBackupEntry> FindOthers() => _store.IsSupported
        ? [.. OtherKeys()
            .Select(key => (Key: key, Info: CloudBackupFile.ReadInfo(Open(_store.Read(key)))))
            .Where(entry => entry.Info is not null)
            .Select(entry => new CloudBackupEntry(entry.Key, entry.Info!))
            .OrderByDescending(entry => entry.Info.SavedAt)]
        : [];

    private void MakeRoom(int length)
    {
        var used = length;
        List<string> readable = [.. FindOthers().Select(entry => entry.Key)];
        foreach (var key in OtherKeys().Except(readable).Concat(readable))
        {
            used += _store.Read(key)?.Length ?? 0;
            if (used > _options.Capacity)
            {
                _store.Remove(key);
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
        if (version == 0 || version > _migrator.LatestVersion)
        {
            throw new InvalidDataException("The backup comes from another version of Panda.");
        }
    }

    private string GetWorkPath()
    {
        Directory.CreateDirectory(_options.WorkDirectory);
        return Path.Combine(_options.WorkDirectory, $"cloud-{Guid.NewGuid():N}.db");
    }
}
