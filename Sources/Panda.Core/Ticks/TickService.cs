using Dapper;
using Panda.Core.Catalog;
using Panda.Core.Data;
using Panda.Core.Weeks;

namespace Panda.Core.Ticks;

public interface ITickService
{
    Task<Tick> AddAsync(string memberId, string choreId, string? comment = null, CancellationToken cancellationToken = default);

    Task<bool> RemoveAsync(string tickId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TickEntry>> GetWeekAsync(Week week, string? language, string? memberId = null, CancellationToken cancellationToken = default);
}

public sealed class TickService(
    ISqliteConnectionFactory connectionFactory,
    ChoreCatalog catalog,
    TimeProvider timeProvider) : ITickService
{
    public const int MaxCommentLength = 100;

    public async Task<Tick> AddAsync(string memberId, string choreId, string? comment = null, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(memberId);
        ArgumentException.ThrowIfNullOrWhiteSpace(choreId);

        var cleanComment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();
        if (cleanComment?.Length > MaxCommentLength)
        {
            throw new ArgumentException($"A comment cannot exceed {MaxCommentLength} characters.", nameof(comment));
        }

        var now = timeProvider.GetLocalNow();

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var memberExists = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(*) FROM members WHERE id = @MemberId AND deleted_at IS NULL;",
            new { MemberId = memberId },
            cancellationToken: cancellationToken)) > 0;
        if (!memberExists)
        {
            throw new InvalidOperationException($"Member '{memberId}' does not exist.");
        }

        var points = await connection.ExecuteScalarAsync<int?>(new CommandDefinition(
            "SELECT points FROM chores WHERE id = @ChoreId;",
            new { ChoreId = choreId },
            cancellationToken: cancellationToken))
            ?? throw new InvalidOperationException($"Chore '{choreId}' does not exist.");

        var tick = new Tick
        {
            Id = Guid.NewGuid().ToString("N"),
            MemberId = memberId,
            ChoreId = choreId,
            Points = points,
            DoneOn = DateOnly.FromDateTime(now.DateTime),
            DoneAt = now.ToUniversalTime(),
            Comment = cleanComment,
        };

        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO ticks (id, member_id, chore_id, points, done_on, done_at, comment, created_at, updated_at)
            VALUES (@Id, @MemberId, @ChoreId, @Points, @DoneOn, @DoneAt, @Comment, @DoneAt, @DoneAt);
            """,
            new { tick.Id, tick.MemberId, tick.ChoreId, tick.Points, DoneOn = SqlDates.ToSql(tick.DoneOn), tick.DoneAt, tick.Comment },
            cancellationToken: cancellationToken));

        return tick;
    }

    public async Task<bool> RemoveAsync(string tickId, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var removed = await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE ticks SET deleted_at = @Timestamp, updated_at = @Timestamp WHERE id = @TickId AND deleted_at IS NULL;",
            new { TickId = tickId, Timestamp = timeProvider.GetUtcNow() },
            cancellationToken: cancellationToken));

        return removed > 0;
    }

    public async Task<IReadOnlyList<TickEntry>> GetWeekAsync(Week week, string? language, string? memberId = null, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var rows = await connection.QueryAsync<TickRow>(new CommandDefinition(
            """
            SELECT t.id, t.member_id, t.chore_id, c.name AS chore_name, c.category_id, g.color,
                   t.points, t.done_on, t.done_at, t.comment
            FROM ticks t
            JOIN chores c ON c.id = t.chore_id
            JOIN categories g ON g.id = c.category_id
            WHERE t.deleted_at IS NULL
              AND t.done_on >= @From AND t.done_on < @To
              AND (@MemberId IS NULL OR t.member_id = @MemberId)
            ORDER BY t.done_at DESC, t.rowid DESC;
            """,
            new { From = SqlDates.ToSql(week.Start), To = SqlDates.ToSql(week.EndExclusive), MemberId = memberId },
            cancellationToken: cancellationToken));

        return
        [
            .. rows.Select(row => new TickEntry
            {
                Id = row.Id,
                MemberId = row.MemberId,
                ChoreId = row.ChoreId,
                ChoreName = row.ChoreName ?? catalog.FindChoreName(row.ChoreId, language) ?? row.ChoreId,
                CategoryId = row.CategoryId,
                Color = row.Color,
                Points = row.Points,
                DoneOn = SqlDates.FromSql(row.DoneOn),
                DoneAt = row.DoneAt,
                Comment = row.Comment,
            }),
        ];
    }

    private sealed class TickRow
    {
        public string Id { get; set; } = string.Empty;

        public string MemberId { get; set; } = string.Empty;

        public string ChoreId { get; set; } = string.Empty;

        public string? ChoreName { get; set; }

        public string CategoryId { get; set; } = string.Empty;

        public string Color { get; set; } = string.Empty;

        public int Points { get; set; }

        public string DoneOn { get; set; } = string.Empty;

        public DateTimeOffset DoneAt { get; set; }

        public string? Comment { get; set; }
    }
}
