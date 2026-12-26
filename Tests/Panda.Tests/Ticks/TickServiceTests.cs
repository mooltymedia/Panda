using Panda.Core.Localization;
using Panda.Core.Weeks;

namespace Panda.Tests.Ticks;

public sealed class TickServiceTests
{
    [Fact]
    public async Task AddAsync_RecordsWhoDidWhatAndWhen()
    {
        using var household = await TestHousehold.CreateAsync();
        var lea = await household.Members.AddAsync("Léa", cancellationToken: TestContext.Current.CancellationToken);

        var tick = await household.Ticks.AddAsync(lea.Id, "kitchen.dishwasher", "  avec les casseroles ", TestContext.Current.CancellationToken);

        Assert.Equal(lea.Id, tick.MemberId);
        Assert.Equal("kitchen.dishwasher", tick.ChoreId);
        Assert.Equal(4, tick.Points);
        Assert.Equal(new DateOnly(2026, 12, 23), tick.DoneOn);
        Assert.Equal(new DateTimeOffset(2026, 12, 23, 10, 0, 0, TimeSpan.Zero), tick.DoneAt);
        Assert.Equal("avec les casseroles", tick.Comment);
    }

    [Fact]
    public async Task AddAsync_FreezesThePointsOfTheDay()
    {
        using var household = await TestHousehold.CreateAsync();
        var lea = await household.Members.AddAsync("Léa", cancellationToken: TestContext.Current.CancellationToken);
        await household.TickOnAsync(lea, "kitchen.dishes", TestHousehold.Monday);

        await household.Chores.SetChorePointsAsync("kitchen.dishes", 9, TestContext.Current.CancellationToken);
        await household.TickOnAsync(lea, "kitchen.dishes", TestHousehold.Monday.AddDays(1));

        var week = await household.Ticks.GetWeekAsync(Week.Of(TestHousehold.Monday), AppLanguages.French, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal([9, 3], week.Select(entry => entry.Points));
    }

    [Fact]
    public async Task AddAsync_UsesTheLocalDayNotTheUtcDay()
    {
        var utcPlusTwo = TimeZoneInfo.CreateCustomTimeZone("test", TimeSpan.FromHours(2), "test", "test");
        using var household = await TestHousehold.CreateAsync(utcPlusTwo);
        var lea = await household.Members.AddAsync("Léa", cancellationToken: TestContext.Current.CancellationToken);
        household.Clock.Set(new DateTimeOffset(2026, 12, 27, 23, 30, 0, TimeSpan.Zero));

        var tick = await household.Ticks.AddAsync(lea.Id, "kitchen.dishes", cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(new DateOnly(2026, 12, 28), tick.DoneOn);
        Assert.Equal(new DateTimeOffset(2026, 12, 27, 23, 30, 0, TimeSpan.Zero), tick.DoneAt);
        Assert.Empty(await household.Ticks.GetWeekAsync(Week.Of(TestHousehold.Monday), AppLanguages.French, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Single(await household.Ticks.GetWeekAsync(Week.Of(TestHousehold.Monday).Next, AppLanguages.French, cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task AddAsync_WithAnUnknownMemberOrChore_Refuses()
    {
        using var household = await TestHousehold.CreateAsync();
        var lea = await household.Members.AddAsync("Léa", cancellationToken: TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => household.Ticks.AddAsync("nobody", "kitchen.dishes", cancellationToken: TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => household.Ticks.AddAsync(lea.Id, "kitchen.unknown", cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task AddAsync_WithATooLongComment_Refuses()
    {
        using var household = await TestHousehold.CreateAsync();
        var lea = await household.Members.AddAsync("Léa", cancellationToken: TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<ArgumentException>(
            () => household.Ticks.AddAsync(lea.Id, "kitchen.dishes", new string('a', 101), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task GetWeekAsync_ListsTheWeekNewestFirstWithNamesAndColors()
    {
        using var household = await TestHousehold.CreateAsync();
        var lea = await household.Members.AddAsync("Léa", cancellationToken: TestContext.Current.CancellationToken);
        var tom = await household.Members.AddAsync("Tom", cancellationToken: TestContext.Current.CancellationToken);
        await household.TickOnAsync(lea, "kitchen.dishwasher", TestHousehold.Monday.AddDays(-1), hour: 23);
        await household.TickOnAsync(lea, "kitchen.dishwasher", TestHousehold.Monday, hour: 8);
        await household.TickOnAsync(tom, "shopping.big", TestHousehold.Monday.AddDays(6), hour: 23);
        await household.TickOnAsync(tom, "home.mopping", TestHousehold.Monday.AddDays(7), hour: 0);

        var week = await household.Ticks.GetWeekAsync(Week.Of(TestHousehold.Monday), AppLanguages.French, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(["Grandes courses", "Vider le lave-vaisselle"], week.Select(entry => entry.ChoreName));
        Assert.Equal([tom.Id, lea.Id], week.Select(entry => entry.MemberId));
        Assert.Equal(["#F57C2A", "#0FA89A"], week.Select(entry => entry.Color));
        Assert.Equal(["shopping", "kitchen"], week.Select(entry => entry.CategoryId));
    }

    [Fact]
    public async Task GetWeekAsync_ForOneMember_KeepsOnlyItsTicks()
    {
        using var household = await TestHousehold.CreateAsync();
        var lea = await household.Members.AddAsync("Léa", cancellationToken: TestContext.Current.CancellationToken);
        var tom = await household.Members.AddAsync("Tom", cancellationToken: TestContext.Current.CancellationToken);
        await household.TickOnAsync(lea, "kitchen.dishwasher", TestHousehold.Monday);
        await household.TickOnAsync(tom, "shopping.big", TestHousehold.Monday);

        var week = await household.Ticks.GetWeekAsync(Week.Of(TestHousehold.Monday), AppLanguages.English, tom.Id, TestContext.Current.CancellationToken);

        Assert.Equal("Big grocery run", Assert.Single(week).ChoreName);
    }

    [Fact]
    public async Task GetWeekAsync_WhenTwoTicksShareTheSameSecond_KeepsTheLastOneFirst()
    {
        using var household = await TestHousehold.CreateAsync();
        var lea = await household.Members.AddAsync("Léa", cancellationToken: TestContext.Current.CancellationToken);
        await household.TickOnAsync(lea, "kitchen.meal", TestHousehold.Monday);
        await household.TickOnAsync(lea, "kitchen.dishes", TestHousehold.Monday);

        var week = await household.Ticks.GetWeekAsync(Week.Of(TestHousehold.Monday), AppLanguages.French, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(["Vaisselle", "Repas"], week.Select(entry => entry.ChoreName));
    }

    [Fact]
    public async Task GetWeekAsync_KeepsShowingAChoreHiddenAfterwards()
    {
        using var household = await TestHousehold.CreateAsync();
        var lea = await household.Members.AddAsync("Léa", cancellationToken: TestContext.Current.CancellationToken);
        await household.TickOnAsync(lea, "kitchen.microwave", TestHousehold.Monday);

        await household.Chores.SetChoreHiddenAsync("kitchen.microwave", isHidden: true, TestContext.Current.CancellationToken);

        var week = await household.Ticks.GetWeekAsync(Week.Of(TestHousehold.Monday), AppLanguages.French, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("Micro-ondes", Assert.Single(week).ChoreName);
    }

    [Fact]
    public async Task RemoveAsync_TakesTheTickOutOfTheWeek()
    {
        using var household = await TestHousehold.CreateAsync();
        var lea = await household.Members.AddAsync("Léa", cancellationToken: TestContext.Current.CancellationToken);
        var kept = await household.TickOnAsync(lea, "kitchen.meal", TestHousehold.Monday);
        var removed = await household.TickOnAsync(lea, "kitchen.dishes", TestHousehold.Monday);

        var wasRemoved = await household.Ticks.RemoveAsync(removed.Id, TestContext.Current.CancellationToken);
        var removedAgain = await household.Ticks.RemoveAsync(removed.Id, TestContext.Current.CancellationToken);

        var week = await household.Ticks.GetWeekAsync(Week.Of(TestHousehold.Monday), AppLanguages.French, cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(wasRemoved);
        Assert.False(removedAgain);
        Assert.Equal(kept.Id, Assert.Single(week).Id);
    }
}
