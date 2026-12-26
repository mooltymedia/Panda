namespace Panda.Core.Ticks;

public sealed class Tick
{
    public required string Id { get; init; }

    public required string MemberId { get; init; }

    public required string ChoreId { get; init; }

    public int Points { get; init; }

    public DateOnly DoneOn { get; init; }

    public DateTimeOffset DoneAt { get; init; }

    public string? Comment { get; init; }
}

public sealed class TickEntry
{
    public required string Id { get; init; }

    public required string MemberId { get; init; }

    public required string ChoreId { get; init; }

    public required string ChoreName { get; init; }

    public required string CategoryId { get; init; }

    public required string Color { get; init; }

    public int Points { get; init; }

    public DateOnly DoneOn { get; init; }

    public DateTimeOffset DoneAt { get; init; }

    public string? Comment { get; init; }
}
