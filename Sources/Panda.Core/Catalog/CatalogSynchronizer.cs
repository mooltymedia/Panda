using Dapper;
using Panda.Core.Data;

namespace Panda.Core.Catalog;

public sealed record CatalogChanges(int AddedCategories, int AddedChores);

public interface ICatalogSynchronizer
{
    Task<CatalogChanges> SynchronizeAsync(CancellationToken cancellationToken = default);
}

public sealed class CatalogSynchronizer(
    ISqliteConnectionFactory connectionFactory,
    ChoreCatalog catalog,
    TimeProvider timeProvider) : ICatalogSynchronizer
{
    private const int PositionStep = 10;

    public async Task<CatalogChanges> SynchronizeAsync(CancellationToken cancellationToken = default)
    {
        var timestamp = timeProvider.GetUtcNow();

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var knownCategories = (await connection.QueryAsync<string>(new CommandDefinition(
            "SELECT id FROM categories;", transaction: transaction, cancellationToken: cancellationToken))).ToHashSet(StringComparer.Ordinal);
        var knownChores = (await connection.QueryAsync<string>(new CommandDefinition(
            "SELECT id FROM chores;", transaction: transaction, cancellationToken: cancellationToken))).ToHashSet(StringComparer.Ordinal);

        var addedCategories = 0;
        var addedChores = 0;

        for (var categoryIndex = 0; categoryIndex < catalog.Categories.Count; categoryIndex++)
        {
            var category = catalog.Categories[categoryIndex];

            if (knownCategories.Add(category.Id))
            {
                await connection.ExecuteAsync(new CommandDefinition(
                    """
                    INSERT INTO categories (id, icon, color, color_light, position, is_optional, is_hidden, created_at, updated_at)
                    VALUES (@Id, @Icon, @Color, @ColorLight, @Position, @Optional, @Optional, @Timestamp, @Timestamp);
                    """,
                    new
                    {
                        category.Id,
                        category.Icon,
                        category.Color,
                        category.ColorLight,
                        Position = (categoryIndex + 1) * PositionStep,
                        category.Optional,
                        Timestamp = timestamp,
                    },
                    transaction,
                    cancellationToken: cancellationToken));
                addedCategories++;
            }

            for (var choreIndex = 0; choreIndex < category.Chores.Count; choreIndex++)
            {
                var chore = category.Chores[choreIndex];

                if (!knownChores.Add(chore.Id))
                {
                    continue;
                }

                await connection.ExecuteAsync(new CommandDefinition(
                    """
                    INSERT INTO chores (id, category_id, points, position, created_at, updated_at)
                    VALUES (@Id, @CategoryId, @Points, @Position, @Timestamp, @Timestamp);
                    """,
                    new
                    {
                        chore.Id,
                        CategoryId = category.Id,
                        chore.Points,
                        Position = (choreIndex + 1) * PositionStep,
                        Timestamp = timestamp,
                    },
                    transaction,
                    cancellationToken: cancellationToken));
                addedChores++;
            }
        }

        await transaction.CommitAsync(cancellationToken);

        return new CatalogChanges(addedCategories, addedChores);
    }
}
