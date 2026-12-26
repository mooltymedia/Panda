using Dapper;
using Panda.Core.Data;

namespace Panda.Core.Household;

public interface IMemberRepository
{
    Task<IReadOnlyList<Member>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<Member> AddAsync(string name, string? color = null, CancellationToken cancellationToken = default);

    Task UpdateAsync(string memberId, string name, string color, CancellationToken cancellationToken = default);

    Task RemoveAsync(string memberId, CancellationToken cancellationToken = default);
}

public sealed class MemberRepository(ISqliteConnectionFactory connectionFactory, TimeProvider timeProvider) : IMemberRepository
{
    public const int MaxNameLength = 30;

    public async Task<IReadOnlyList<Member>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var members = await connection.QueryAsync<Member>(new CommandDefinition(
            "SELECT id, name, color, position FROM members WHERE deleted_at IS NULL ORDER BY position, id;",
            cancellationToken: cancellationToken));

        return [.. members];
    }

    public async Task<Member> AddAsync(string name, string? color = null, CancellationToken cancellationToken = default)
    {
        var cleanName = CleanName(name);
        if (color is not null && !MemberColors.IsKnown(color))
        {
            throw new ArgumentException($"Unknown member color '{color}'.", nameof(color));
        }

        var existing = await GetAllAsync(cancellationToken);
        var member = new Member
        {
            Id = Guid.NewGuid().ToString("N"),
            Name = cleanName,
            Color = color ?? MemberColors.FirstFree(existing.Select(item => item.Color)),
            Position = existing.Count == 0 ? 1 : existing.Max(item => item.Position) + 1,
        };

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO members (id, name, color, position, created_at, updated_at)
            VALUES (@Id, @Name, @Color, @Position, @Timestamp, @Timestamp);
            """,
            new { member.Id, member.Name, member.Color, member.Position, Timestamp = timeProvider.GetUtcNow() },
            cancellationToken: cancellationToken));

        return member;
    }

    public async Task UpdateAsync(string memberId, string name, string color, CancellationToken cancellationToken = default)
    {
        var cleanName = CleanName(name);
        if (!MemberColors.IsKnown(color))
        {
            throw new ArgumentException($"Unknown member color '{color}'.", nameof(color));
        }

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE members SET name = @Name, color = @Color, updated_at = @Timestamp WHERE id = @MemberId AND deleted_at IS NULL;",
            new { MemberId = memberId, Name = cleanName, Color = color, Timestamp = timeProvider.GetUtcNow() },
            cancellationToken: cancellationToken));
    }

    public async Task RemoveAsync(string memberId, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE members SET deleted_at = @Timestamp, updated_at = @Timestamp WHERE id = @MemberId AND deleted_at IS NULL;",
            new { MemberId = memberId, Timestamp = timeProvider.GetUtcNow() },
            cancellationToken: cancellationToken));
    }

    private static string CleanName(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        var clean = name.Trim();
        return clean.Length <= MaxNameLength
            ? clean
            : throw new ArgumentException($"A member name cannot exceed {MaxNameLength} characters.", nameof(name));
    }
}
