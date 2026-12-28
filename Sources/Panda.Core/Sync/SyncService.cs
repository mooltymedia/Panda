using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Panda.Core.Catalog;
using Panda.Core.Data;

namespace Panda.Core.Sync;

public enum JoinOutcome
{
    Joined,
    UnknownCode,
    NoAnswer,
    Offline,
    Failed,
}

public sealed class Invitation : IDisposable
{
    internal Invitation(string code, InviteExchange exchange, DateTimeOffset expiresAt)
    {
        Code = code;
        Exchange = exchange;
        ExpiresAt = expiresAt;
    }

    public string Code { get; }

    public string DisplayCode => InviteCode.Format(Code);

    public DateTimeOffset ExpiresAt { get; }

    internal InviteExchange Exchange { get; }

    public void Dispose() => Exchange.Dispose();
}

internal sealed record PendingJoin(string Code, byte[] Key, byte[]? Payload = null);

public sealed class SyncService : IDisposable
{
    public const int LongPollSeconds = 25;

    public const string BackupLabel = "avant-partage";

    private const int PushBatchSize = 200;
    private const int AnswerAttempts = 3;
    private const int AnswerWaitSeconds = 15;
    private const int EraseAttempts = 3;

    private static readonly TimeSpan PushInterval = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan IdleInterval = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan InviteRetryInterval = TimeSpan.FromSeconds(1);

    private readonly SyncStore _store;
    private readonly ISyncServer? _server;
    private readonly ICatalogSynchronizer _catalog;
    private readonly DatabaseBackup _backup;
    private readonly TimeProvider _timeProvider;
    private readonly SemaphoreSlim _pushGate = new(1, 1);
    private volatile SyncState _state = new(null, null, string.Empty, 0, null);
    private int _generation;
    private PendingJoin? _pendingJoin;

    public SyncService(SyncStore store, ISyncServer? server, ICatalogSynchronizer catalog, DatabaseBackup backup, TimeProvider timeProvider)
    {
        _store = store;
        _server = server;
        _catalog = catalog;
        _backup = backup;
        _timeProvider = timeProvider;
    }

    public event EventHandler? StatusChanged;

    public event EventHandler? RemoteChangesApplied;

    public bool IsAvailable => _server is not null;

    public bool IsLinked => _state.IsLinked;

    public bool IsOffline { get; private set; }

    public DateTimeOffset? LastSyncedAt => _state.LastSyncedAt;

    public async Task InitializeAsync(CancellationToken cancellationToken = default) =>
        _state = await _store.GetStateAsync(cancellationToken);

