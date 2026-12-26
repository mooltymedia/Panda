namespace Panda.Core.Weeks;

public readonly record struct Week
{
    private const int DaysPerWeek = 7;

    private Week(DateOnly start) => Start = start;

    public DateOnly Start { get; }

    public DateOnly End => Start.AddDays(DaysPerWeek - 1);

    public DateOnly EndExclusive => Start.AddDays(DaysPerWeek);

    public Week Previous => AddWeeks(-1);

    public Week Next => AddWeeks(1);

    public static Week Of(DateOnly date)
    {
        var daysSinceMonday = ((int)date.DayOfWeek + DaysPerWeek - 1) % DaysPerWeek;
        return new Week(date.AddDays(-daysSinceMonday));
    }

    public Week AddWeeks(int count) => new(Start.AddDays(count * DaysPerWeek));

    public bool Contains(DateOnly date) => date >= Start && date <= End;
}
