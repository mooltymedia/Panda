using Panda.Core.Household;

namespace Panda.Tests.Household;

public sealed class MemberRepositoryTests
{
    [Fact]
    public async Task AddAsync_GivesEachMemberItsOwnColorAndPlace()
    {
        using var household = await TestHousehold.CreateAsync();

        var lea = await household.Members.AddAsync("  Léa ", cancellationToken: TestContext.Current.CancellationToken);
        var tom = await household.Members.AddAsync("Tom", cancellationToken: TestContext.Current.CancellationToken);

        var members = await household.Members.GetAllAsync(TestContext.Current.CancellationToken);
        Assert.Equal(["Léa", "Tom"], members.Select(member => member.Name));
        Assert.Equal([MemberColors.Bamboo, MemberColors.Mandarin], members.Select(member => member.Color));
        Assert.Equal([1, 2], members.Select(member => member.Position));
        Assert.NotEqual(lea.Id, tom.Id);
    }

    [Fact]
    public async Task AddAsync_WithAChosenColor_KeepsIt()
    {
        using var household = await TestHousehold.CreateAsync();

        var member = await household.Members.AddAsync("Léa", MemberColors.Lilac, TestContext.Current.CancellationToken);

        Assert.Equal(MemberColors.Lilac, member.Color);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Un prénom vraiment beaucoup trop long pour tenir")]
    public async Task AddAsync_WithAnInvalidName_Refuses(string name)
    {
        using var household = await TestHousehold.CreateAsync();

        await Assert.ThrowsAnyAsync<ArgumentException>(() => household.Members.AddAsync(name, cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task AddAsync_WithAnUnknownColor_Refuses()
    {
        using var household = await TestHousehold.CreateAsync();

        await Assert.ThrowsAsync<ArgumentException>(() => household.Members.AddAsync("Léa", "turquoise", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task UpdateAsync_ChangesNameAndColor()
    {
        using var household = await TestHousehold.CreateAsync();
        var member = await household.Members.AddAsync("Léa", cancellationToken: TestContext.Current.CancellationToken);

        await household.Members.UpdateAsync(member.Id, "Léa-Rose", MemberColors.Raspberry, TestContext.Current.CancellationToken);

        var updated = Assert.Single(await household.Members.GetAllAsync(TestContext.Current.CancellationToken));
        Assert.Equal("Léa-Rose", updated.Name);
        Assert.Equal(MemberColors.Raspberry, updated.Color);
    }

    [Fact]
    public async Task RemoveAsync_HidesTheMemberButKeepsItsTicks()
    {
        using var household = await TestHousehold.CreateAsync();
        var lea = await household.Members.AddAsync("Léa", cancellationToken: TestContext.Current.CancellationToken);
        var tom = await household.Members.AddAsync("Tom", cancellationToken: TestContext.Current.CancellationToken);
        await household.TickOnAsync(tom, "kitchen.dishes", TestHousehold.Monday);

        await household.Members.RemoveAsync(tom.Id, TestContext.Current.CancellationToken);

        var remaining = Assert.Single(await household.Members.GetAllAsync(TestContext.Current.CancellationToken));
        Assert.Equal(lea.Id, remaining.Id);
        Assert.Equal(1, await household.Database.ExecuteScalarAsync("SELECT COUNT(*) FROM ticks;"));
    }

    [Fact]
    public void FirstFree_WhenEveryColorIsTaken_StartsAgain()
    {
        Assert.Equal(MemberColors.Bamboo, MemberColors.FirstFree(MemberColors.All.Select(color => color.Key)));
    }
}
