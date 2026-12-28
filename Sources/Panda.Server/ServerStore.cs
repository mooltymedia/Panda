using Dapper;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;

namespace Panda.Server;

public sealed record StoredChange(long Seq, byte[] Payload);

public sealed record ChangePage(IReadOnlyList<StoredChange> Changes, long Cursor, bool HasMore);

public sealed record InviteState(byte[]? GuestKey);

public sealed record AnswerState(bool Exists, byte[]? Answer);

public sealed class ServerStore
{
    public const string DatabaseFileName = "panda-server.db";

    private readonly string _connectionString;

    public ServerStore(IOptions<ServerOptions> options, IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(environment);

        var directory = Path.GetFullPath(Path.Combine(environment.ContentRootPath, options.Value.DataDirectory));
        Directory.CreateDirectory(directory);

        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(directory, DatabaseFileName),
            ForeignKeys = true,
        }.ToString();
    }

    public void Initialize()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        connection.Execute(
            """
            PRAGMA journal_mode = WAL;

            CREATE TABLE IF NOT EXISTS households (
                id TEXT PRIMARY KEY,
                access_hash TEXT NOT NULL,
                created_at INTEGER NOT NULL
            ) STRICT;

            CREATE TABLE IF NOT EXISTS changes (
                seq INTEGER PRIMARY KEY AUTOINCREMENT,
                household_id TEXT NOT NULL REFERENCES households (id) ON DELETE CASCADE,
                device_id TEXT NOT NULL,
                payload BLOB NOT NULL,
                created_at INTEGER NOT NULL
            ) STRICT;

            CREATE INDEX IF NOT EXISTS ix_changes_household_id_seq ON changes (household_id, seq);

            CREATE TABLE IF NOT EXISTS invites (
                code_hash TEXT PRIMARY KEY,
                household_id TEXT NOT NULL REFERENCES households (id) ON DELETE CASCADE,
                host_key BLOB NOT NULL,
                guest_key BLOB,
                answer BLOB,
                expires_at INTEGER NOT NULL
            ) STRICT;
            """);
    }

    public async Task<bool> CreateHouseholdAsync(string householdId, string accessHash, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);

        return await connection.ExecuteAsync(new CommandDefinition(
            "INSERT OR IGNORE INTO households (id, access_hash, created_at) VALUES (@Id, @AccessHash, @Now);",
            new { Id = householdId, AccessHash = accessHash, Now = now.ToUnixTimeSeconds() },
            cancellationToken: cancellationToken)) > 0;
    }

    public async Task<string?> FindAccessHashAsync(string householdId, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);

        return await connection.QuerySingleOrDefaultAsync<string>(new CommandDefinition(
            "SELECT access_hash FROM households WHERE id = @Id;", new { Id = householdId }, cancellationToken: cancellationToken));
    }

    public async Task DeleteHouseholdAsync(string householdId, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);

        await connection.ExecuteAsync(new CommandDefinition(
            "DELETE FROM households WHERE id = @Id;", new { Id = householdId }, cancellationToken: cancellationToken));
    }

    public async Task<long> AppendChangesAsync(
        string householdId,
        string deviceId,
        IReadOnlyList<byte[]> payloads,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(payloads);

        await using var connection = await OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        foreach (var payload in payloads)
        {
            await connection.ExecuteAsync(new CommandDefinition(
                "INSERT INTO changes (household_id, device_id, payload, created_at) VALUES (@HouseholdId, @DeviceId, @Payload, @Now);",
                new { HouseholdId = householdId, DeviceId = deviceId, Payload = payload, Now = now.ToUnixTimeSeconds() },
                transaction,
                cancellationToken: cancellationToken));
        }

        var cursor = await connection.ExecuteScalarAsync<long>(new CommandDefinition(
            "SELECT COALESCE(MAX(seq), 0) FROM changes WHERE household_id = @HouseholdId;",
            new { HouseholdId = householdId },
            transaction,
            cancellationToken: cancellationToken));

        await transaction.CommitAsync(cancellationToken);
        return cursor;
    }

    public async Task<ChangePage> ReadChangesAsync(string householdId, long after, string? exceptDevice, int limit, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);

        var rows = (await connection.QueryAsync<ChangeRow>(new CommandDefinition(
            """
            SELECT seq AS Seq, device_id AS DeviceId, payload AS Payload
            FROM changes
            WHERE household_id = @HouseholdId AND seq > @After
            ORDER BY seq
            LIMIT @Limit;
            """,
            new { HouseholdId = householdId, After = after, Limit = limit },
            cancellationToken: cancellationToken))).ToList();

        return new ChangePage(
            [.. rows.Where(row => row.DeviceId != exceptDevice).Select(row => new StoredChange(row.Seq, row.Payload))],
            rows.Count == 0 ? after : rows[^1].Seq,
            rows.Count == limit);
    }

    public async Task<bool> CreateInviteAsync(
        string codeHash,
        string householdId,
        byte[] hostKey,
        DateTimeOffset expiresAt,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);

        await connection.ExecuteAsync(new CommandDefinition(
            """
            DELETE FROM invites WHERE expires_at <= @Now;

            INSERT OR IGNORE INTO invites (code_hash, household_id, host_key, expires_at)
            VALUES (@CodeHash, @HouseholdId, @HostKey, @ExpiresAt);
            """,
            new
            {
                CodeHash = codeHash,
                HouseholdId = householdId,
                HostKey = hostKey,
                ExpiresAt = expiresAt.ToUnixTimeSeconds(),
                Now = now.ToUnixTimeSeconds(),
            },
            cancellationToken: cancellationToken));

        return await FindInviteAsync(codeHash, householdId, now, cancellationToken) is not null;
    }

    public async Task DeleteExpiredInvitesAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);

        await connection.ExecuteAsync(new CommandDefinition(
            "DELETE FROM invites WHERE expires_at <= @Now;", new { Now = now.ToUnixTimeSeconds() }, cancellationToken: cancellationToken));
    }

    public async Task<InviteState?> FindInviteAsync(string codeHash, string householdId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);

        var row = await connection.QuerySingleOrDefaultAsync<InviteRow>(new CommandDefinition(
            """
            SELECT 1 AS Found, guest_key AS GuestKey
            FROM invites
            WHERE code_hash = @CodeHash AND household_id = @HouseholdId AND expires_at > @Now;
            """,
            new { CodeHash = codeHash, HouseholdId = householdId, Now = now.ToUnixTimeSeconds() },
            cancellationToken: cancellationToken));

        return row is null ? null : new InviteState(row.GuestKey);
    }

    public async Task<byte[]?> JoinInviteAsync(string codeHash, byte[] guestKey, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);

        return await connection.QuerySingleOrDefaultAsync<byte[]>(new CommandDefinition(
            """
            UPDATE invites SET guest_key = @GuestKey
            WHERE code_hash = @CodeHash AND guest_key IS NULL AND expires_at > @Now
            RETURNING host_key;
            """,
            new { CodeHash = codeHash, GuestKey = guestKey, Now = now.ToUnixTimeSeconds() },
            cancellationToken: cancellationToken));
    }

    public async Task<bool> AnswerInviteAsync(string codeHash, string householdId, byte[] answer, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);

        return await connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE invites SET answer = @Answer
            WHERE code_hash = @CodeHash AND household_id = @HouseholdId
              AND guest_key IS NOT NULL AND answer IS NULL AND expires_at > @Now;
            """,
            new { CodeHash = codeHash, HouseholdId = householdId, Answer = answer, Now = now.ToUnixTimeSeconds() },
            cancellationToken: cancellationToken)) > 0;
    }

    public async Task<AnswerState> TakeAnswerAsync(string codeHash, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);

        var row = await connection.QuerySingleOrDefaultAsync<InviteRow>(new CommandDefinition(
            """
            SELECT 1 AS Found, answer AS Answer
            FROM invites
            WHERE code_hash = @CodeHash AND guest_key IS NOT NULL AND expires_at > @Now;
            """,
            new { CodeHash = codeHash, Now = now.ToUnixTimeSeconds() },
            cancellationToken: cancellationToken));

        if (row is null)
        {
            return new AnswerState(false, null);
        }

        if (row.Answer is not null)
        {
            await connection.ExecuteAsync(new CommandDefinition(
                "DELETE FROM invites WHERE code_hash = @CodeHash;", new { CodeHash = codeHash }, cancellationToken: cancellationToken));
        }

        return new AnswerState(true, row.Answer);
    }

    private async Task<SqliteConnection> OpenAsync(CancellationToken cancellationToken)
    {
        var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        return connection;
    }

    private sealed class ChangeRow
    {
        public long Seq { get; set; }

        public string DeviceId { get; set; } = string.Empty;

        public byte[] Payload { get; set; } = [];
    }

    private sealed class InviteRow
    {
        public long Found { get; set; }

        public byte[]? GuestKey { get; set; }

        public byte[]? Answer { get; set; }
    }
}