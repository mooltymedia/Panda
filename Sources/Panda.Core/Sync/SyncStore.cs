using System.Data;
using System.Text;
using Dapper;
using Microsoft.Data.Sqlite;
using Panda.Core.Data;

namespace Panda.Core.Sync;

public sealed record SyncState(string? HouseholdId, byte[]? HouseholdKey, string DeviceId, long Cursor, DateTimeOffset? LastSyncedAt, byte[]? CursorProof = null)
{
    public bool IsLinked => HouseholdId is not null && HouseholdKey is not null;
}

public sealed record OutboxBatch(long LastSeq, IReadOnlyList<SyncRecord> Records);

public sealed class SyncStore(ISqliteConnectionFactory connectionFactory, TimeProvider timeProvider)
{
    private const int ConstraintError = 19;

    private const string EnqueueEverythingSql =
        """
        DELETE FROM sync_outbox;
        INSERT INTO sync_outbox (entity, row_id) SELECT 'category', id FROM categories ORDER BY position, id;
        INSERT INTO sync_outbox (entity, row_id) SELECT 'chore', id FROM chores ORDER BY category_id, position, id;
        INSERT INTO sync_outbox (entity, row_id) SELECT 'member', id FROM members ORDER BY position, id;
        INSERT INTO sync_outbox (entity, row_id) SELECT 'tick', id FROM ticks ORDER BY done_at, id;
        """;

    private static readonly string[] EntityOrder = [SyncRecord.Category, SyncRecord.Chore, SyncRecord.Member, SyncRecord.Tick];

    private static readonly Dictionary<string, string> SelectSql = new(StringComparer.Ordinal)
    {
        [SyncRecord.Member] =
            "SELECT 'member' AS entity, id, name, color, position, created_at, updated_at, deleted_at FROM members",
        [SyncRecord.Category] =
            "SELECT 'category' AS entity, id, name, icon, color, color_light, position, is_optional, is_hidden, is_custom, created_at, updated_at FROM categories",
        [SyncRecord.Chore] =
            "SELECT 'chore' AS entity, id, category_id, name, points, position, is_hidden, is_custom, created_at, updated_at FROM chores",
        [SyncRecord.Tick] =
            "SELECT 'tick' AS entity, id, member_id, chore_id, points, done_on, done_at, comment, created_at, updated_at, deleted_at FROM ticks",
    };

    private static readonly Dictionary<string, string> UpsertSql = new(StringComparer.Ordinal)
    {
        [SyncRecord.Member] =
            """
            INSERT INTO members (id, name, color, position, created_at, updated_at, deleted_at)
            VALUES (@Id, @Name, @Color, @Position, @CreatedAt, @UpdatedAt, @DeletedAt)
            ON CONFLICT (id) DO UPDATE SET
                name = excluded.name, color = excluded.color, position = excluded.position,
                created_at = excluded.created_at, updated_at = excluded.updated_at, deleted_at = excluded.deleted_at;
            """,
        [SyncRecord.Category] =
            """
            INSERT INTO categories (id, name, icon, color, color_light, position, is_optional, is_hidden, is_custom, created_at, updated_at)
            VALUES (@Id, @Name, @Icon, @Color, @ColorLight, @Position, @IsOptional, @IsHidden, @IsCustom, @CreatedAt, @UpdatedAt)
            ON CONFLICT (id) DO UPDATE SET
                name = excluded.name, icon = excluded.icon, color = excluded.color, color_light = excluded.color_light,
                position = excluded.position, is_optional = excluded.is_optional, is_hidden = excluded.is_hidden,
                is_custom = excluded.is_custom, created_at = excluded.created_at, updated_at = excluded.updated_at;
            """,
        [SyncRecord.Chore] =
            """
            INSERT INTO chores (id, category_id, name, points, position, is_hidden, is_custom, created_at, updated_at)
            VALUES (@Id, @CategoryId, @Name, @Points, @Position, @IsHidden, @IsCustom, @CreatedAt, @UpdatedAt)
            ON CONFLICT (id) DO UPDATE SET
                category_id = excluded.category_id, name = excluded.name, points = excluded.points, position = excluded.position,
                is_hidden = excluded.is_hidden, is_custom = excluded.is_custom, created_at = excluded.created_at, updated_at = excluded.updated_at;
            """,
        [SyncRecord.Tick] =
            """
            INSERT INTO ticks (id, member_id, chore_id, points, done_on, done_at, comment, created_at, updated_at, deleted_at)
            VALUES (@Id, @MemberId, @ChoreId, @Points, @DoneOn, @DoneAt, @Comment, @CreatedAt, @UpdatedAt, @DeletedAt)
            ON CONFLICT (id) DO UPDATE SET
                member_id = excluded.member_id, chore_id = excluded.chore_id, points = excluded.points, done_on = excluded.done_on,
                done_at = excluded.done_at, comment = excluded.comment, created_at = excluded.created_at,
                updated_at = excluded.updated_at, deleted_at = excluded.deleted_at;
            """,
    };

