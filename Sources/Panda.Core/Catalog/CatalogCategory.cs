namespace Panda.Core.Catalog;

public sealed class CatalogCategory
{
    public required string Id { get; init; }

    public required string Icon { get; init; }

    public required string Color { get; init; }

    public required string ColorLight { get; init; }

    public bool Optional { get; init; }

    public required LocalizedText Name { get; init; }

    public required IReadOnlyList<CatalogChore> Chores { get; init; }
}

public sealed class CatalogChore
{
    public required string Id { get; init; }

    public required int Points { get; init; }

    public required LocalizedText Name { get; init; }
}
