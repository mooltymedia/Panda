using Panda.Core.Catalog;
using Panda.Core.Chores;
using Panda.Core.Data.Migrations;
using Panda.Core.Household;
using Panda.Core.Stats;
using Panda.Core.Ticks;
using Panda.Tests.Data;

namespace Panda.Tests;

internal sealed class TestHousehold : IDisposable
{
    public static readonly DateOnly Monday = new(2026, 12, 21);

    private TestHousehold(TimeZoneInfo? localTimeZone)
    {
        Clock = new MutableTimeProvider(new DateTimeOffset(2026, 12, 23, 10, 0, 0, TimeSpan.Zero), localTimeZone);
        Members = new MemberRepository(Database.ConnectionFactory, Clock);
        Chores = new ChoreRepository(Database.ConnectionFactory, ChoreCatalog.Embedded, Clock);
        Ticks = new TickService(Database.ConnectionFactory, ChoreCatalog.Embedded, Clock);
        Stats = new StatsService(Database.ConnectionFactory);
    }

    public TemporaryDatabase Database { get; } = new();

    public MutableTimeProvider Clock { get; }

    public MemberRepository Members { get; }

    public ChoreRepository Chores { get; }

    public TickService Ticks { get; }

    public StatsService Stats { get; }

    public static async Task<TestHousehold> CreateAsync(TimeZoneInfo? localTimeZone = null)
    {
        var household = new TestHousehold(localTimeZone);
        var cancellationToken = TestContext.Current.CancellationToken;

        await new DatabaseMigrator(household.Database.ConnectionFactory, household.Database.BackupsDirectory, household.Clock)
            .MigrateAsync(cancellationToken);
        await new CatalogSynchronizer(household.Database.ConnectionFactory, ChoreCatalog.Embedded, household.Clock)
            .SynchronizeAsync(cancellationToken);

        return household;
    }

    public async Task<Tick> TickOnAsync(Member member, string choreId, DateOnly day, int hour = 10)
    {
        Clock.Set(new DateTimeOffset(day.ToDateTime(new TimeOnly(hour, 0)), TimeSpan.Zero));
        return await Ticks.AddAsync(member.Id, choreId, cancellationToken: TestContext.Current.CancellationToken);
    }

    public void Dispose() => Database.Dispose();
}