    public async Task<SyncState> GetStateAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var row = await connection.QuerySingleAsync<StateRow>(new CommandDefinition(
            "SELECT household_id, household_key, device_id, cursor, last_synced_at, cursor_proof FROM sync_state WHERE id = 1;",
            cancellationToken: cancellationToken));

        return new SyncState(row.HouseholdId, row.HouseholdKey, row.DeviceId, row.Cursor, row.LastSyncedAt, row.CursorProof);
    }

    public async Task<bool> HasMembersAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        return await connection.ExecuteScalarAsync<long>(new CommandDefinition(
            "SELECT COUNT(*) FROM members WHERE deleted_at IS NULL;", cancellationToken: cancellationToken)) > 0;
    }

    public async Task<long> CountPendingAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        return await connection.ExecuteScalarAsync<long>(new CommandDefinition(
            "SELECT COUNT(*) FROM sync_outbox;", cancellationToken: cancellationToken));
    }

    public async Task StartSharingAsync(string householdId, byte[] householdKey, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(householdId);
        ArgumentNullException.ThrowIfNull(householdKey);

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        await connection.ExecuteAsync(new CommandDefinition(
            $"""
            UPDATE sync_state
            SET household_id = @HouseholdId, household_key = @HouseholdKey, cursor = 0, cursor_proof = NULL, is_tracking = 1, last_synced_at = NULL
            WHERE id = 1;

            {EnqueueEverythingSql}
            """,
            new { HouseholdId = householdId, HouseholdKey = householdKey },
            transaction,
            cancellationToken: cancellationToken));

        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<bool> RestartSharingAsync(string householdId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(householdId);

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var isCurrent = await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE sync_state SET cursor = 0, cursor_proof = NULL WHERE id = 1 AND household_id = @HouseholdId;",
            new { HouseholdId = householdId },
            transaction,
            cancellationToken: cancellationToken)) > 0;

        if (!isCurrent)
        {
            return false;
        }

        await connection.ExecuteAsync(new CommandDefinition(EnqueueEverythingSql, transaction: transaction, cancellationToken: cancellationToken));
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task SaveCursorProofAsync(string householdId, long cursor, byte[] proof, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE sync_state SET cursor_proof = @Proof WHERE id = 1 AND household_id = @HouseholdId AND cursor = @Cursor;",
            new { HouseholdId = householdId, Cursor = cursor, Proof = proof },
            cancellationToken: cancellationToken));
    }

    public async Task<int> ReplaceWithHouseholdAsync(
        string householdId,
        byte[] householdKey,
        IReadOnlyList<SyncRecord> records,
        long cursor,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(householdId);
        ArgumentNullException.ThrowIfNull(householdKey);
        ArgumentNullException.ThrowIfNull(records);

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        await connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE sync_state SET is_tracking = 0 WHERE id = 1;
            DELETE FROM sync_outbox;
            DELETE FROM ticks;
            DELETE FROM chores;
            DELETE FROM categories;
            DELETE FROM members;
            """,
            transaction: transaction,
            cancellationToken: cancellationToken));

        var applied = await ApplyRecordsAsync(connection, transaction, records, cancellationToken);

        await connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE sync_state
            SET household_id = @HouseholdId, household_key = @HouseholdKey, cursor = @Cursor, cursor_proof = NULL, is_tracking = 1, last_synced_at = @Now
            WHERE id = 1;
            """,
            new { HouseholdId = householdId, HouseholdKey = householdKey, Cursor = cursor, Now = timeProvider.GetUtcNow() },
            transaction,
            cancellationToken: cancellationToken));

        await transaction.CommitAsync(cancellationToken);
        return applied;
    }

    public async Task LeaveAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        await connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE sync_state
            SET household_id = NULL, household_key = NULL, cursor = 0, cursor_proof = NULL, is_tracking = 0, last_synced_at = NULL
            WHERE id = 1;

            DELETE FROM sync_outbox;
            """,
            cancellationToken: cancellationToken));
    }

    public async Task RenewDeviceAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE sync_state SET device_id = lower(hex(randomblob(16))) WHERE id = 1;",
            cancellationToken: cancellationToken));
    }

    public async Task<OutboxBatch> ReadOutboxAsync(int limit, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var entries = (await connection.QueryAsync<OutboxRow>(new CommandDefinition(
            "SELECT seq, entity, row_id FROM sync_outbox ORDER BY seq LIMIT @Limit;",
            new { Limit = limit },
            cancellationToken: cancellationToken))).ToList();

        if (entries.Count == 0)
        {
            return new OutboxBatch(0, []);
        }

        var records = new List<SyncRecord>();
        foreach (var entity in EntityOrder)
        {
            var ids = entries.Where(entry => entry.Entity == entity).Select(entry => entry.RowId).Distinct(StringComparer.Ordinal).ToList();
            if (ids.Count == 0)
            {
                continue;
            }

            records.AddRange(await connection.QueryAsync<SyncRecord>(new CommandDefinition(
                $"{SelectSql[entity]} WHERE id IN @Ids ORDER BY created_at, id;",
                new { Ids = ids },
                cancellationToken: cancellationToken)));
        }

        return new OutboxBatch(entries[^1].Seq, records);
    }

    public async Task AcknowledgeAsync(long lastSeq, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        await connection.ExecuteAsync(new CommandDefinition(
            "DELETE FROM sync_outbox WHERE seq <= @LastSeq;",
            new { LastSeq = lastSeq },
            cancellationToken: cancellationToken));
    }

    public async Task<int> ApplyAsync(string householdId, IReadOnlyList<SyncRecord> records, long cursor, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(records);

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var isCurrent = await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE sync_state SET is_tracking = 0 WHERE id = 1 AND household_id = @HouseholdId;",
            new { HouseholdId = householdId },
            transaction,
            cancellationToken: cancellationToken)) > 0;

        if (!isCurrent)
        {
            return 0;
        }

        var applied = await ApplyRecordsAsync(connection, transaction, records, cancellationToken);

        await connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE sync_state
            SET is_tracking = 1,
                cursor_proof = CASE WHEN @Cursor > cursor THEN NULL ELSE cursor_proof END,
                cursor = MAX(cursor, @Cursor),
                last_synced_at = @Now
            WHERE id = 1;
            """,
            new { Cursor = cursor, Now = timeProvider.GetUtcNow() },
            transaction,
            cancellationToken: cancellationToken));

        await transaction.CommitAsync(cancellationToken);
        return applied;
    }

    private static async Task<int> ApplyRecordsAsync(
        SqliteConnection connection,
        IDbTransaction transaction,
        IReadOnlyList<SyncRecord> records,
        CancellationToken cancellationToken)
    {
        var applied = 0;

        foreach (var record in records)
        {
            if (!Normalize(record))
            {
                continue;
            }

            var local = await connection.QuerySingleOrDefaultAsync<SyncRecord>(new CommandDefinition(
                $"{SelectSql[record.Entity]} WHERE id = @Id;",
                new { record.Id },
                transaction,
                cancellationToken: cancellationToken));

            if (local is not null && Normalize(local) && !IsNewer(record, local))
            {
                continue;
            }

            try
            {
                await connection.ExecuteAsync(new CommandDefinition(UpsertSql[record.Entity], record, transaction, cancellationToken: cancellationToken));
                applied++;
            }
            catch (SqliteException exception) when (exception.SqliteErrorCode == ConstraintError)
            {
                continue;
            }
        }

        return applied;
    }

    private static bool IsNewer(SyncRecord remote, SyncRecord local)
    {
        var remoteTime = remote.ReadUpdatedAt();
        var localTime = local.ReadUpdatedAt();

        if (remoteTime != localTime)
        {
            return remoteTime > localTime;
        }

        return string.CompareOrdinal(Encoding.UTF8.GetString(remote.ToJson()), Encoding.UTF8.GetString(local.ToJson())) > 0;
    }

    private static bool Normalize(SyncRecord record)
    {
        if (record.Entity is null || record.Id is null || !SelectSql.ContainsKey(record.Entity) || record.Id.Length is 0 or > 64)
        {
            return false;
        }

        var createdAt = Canonical(record.CreatedAt);
        var updatedAt = Canonical(record.UpdatedAt);
        if (createdAt is null || updatedAt is null)
        {
            return false;
        }

        record.CreatedAt = createdAt;
        record.UpdatedAt = updatedAt;

        if (record.DeletedAt is not null)
        {
            record.DeletedAt = Canonical(record.DeletedAt);
            if (record.DeletedAt is null)
            {
                return false;
            }
        }

        if (record.Entity == SyncRecord.Tick)
        {
            record.DoneAt = Canonical(record.DoneAt);
            if (record.DoneAt is null)
            {
                return false;
            }
        }

        return true;
    }

    private static string? Canonical(string? timestamp) =>
        DateTimeOffset.TryParse(
            timestamp,
            System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.AssumeUniversal | System.Globalization.DateTimeStyles.AdjustToUniversal,
            out var value)
            ? DapperConfiguration.FormatUtc(value)
            : null;

    private sealed class StateRow
    {
        public string? HouseholdId { get; set; }

        public byte[]? HouseholdKey { get; set; }

        public string DeviceId { get; set; } = string.Empty;

        public long Cursor { get; set; }

        public DateTimeOffset? LastSyncedAt { get; set; }

        public byte[]? CursorProof { get; set; }
    }

    private sealed class OutboxRow
    {
        public long Seq { get; set; }

        public string Entity { get; set; } = string.Empty;

        public string RowId { get; set; } = string.Empty;
    }
}