using System.Globalization;
using Panda.Core.Demo;

namespace Panda.Tests.Demo;

public sealed class DemoClockTests
{
    [Theory]
    [InlineData("2026-12-21T00:05:00Z")]
    [InlineData("2026-12-23T12:00:00Z")]
    [InlineData("2026-12-27T09:00:00Z")]
    [InlineData("2026-12-27T23:30:00Z")]
    public void Clock_StartsOnTheSundayEveningOfTheCurrentWeek(string start)
    {
        var clock = new DemoClock(new MutableTimeProvider(DateTimeOffset.Parse(start, CultureInfo.InvariantCulture), TimeZoneInfo.Utc));

        Assert.Equal(new DateTime(2026, 12, 27, 20, 0, 0), clock.GetLocalNow().DateTime);
    }

    [Fact]
    public void Clock_KeepsRunning()
    {
        var real = new MutableTimeProvider(new DateTimeOffset(2026, 12, 23, 12, 0, 0, TimeSpan.Zero), TimeZoneInfo.Utc);
        var clock = new DemoClock(real);

        real.Advance(TimeSpan.FromMinutes(10));

        Assert.Equal(new DateTime(2026, 12, 27, 20, 10, 0), clock.GetLocalNow().DateTime);
    }
}
