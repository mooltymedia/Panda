using Dapper;
using Panda.Core.Catalog;
using Panda.Core.Data;

namespace Panda.Core.Chores;

public interface IChoreRepository
{
    Task<IReadOnlyList<Category>> GetCategoriesAsync(string? language, bool includeHidden = false, CancellationToken cancellationToken = default);

    Task SetCategoryHiddenAsync(string categoryId, bool isHidden, CancellationToken cancellationToken = default);

    Task SetChoreHiddenAsync(string choreId, bool isHidden, CancellationToken cancellationToken = default);

    Task SetChorePointsAsync(string choreId, int points, CancellationToken cancellationToken = default);

    Task<Chore> AddChoreAsync(string categoryId, string name, int points, CancellationToken cancellationToken = default);
}

public sealed class ChoreRepository(
    ISqliteConnectionFactory connectionFactory,
    ChoreCatalog catalog,
    TimeProvider timeProvider) : IChoreRepository
{
    public const int MaxNameLength = 40;

    private const int PositionStep = 10;

    public async Task<IReadOnlyList<Category>> GetCategoriesAsync(string? language, bool includeHidden = false, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var categoryRows = await connection.QueryAsync<CategoryRow>(new CommandDefinition(
            """
            SELECT id, name, icon, color, color_light, position, is_optional, is_hidden, is_custom
            FROM categories
            WHERE @IncludeHidden = 1 OR is_hidden = 0
            ORDER BY position, id;
            """,
            new { IncludeHidden = includeHidden ? 1 : 0 },
            cancellationToken: cancellationToken));

        var choreRows = await connection.QueryAsync<ChoreRow>(new CommandDefinition(
            """
            SELECT id, category_id, name, points, position, is_hidden, is_custom
            FROM chores
            WHERE @IncludeHidden = 1 OR is_hidden = 0
            ORDER BY position, id;
            """,
            new { IncludeHidden = includeHidden ? 1 : 0 },
            cancellationToken: cancellationToken));

        var choresByCategory = choreRows
            .Select(row => new Chore
            {
                Id = row.Id,
                CategoryId = row.CategoryId,
                Name = row.Name ?? catalog.FindChoreName(row.Id, language) ?? row.Id,
                Points = row.Points,
                Position = row.Position,
                IsHidden = row.IsHidden,
                IsCustom = row.IsCustom,
            })
            .ToLookup(chore => chore.CategoryId, StringComparer.Ordinal);

        return
        [
            .. categoryRows.Select(row => new Category
            {
                Id = row.Id,
                Name = row.Name ?? catalog.FindCategoryName(row.Id, language) ?? row.Id,
                Icon = row.Icon,
                Color = row.Color,
                ColorLight = row.ColorLight,
                Position = row.Position,
                IsOptional = row.IsOptional,
                IsHidden = row.IsHidden,
                IsCustom = row.IsCustom,
                Chores = [.. choresByCategory[row.Id]],
            }),
        ];
    }

    public async Task SetCategoryHiddenAsync(string categoryId, bool isHidden, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE categories SET is_hidden = @IsHidden, updated_at = @Timestamp WHERE id = @CategoryId;",
            new { CategoryId = categoryId, IsHidden = isHidden, Timestamp = timeProvider.GetUtcNow() },
            cancellationToken: cancellationToken));
    }

    public async Task SetChoreHiddenAsync(string choreId, bool isHidden, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE chores SET is_hidden = @IsHidden, updated_at = @Timestamp WHERE id = @ChoreId;",
            new { ChoreId = choreId, IsHidden = isHidden, Timestamp = timeProvider.GetUtcNow() },
            cancellationToken: cancellationToken));
    }

    public async Task SetChorePointsAsync(string choreId, int points, CancellationToken cancellationToken = default)
    {
        EnsureValidPoints(points);

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE chores SET points = @Points, updated_at = @Timestamp WHERE id = @ChoreId;",
            new { ChoreId = choreId, Points = points, Timestamp = timeProvider.GetUtcNow() },
            cancellationToken: cancellationToken));
    }

    public async Task<Chore> AddChoreAsync(string categoryId, string name, int points, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(categoryId);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        EnsureValidPoints(points);

        var cleanName = name.Trim();
        if (cleanName.Length > MaxNameLength)
        {
            throw new ArgumentException($"A chore name cannot exceed {MaxNameLength} characters.", nameof(name));
        }

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var lastPosition = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COALESCE(MAX(position), 0) FROM chores WHERE category_id = @CategoryId;",
            new { CategoryId = categoryId },
            cancellationToken: cancellationToken));

        var chore = new Chore
        {
            Id = Guid.NewGuid().ToString("N"),
            CategoryId = categoryId,
            Name = cleanName,
            Points = points,
            Position = lastPosition + PositionStep,
            IsCustom = true,
        };

        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO chores (id, category_id, name, points, position, is_custom, created_at, updated_at)
            VALUES (@Id, @CategoryId, @Name, @Points, @Position, 1, @Timestamp, @Timestamp);
            """,
            new { chore.Id, chore.CategoryId, chore.Name, chore.Points, chore.Position, Timestamp = timeProvider.GetUtcNow() },
            cancellationToken: cancellationToken));

        return chore;
    }

    private static void EnsureValidPoints(int points)
    {
        if (points is < ChoreCatalog.MinPoints or > ChoreCatalog.MaxPoints)
        {
            throw new ArgumentOutOfRangeException(
                nameof(points), points, $"Points must be between {ChoreCatalog.MinPoints} and {ChoreCatalog.MaxPoints}.");
        }
    }

    private sealed class CategoryRow
    {
        public string Id { get; set; } = string.Empty;

        public string? Name { get; set; }

        public string Icon { get; set; } = string.Empty;

        public string Color { get; set; } = string.Empty;

        public string ColorLight { get; set; } = string.Empty;

        public int Position { get; set; }

        public bool IsOptional { get; set; }

        public bool IsHidden { get; set; }

        public bool IsCustom { get; set; }
    }

    private sealed class ChoreRow
    {
        public string Id { get; set; } = string.Empty;

        public string CategoryId { get; set; } = string.Empty;

        public string? Name { get; set; }

        public int Points { get; set; }

        public int Position { get; set; }

        public bool IsHidden { get; set; }

        public bool IsCustom { get; set; }
    }
}
