namespace Panda.Core.Household;

public sealed class Member
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public required string Color { get; init; }

    public int Position { get; init; }
}
