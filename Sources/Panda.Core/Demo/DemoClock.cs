namespace Panda.Core.Demo;

public sealed class DemoClock : TimeProvider
{
    private const int EveningHour = 20;

    private readonly TimeProvider _inner;
    private readonly TimeSpan _offset;

    public DemoClock(TimeProvider inner)
    {
        ArgumentNullException.ThrowIfNull(inner);

        _inner = inner;
        var now = inner.GetLocalNow().DateTime;
        var daysToSunday = (7 - (int)now.DayOfWeek) % 7;
        _offset = now.Date.AddDays(daysToSunday).AddHours(EveningHour) - now;
    }

    public override TimeZoneInfo LocalTimeZone => _inner.LocalTimeZone;

    public override DateTimeOffset GetUtcNow() => _inner.GetUtcNow() + _offset;
}
