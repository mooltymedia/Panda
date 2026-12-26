namespace Panda.Core.Chores;

public sealed class Category
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public required string Icon { get; init; }

    public required string Color { get; init; }

    public required string ColorLight { get; init; }

    public int Position { get; init; }

    public bool IsOptional { get; init; }

    public bool IsHidden { get; init; }

    public bool IsCustom { get; init; }

    public IReadOnlyList<Chore> Chores { get; init; } = [];
}

public sealed class Chore
{
    public required string Id { get; init; }

    public required string CategoryId { get; init; }

    public required string Name { get; init; }

    public int Points { get; init; }

    public int Position { get; init; }

    public bool IsHidden { get; init; }

    public bool IsCustom { get; init; }
}
