using Panda.Core.Localization;

namespace Panda.Tests.Chores;

public sealed class ChoreRepositoryTests
{
    [Fact]
    public async Task GetCategoriesAsync_ByDefault_ShowsOnlyTheSixEverydayCategories()
    {
        using var household = await TestHousehold.CreateAsync();

        var categories = await household.Chores.GetCategoriesAsync(AppLanguages.French, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(
            ["Maison", "Cuisine", "Linge", "Salle de bain et WC", "Courses", "Salon"],
            categories.Select(category => category.Name));
        Assert.All(categories, category => Assert.NotEmpty(category.Chores));
    }

    [Fact]
    public async Task GetCategoriesAsync_IncludingHidden_ShowsTheWholeCatalog()
    {
        using var household = await TestHousehold.CreateAsync();

        var categories = await household.Chores.GetCategoriesAsync(AppLanguages.French, includeHidden: true, TestContext.Current.CancellationToken);

        Assert.Equal(11, categories.Count);
        Assert.Equal(5, categories.Count(category => category.IsOptional && category.IsHidden));
    }

    [Fact]
    public async Task GetCategoriesAsync_InEnglish_TranslatesCategoriesAndChores()
    {
        using var household = await TestHousehold.CreateAsync();

        var categories = await household.Chores.GetCategoriesAsync(AppLanguages.English, cancellationToken: TestContext.Current.CancellationToken);

        var kitchen = categories.Single(category => category.Id == "kitchen");
        Assert.Equal("Kitchen", kitchen.Name);
        Assert.Equal("Cooking a meal", kitchen.Chores[0].Name);
        Assert.Equal(2, kitchen.Chores[0].Points);
    }

    [Fact]
    public async Task SetCategoryHiddenAsync_ShowsAnOptionalCategory()
    {
        using var household = await TestHousehold.CreateAsync();

        await household.Chores.SetCategoryHiddenAsync("pets", isHidden: false, TestContext.Current.CancellationToken);

        var categories = await household.Chores.GetCategoriesAsync(AppLanguages.French, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Contains(categories, category => category.Name == "Animaux");
    }

    [Fact]
    public async Task SetChoreHiddenAsync_RemovesTheChoreFromTheBoardOnly()
    {
        using var household = await TestHousehold.CreateAsync();

        await household.Chores.SetChoreHiddenAsync("kitchen.microwave", isHidden: true, TestContext.Current.CancellationToken);

        var visible = await household.Chores.GetCategoriesAsync(AppLanguages.French, cancellationToken: TestContext.Current.CancellationToken);
        var all = await household.Chores.GetCategoriesAsync(AppLanguages.French, includeHidden: true, TestContext.Current.CancellationToken);
        Assert.DoesNotContain(visible.Single(category => category.Id == "kitchen").Chores, chore => chore.Id == "kitchen.microwave");
        Assert.True(all.Single(category => category.Id == "kitchen").Chores.Single(chore => chore.Id == "kitchen.microwave").IsHidden);
    }

    [Fact]
    public async Task SetChorePointsAsync_ChangesTheValue()
    {
        using var household = await TestHousehold.CreateAsync();

        await household.Chores.SetChorePointsAsync("kitchen.dishes", 7, TestContext.Current.CancellationToken);

        var categories = await household.Chores.GetCategoriesAsync(AppLanguages.French, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(7, categories.Single(category => category.Id == "kitchen").Chores.Single(chore => chore.Id == "kitchen.dishes").Points);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    public async Task SetChorePointsAsync_OutsideTheScale_Refuses(int points)
    {
        using var household = await TestHousehold.CreateAsync();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => household.Chores.SetChorePointsAsync("kitchen.dishes", points, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task AddChoreAsync_AppendsTheHouseholdsOwnChore()
    {
        using var household = await TestHousehold.CreateAsync();

        var added = await household.Chores.AddChoreAsync("kitchen", "  Machine à pain ", 3, TestContext.Current.CancellationToken);

        var kitchen = (await household.Chores.GetCategoriesAsync(AppLanguages.English, cancellationToken: TestContext.Current.CancellationToken))
            .Single(category => category.Id == "kitchen");
        var last = kitchen.Chores[^1];
        Assert.Equal(added.Id, last.Id);
        Assert.Equal("Machine à pain", last.Name);
        Assert.Equal(3, last.Points);
        Assert.True(last.IsCustom);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Une tâche au nom interminable qui ne tiendrait jamais dans une pastille")]
    public async Task AddChoreAsync_WithAnInvalidName_Refuses(string name)
    {
        using var household = await TestHousehold.CreateAsync();

        await Assert.ThrowsAnyAsync<ArgumentException>(
            () => household.Chores.AddChoreAsync("kitchen", name, 3, TestContext.Current.CancellationToken));
    }
}
