using Panda.Core.Demo;
using Panda.Core.Weeks;

namespace Panda.Tests.Demo;

public sealed class DemoHouseholdTests
{
    [Fact]
    public async Task SeedAsync_CreatesTwoMembersWithNineWeeksOfTicks()
    {
        using var household = await TestHousehold.CreateAsync();
        var demo = new DemoHousehold(household.Database.ConnectionFactory, household.Members, household.Chores, household.Clock);
        var cancellationToken = TestContext.Current.CancellationToken;

        Assert.True(await demo.SeedAsync(cancellationToken));

        var members = await household.Members.GetAllAsync(cancellationToken);
        Assert.Equal(["Léa", "Tom"], members.Select(member => member.Name));

        var weeks = await household.Stats.GetWeeklySeriesAsync(Week.Of(TestHousehold.Monday), 10, cancellationToken);
        Assert.Equal(0, weeks[0].Points.Values.Sum());
        Assert.All(weeks.Skip(1), week => Assert.All(members, member => Assert.True(week.For(member.Id) > 0)));

        Assert.Equal(0, await household.Database.ExecuteScalarAsync("SELECT COUNT(*) FROM ticks WHERE done_on > '2026-12-23'"));
        Assert.Equal(9, (await household.Chores.GetCategoriesAsync("fr", cancellationToken: cancellationToken)).Count);
    }

    [Fact]
    public async Task SeedAsync_DoesNothingWhenTheHouseholdAlreadyHasMembers()
    {
        using var household = await TestHousehold.CreateAsync();
        var demo = new DemoHousehold(household.Database.ConnectionFactory, household.Members, household.Chores, household.Clock);
        var cancellationToken = TestContext.Current.CancellationToken;
        await household.Members.AddAsync("Alex", cancellationToken: cancellationToken);

        Assert.False(await demo.SeedAsync(cancellationToken));

        Assert.Single(await household.Members.GetAllAsync(cancellationToken));
        Assert.Equal(0, await household.Database.ExecuteScalarAsync("SELECT COUNT(*) FROM ticks"));
    }
}