    public async Task ReopenAsNewDeviceAsync(CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _generation);
        _pendingJoin = null;
        await _store.RenewDeviceAsync(cancellationToken);
        await ReloadAsync(cancellationToken);
    }

    public Task<bool> HasLocalHouseholdAsync(CancellationToken cancellationToken = default) => _store.HasMembersAsync(cancellationToken);

    public async Task ShareAsync(CancellationToken cancellationToken = default)
    {
        var server = RequireServer();
        if (IsLinked)
        {
            return;
        }

        var householdId = SyncCrypto.NewId();
        var householdKey = SyncCrypto.NewKey();

        await server.CreateHouseholdAsync(householdId, SyncCrypto.AccessHash(SyncCrypto.AccessToken(householdKey)), cancellationToken);
        await _store.StartSharingAsync(householdId, householdKey, cancellationToken);
        await ReloadAsync(cancellationToken);
        await PushAsync(cancellationToken);
    }

    public async Task<Invitation> InviteAsync(CancellationToken cancellationToken = default)
    {
        var server = RequireServer();
        await ShareAsync(cancellationToken);

        var state = _state;
        var code = InviteCode.Generate();
        var exchange = new InviteExchange();

        try
        {
            var lifetime = await server.CreateInviteAsync(
                state.HouseholdId!, Token(state), InviteCode.Hash(code), exchange.PublicKey, cancellationToken);
            return new Invitation(code, exchange, _timeProvider.GetUtcNow() + lifetime);
        }
        catch
        {
            exchange.Dispose();
            throw;
        }
    }

    public async Task<bool> WaitForGuestAsync(Invitation invitation, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(invitation);

        var server = RequireServer();
        var state = _state;
        if (!state.IsLinked)
        {
            return false;
        }

        var codeHash = InviteCode.Hash(invitation.Code);

        var mayHaveAnswered = false;

        while (_timeProvider.GetUtcNow() < invitation.ExpiresAt)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var isAnswering = false;
            try
            {
                var guestKey = await server.WaitForGuestAsync(state.HouseholdId!, Token(state), codeHash, LongPollSeconds, cancellationToken);
                if (guestKey is null)
                {
                    continue;
                }

                var key = invitation.Exchange.DeriveKey(guestKey, invitation.Code);
                if (key is null)
                {
                    return false;
                }

                await PushAsync(cancellationToken);

                var answer = new InviteAnswer { HouseholdId = state.HouseholdId!, Key = Convert.ToBase64String(state.HouseholdKey!) };
                var payload = SyncCrypto.Encrypt(
                    key, JsonSerializer.SerializeToUtf8Bytes(answer, SyncJsonContext.Default.InviteAnswer), Encoding.UTF8.GetBytes(codeHash));
                isAnswering = true;
                await server.AnswerInviteAsync(state.HouseholdId!, Token(state), codeHash, payload, cancellationToken);
                return true;
            }
            catch (SyncServerException exception) when (exception.Failure == SyncFailure.NotFound)
            {
                return mayHaveAnswered;
            }
            catch (SyncServerException exception) when (IsTemporary(exception))
            {
                mayHaveAnswered |= isAnswering;
                await Task.Delay(InviteRetryInterval, _timeProvider, cancellationToken);
            }
        }

        return false;
    }

    public async Task<JoinOutcome> JoinAsync(string? input, CancellationToken cancellationToken = default)
    {
        var server = RequireServer();
        var code = InviteCode.Normalize(input);
        if (code is null)
        {
            return JoinOutcome.UnknownCode;
        }

        try
        {
            var codeHash = InviteCode.Hash(code);

            if (_pendingJoin?.Code != code)
            {
                _pendingJoin = null;
                using var exchange = new InviteExchange();

                var hostKey = await server.JoinInviteAsync(codeHash, exchange.PublicKey, cancellationToken);
                if (hostKey is null)
                {
                    return JoinOutcome.UnknownCode;
                }

                if (exchange.DeriveKey(hostKey, code) is not { } derivedKey)
                {
                    return JoinOutcome.Failed;
                }

                _pendingJoin = new PendingJoin(code, derivedKey);
            }

            var key = _pendingJoin.Key;
            var payload = _pendingJoin.Payload ?? await WaitForAnswerAsync(server, codeHash, cancellationToken);
            if (payload is null)
            {
                return JoinOutcome.NoAnswer;
            }

            _pendingJoin = _pendingJoin with { Payload = payload };
            var plain = SyncCrypto.Decrypt(key, payload, Encoding.UTF8.GetBytes(codeHash));
            var answer = plain is null ? null : JsonSerializer.Deserialize(plain, SyncJsonContext.Default.InviteAnswer);
            if (answer is null || string.IsNullOrEmpty(answer.HouseholdId) || !TryReadKey(answer.Key, out var householdKey))
            {
                _pendingJoin = null;
                return JoinOutcome.UnknownCode;
            }

            var accessToken = SyncCrypto.AccessToken(householdKey);
            var dataKey = SyncCrypto.DataKey(householdKey);
            var reader = SyncCrypto.NewId();
            var records = new List<SyncRecord>();
            long cursor = 0;
            SyncPage page;

            do
            {
                page = await server.PullAsync(answer.HouseholdId, accessToken, reader, cursor, 0, cancellationToken);
                records.AddRange(Decode(page, dataKey, answer.HouseholdId));
                cursor = page.Cursor;
            }
            while (page.HasMore);

            if (await _store.HasMembersAsync(cancellationToken))
            {
                await _backup.CreateAsync(BackupLabel, cancellationToken);
            }

            Interlocked.Increment(ref _generation);
            await _store.ReplaceWithHouseholdAsync(answer.HouseholdId, householdKey, records, cursor, cancellationToken);
            await _catalog.SynchronizeAsync(cancellationToken);
            await ReloadAsync(cancellationToken);
            _pendingJoin = null;
            SetOffline(false);
            return JoinOutcome.Joined;
        }
        catch (SyncServerException exception)
        {
            if (!IsTemporary(exception))
            {
                _pendingJoin = null;
            }

            return exception.Failure switch
            {
                SyncFailure.Offline or SyncFailure.Busy => JoinOutcome.Offline,
                SyncFailure.NotFound => JoinOutcome.UnknownCode,
                _ => JoinOutcome.Failed,
            };
        }
        catch (JsonException)
        {
            _pendingJoin = null;
            return JoinOutcome.Failed;
        }
    }

    public async Task LeaveAsync(CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _generation);
        await _store.LeaveAsync(cancellationToken);
        await ReloadAsync(cancellationToken);
        SetOffline(false);
    }

    public async Task EraseAsync(CancellationToken cancellationToken = default)
    {
        var server = RequireServer();
        var state = _state;
        if (!state.IsLinked)
        {
            return;
        }

        await _pushGate.WaitAsync(cancellationToken);
        try
        {
            await EraseHouseholdAsync(server, state, cancellationToken);
        }
        finally
        {
            _pushGate.Release();
        }

        await LeaveAsync(cancellationToken);
    }

    public async Task<bool> PushAsync(CancellationToken cancellationToken = default)
    {
        var server = _server;
        var state = _state;
        if (server is null || !state.IsLinked)
        {
            return false;
        }

        await _pushGate.WaitAsync(cancellationToken);
        try
        {
            var dataKey = SyncCrypto.DataKey(state.HouseholdKey);
            var associatedData = Encoding.UTF8.GetBytes(state.HouseholdId!);
            var pushed = false;

            while (true)
            {
                var batch = await _store.ReadOutboxAsync(PushBatchSize, cancellationToken);
                if (batch.LastSeq == 0)
                {
                    return pushed;
                }

                if (batch.Records.Count > 0)
                {
                    await server.PushAsync(
                        state.HouseholdId!,
                        Token(state),
                        state.DeviceId,
                        [.. batch.Records.Select(record => SyncCrypto.Encrypt(dataKey, record.ToJson(), associatedData))],
                        cancellationToken);
                }

                await _store.AcknowledgeAsync(batch.LastSeq, cancellationToken);
                pushed = true;
            }
        }
        finally
        {
            _pushGate.Release();
        }
    }

    public async Task<int> PullAsync(int waitSeconds = 0, CancellationToken cancellationToken = default)
    {
        var server = _server;
        var state = _state;
        if (server is null || !state.IsLinked)
        {
            return 0;
        }

        var generation = Volatile.Read(ref _generation);
        var page = await server.PullAsync(state.HouseholdId!, Token(state), state.DeviceId, state.Cursor, waitSeconds, cancellationToken);
        if (generation != Volatile.Read(ref _generation))
        {
            return 0;
        }

        var records = Decode(page, SyncCrypto.DataKey(state.HouseholdKey), state.HouseholdId!);
        var applied = await _store.ApplyAsync(state.HouseholdId!, records, page.Cursor, cancellationToken);
        await ReloadAsync(cancellationToken);

        if (applied > 0)
        {
            RemoteChangesApplied?.Invoke(this, EventArgs.Empty);
        }

        if (_state is { Cursor: > 0, CursorProof: null } current && current.HouseholdId == state.HouseholdId)
        {
            await SaveProofAsync(current, await ReadProofAsync(server, current, cancellationToken), cancellationToken);
        }

        return applied;
    }

    public async Task<bool> RepairAsync(CancellationToken cancellationToken = default)
    {
        var server = _server;
        var state = _state;
        if (server is null || !state.IsLinked)
        {
            return false;
        }

        var isMissing = false;
        try
        {
            var proof = await ReadProofAsync(server, state, cancellationToken);
            if (state.Cursor == 0)
            {
                return false;
            }

            if (proof is not null && (state.CursorProof is null || proof.AsSpan().SequenceEqual(state.CursorProof)))
            {
                await SaveProofAsync(state, state.CursorProof is null ? proof : null, cancellationToken);
                return false;
            }
        }
        catch (SyncServerException exception) when (exception.Failure == SyncFailure.Refused)
        {
            isMissing = true;
        }

        if (!await RestartSharingAsync(state.HouseholdId!, cancellationToken))
        {
            return false;
        }

        if (isMissing && !await RecreateHouseholdAsync(server, state, cancellationToken))
        {
            await LeaveAsync(cancellationToken);
            return false;
        }

        return true;
    }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            await Task.WhenAll(RunPushesAsync(cancellationToken), RunPullsAsync(cancellationToken));
        }
        catch (OperationCanceledException)
        {
            return;
        }
    }

    public void Dispose() => _pushGate.Dispose();

    private static bool IsTemporary(SyncServerException exception) => exception.Failure is SyncFailure.Offline or SyncFailure.Busy;

    private async Task<byte[]?> WaitForAnswerAsync(ISyncServer server, string codeHash, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                var payload = await server.WaitForAnswerAsync(codeHash, AnswerWaitSeconds, cancellationToken);
                if (payload is not null || attempt >= AnswerAttempts)
                {
                    return payload;
                }
            }
            catch (SyncServerException exception) when (IsTemporary(exception) && attempt < AnswerAttempts)
            {
                await Task.Delay(InviteRetryInterval, _timeProvider, cancellationToken);
            }
        }
    }

    private static async Task<byte[]?> ReadProofAsync(ISyncServer server, SyncState state, CancellationToken cancellationToken)
    {
        var page = await server.PullAsync(
            state.HouseholdId!, Token(state), SyncCrypto.NewId(), Math.Max(0, state.Cursor - 1), 0, cancellationToken);
        return page.Payloads.Count == 0 ? null : SHA256.HashData(page.Payloads[0]);
    }

    private static async Task<bool> RecreateHouseholdAsync(ISyncServer server, SyncState state, CancellationToken cancellationToken)
    {
        try
        {
            await server.CreateHouseholdAsync(state.HouseholdId!, SyncCrypto.AccessHash(Token(state)), cancellationToken);
            return true;
        }
        catch (SyncServerException exception) when (exception.Failure == SyncFailure.Conflict)
        {
            return await HasAccessAsync(server, state, cancellationToken);
        }
    }

    private static async Task<bool> HasAccessAsync(ISyncServer server, SyncState state, CancellationToken cancellationToken)
    {
        try
        {
            await ReadProofAsync(server, state, cancellationToken);
            return true;
        }
        catch (SyncServerException exception) when (exception.Failure == SyncFailure.Refused)
        {
            return false;
        }
    }

    private static async Task EraseHouseholdAsync(ISyncServer server, SyncState state, CancellationToken cancellationToken)
    {
        var isTaken = false;

        for (var attempt = 0; attempt < EraseAttempts; attempt++)
        {
            try
            {
                await server.DeleteHouseholdAsync(state.HouseholdId!, Token(state), cancellationToken);
            }
            catch (SyncServerException exception) when (exception.Failure == SyncFailure.Refused)
            {
                if (isTaken)
                {
                    return;
                }
            }

            try
            {
                var closedAccess = SyncCrypto.AccessHash(SyncCrypto.AccessToken(SyncCrypto.NewKey()));
                await server.CreateHouseholdAsync(state.HouseholdId!, closedAccess, cancellationToken);
                return;
            }
            catch (SyncServerException exception) when (exception.Failure == SyncFailure.Conflict)
            {
                isTaken = true;
            }
        }

        throw new SyncServerException(SyncFailure.Conflict, "The household could not be erased.");
    }

    private static string Token(SyncState state) => SyncCrypto.AccessToken(state.HouseholdKey);

    private static bool TryReadKey(string? value, out byte[] key)
    {
        key = [];
        if (string.IsNullOrEmpty(value))
        {
            return false;
        }

        try
        {
            key = Convert.FromBase64String(value);
        }
        catch (FormatException)
        {
            return false;
        }

        return key.Length == SyncCrypto.KeySize;
    }

    private static List<SyncRecord> Decode(SyncPage page, byte[] dataKey, string householdId)
    {
        var associatedData = Encoding.UTF8.GetBytes(householdId);
        var records = new List<SyncRecord>(page.Payloads.Count);

        foreach (var payload in page.Payloads)
        {
            var json = SyncCrypto.Decrypt(dataKey, payload, associatedData);
            var record = json is null ? null : SyncRecord.FromJson(json);
            if (record is not null)
            {
                records.Add(record);
            }
        }

        return records;
    }

    private async Task SaveProofAsync(SyncState state, byte[]? proof, CancellationToken cancellationToken)
    {
        if (proof is null)
        {
            return;
        }

        await _store.SaveCursorProofAsync(state.HouseholdId!, state.Cursor, proof, cancellationToken);
        await ReloadAsync(cancellationToken);
    }

    private async Task<bool> RestartSharingAsync(string householdId, CancellationToken cancellationToken)
    {
        await _pushGate.WaitAsync(cancellationToken);
        try
        {
            Interlocked.Increment(ref _generation);
            var isRestarted = await _store.RestartSharingAsync(householdId, cancellationToken);
            await ReloadAsync(cancellationToken);
            return isRestarted;
        }
        finally
        {
            _pushGate.Release();
        }
    }

    private async Task RunPushesAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                await PushAsync(cancellationToken);
            }
            catch (SyncServerException)
            {
                SetOffline(true);
            }
            catch (SqliteException)
            {
                SetOffline(IsOffline);
            }

            await Task.Delay(PushInterval, _timeProvider, cancellationToken);
        }
    }

    private async Task RunPullsAsync(CancellationToken cancellationToken)
    {
        var needsCheck = true;

        while (!cancellationToken.IsCancellationRequested)
        {
            if (_server is null || !IsLinked)
            {
                needsCheck = true;
                await Task.Delay(IdleInterval, _timeProvider, cancellationToken);
                continue;
            }

            try
            {
                if (needsCheck)
                {
                    await RepairAsync(cancellationToken);
                    needsCheck = false;
                }

                await PullAsync(LongPollSeconds, cancellationToken);
                SetOffline(false);
            }
            catch (SyncServerException)
            {
                needsCheck = true;
                SetOffline(true);
                await Task.Delay(RetryInterval, _timeProvider, cancellationToken);
            }
            catch (SqliteException)
            {
                await Task.Delay(RetryInterval, _timeProvider, cancellationToken);
            }
        }
    }

    private ISyncServer RequireServer() =>
        _server ?? throw new InvalidOperationException("No sync server is configured.");

    private async Task ReloadAsync(CancellationToken cancellationToken)
    {
        _state = await _store.GetStateAsync(cancellationToken);
        StatusChanged?.Invoke(this, EventArgs.Empty);
    }

    private void SetOffline(bool isOffline)
    {
        if (IsOffline == isOffline)
        {
            return;
        }

        IsOffline = isOffline;
        StatusChanged?.Invoke(this, EventArgs.Empty);
    }
}