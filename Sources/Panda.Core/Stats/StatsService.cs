using Dapper;
using Microsoft.Data.Sqlite;
using Panda.Core.Data;
using Panda.Core.Weeks;

namespace Panda.Core.Stats;

public interface IStatsService
{
    Task<IReadOnlyList<MemberScore>> GetWeekScoresAsync(Week week, DateOnly today, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<WeekPoints>> GetWeeklySeriesAsync(Week lastWeek, int weekCount, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<WeekPoints>> GetCumulativeSeriesAsync(Week lastWeek, int weekCount, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CategoryPoints>> GetCategoryPointsAsync(DateOnly firstDay, DateOnly lastDay, CancellationToken cancellationToken = default);

    Task<WinStreak?> GetWinStreakAsync(Week currentWeek, CancellationToken cancellationToken = default);
}

public sealed class StatsService(ISqliteConnectionFactory connectionFactory) : IStatsService
{
    private const string ActiveTicks =
        """
        FROM ticks t
        JOIN members m ON m.id = t.member_id AND m.deleted_at IS NULL
        WHERE t.deleted_at IS NULL
        """;

    public async Task<IReadOnlyList<MemberScore>> GetWeekScoresAsync(Week week, DateOnly today, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var memberIds = await LoadMemberIdsAsync(connection, cancellationToken);
        var days = await LoadDailyPointsAsync(connection, week.Start, week.EndExclusive, cancellationToken);

        return
        [
            .. memberIds.Select(memberId => new MemberScore(
                memberId,
                days.Where(day => day.MemberId == memberId).Sum(day => day.Points),
                days.Where(day => day.MemberId == memberId && day.Date == today).Sum(day => day.Points))),
        ];
    }

    public async Task<IReadOnlyList<WeekPoints>> GetWeeklySeriesAsync(Week lastWeek, int weekCount, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(weekCount, 1);

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var memberIds = await LoadMemberIdsAsync(connection, cancellationToken);
        var firstWeek = lastWeek.AddWeeks(1 - weekCount);
        var days = await LoadDailyPointsAsync(connection, firstWeek.Start, lastWeek.EndExclusive, cancellationToken);

        return
        [
            .. Enumerable.Range(0, weekCount)
                .Select(firstWeek.AddWeeks)
                .Select(week => new WeekPoints(week, memberIds.ToDictionary(
                    memberId => memberId,
                    memberId => days.Where(day => day.MemberId == memberId && week.Contains(day.Date)).Sum(day => day.Points)))),
        ];
    }

    public async Task<IReadOnlyList<WeekPoints>> GetCumulativeSeriesAsync(Week lastWeek, int weekCount, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(weekCount, 1);

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var memberIds = await LoadMemberIdsAsync(connection, cancellationToken);
        var firstWeek = lastWeek.AddWeeks(1 - weekCount);
        var days = await LoadDailyPointsAsync(connection, DateOnly.MinValue, lastWeek.EndExclusive, cancellationToken);

        return
        [
            .. Enumerable.Range(0, weekCount)
                .Select(firstWeek.AddWeeks)
                .Select(week => new WeekPoints(week, memberIds.ToDictionary(
                    memberId => memberId,
                    memberId => days.Where(day => day.MemberId == memberId && day.Date <= week.End).Sum(day => day.Points)))),
        ];
    }

    public async Task<IReadOnlyList<CategoryPoints>> GetCategoryPointsAsync(DateOnly firstDay, DateOnly lastDay, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var rows = await connection.QueryAsync<CategoryRow>(new CommandDefinition(
            """
            SELECT c.category_id, t.member_id, SUM(t.points) AS points
            FROM ticks t
            JOIN members m ON m.id = t.member_id AND m.deleted_at IS NULL
            JOIN chores c ON c.id = t.chore_id
            JOIN categories g ON g.id = c.category_id
            WHERE t.deleted_at IS NULL AND t.done_on >= @From AND t.done_on <= @To
            GROUP BY c.category_id, t.member_id
            ORDER BY g.position, c.category_id;
            """,
            new { From = SqlDates.ToSql(firstDay), To = SqlDates.ToSql(lastDay) },
            cancellationToken: cancellationToken));

        return
        [
            .. rows
                .GroupBy(row => row.CategoryId, StringComparer.Ordinal)
                .Select(group => new CategoryPoints(group.Key, group.ToDictionary(row => row.MemberId, row => row.Points))),
        ];
    }

    public async Task<WinStreak?> GetWinStreakAsync(Week currentWeek, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var days = await LoadDailyPointsAsync(connection, DateOnly.MinValue, currentWeek.Start, cancellationToken);
        var winners = days
            .GroupBy(day => Week.Of(day.Date))
            .ToDictionary(
                group => group.Key,
                group => WeekStanding.From(group
                    .GroupBy(day => day.MemberId, StringComparer.Ordinal)
                    .Select(member => KeyValuePair.Create(member.Key, member.Sum(day => day.Points)))).LeaderId);

        var week = currentWeek.Previous;
        if (!winners.TryGetValue(week, out var champion) || champion is null)
        {
            return null;
        }

        var streak = 0;
        while (winners.TryGetValue(week, out var winner) && winner == champion)
        {
            streak++;
            week = week.Previous;
        }

        return new WinStreak(champion, streak);
    }

    private static async Task<List<string>> LoadMemberIdsAsync(SqliteConnection connection, CancellationToken cancellationToken) =>
        (await connection.QueryAsync<string>(new CommandDefinition(
            "SELECT id FROM members WHERE deleted_at IS NULL ORDER BY position, id;",
            cancellationToken: cancellationToken))).AsList();

    private static async Task<List<DailyPoints>> LoadDailyPointsAsync(
        SqliteConnection connection,
        DateOnly from,
        DateOnly toExclusive,
        CancellationToken cancellationToken)
    {
        var rows = await connection.QueryAsync<DailyRow>(new CommandDefinition(
            $"""
            SELECT t.member_id, t.done_on, SUM(t.points) AS points
            {ActiveTicks} AND t.done_on >= @From AND t.done_on < @To
            GROUP BY t.member_id, t.done_on;
            """,
            new { From = SqlDates.ToSql(from), To = SqlDates.ToSql(toExclusive) },
            cancellationToken: cancellationToken));

        return [.. rows.Select(row => new DailyPoints(row.MemberId, SqlDates.FromSql(row.DoneOn), row.Points))];
    }

    private sealed record DailyPoints(string MemberId, DateOnly Date, int Points);

    private sealed class DailyRow
    {
        public string MemberId { get; set; } = string.Empty;

        public string DoneOn { get; set; } = string.Empty;

        public int Points { get; set; }
    }

    private sealed class CategoryRow
    {
        public string CategoryId { get; set; } = string.Empty;

        public string MemberId { get; set; } = string.Empty;

        public int Points { get; set; }
    }
}
