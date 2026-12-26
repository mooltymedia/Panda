using System.Text.RegularExpressions;
using Panda.Core.Catalog;
using Panda.Core.Localization;

namespace Panda.Tests.Catalog;

public sealed partial class ChoreCatalogTests
{
    private static readonly ChoreCatalog Catalog = ChoreCatalog.Embedded;

    [Fact]
    public void Embedded_HasTheElevenCategoriesInOrder()
    {
        Assert.Equal(
            ["home", "kitchen", "laundry", "bathroom", "shopping", "living-room", "outdoors", "children", "pets", "paperwork", "sport"],
            Catalog.Categories.Select(category => category.Id));
    }

    [Fact]
    public void Embedded_OnlyLifestyleCategoriesAreOptional()
    {
        Assert.Equal(
            ["outdoors", "children", "pets", "paperwork", "sport"],
            Catalog.Categories.Where(category => category.Optional).Select(category => category.Id));
    }

    [Fact]
    public void Embedded_IdentifiersAreUniqueAndPrefixedByTheirCategory()
    {
        var chores = Catalog.Categories.SelectMany(category => category.Chores.Select(chore => (Category: category, Chore: chore))).ToList();

        Assert.Equal(Catalog.Categories.Count, Catalog.Categories.Select(category => category.Id).Distinct().Count());
        Assert.Equal(chores.Count, chores.Select(item => item.Chore.Id).Distinct().Count());
        Assert.All(chores, item => Assert.StartsWith(item.Category.Id + ".", item.Chore.Id, StringComparison.Ordinal));
        Assert.All(chores, item => Assert.Matches(IdentifierRegex(), item.Chore.Id));
    }

    [Fact]
    public void Embedded_EveryCategoryHasChoresColorsAndAnIcon()
    {
        Assert.All(Catalog.Categories, category =>
        {
            Assert.NotEmpty(category.Chores);
            Assert.Matches(ColorRegex(), category.Color);
            Assert.Matches(ColorRegex(), category.ColorLight);
            Assert.False(string.IsNullOrWhiteSpace(category.Icon));
        });
    }

    [Fact]
    public void Embedded_PointsStayOnTheOriginalScale()
    {
        Assert.All(Catalog.Categories.SelectMany(category => category.Chores), chore => Assert.InRange(chore.Points, 1, 8));
    }

    [Fact]
    public void Embedded_EveryNameExistsInEveryLanguage()
    {
        var names = Catalog.Categories.Select(category => category.Name)
            .Concat(Catalog.Categories.SelectMany(category => category.Chores).Select(chore => chore.Name))
            .ToList();

        Assert.All(names, name => Assert.All(
            AppLanguages.All,
            language => Assert.False(string.IsNullOrWhiteSpace(name.GetValueOrDefault(language.Code)), $"{name.In(AppLanguages.French)} ({language.Code})")));
    }

    [Fact]
    public void FindChoreName_KnowsTheFourNewLanguages()
    {
        Assert.Equal("Vaciar el lavavajillas", Catalog.FindChoreName("kitchen.dishwasher", AppLanguages.Spanish));
        Assert.Equal("Esvaziar a lava-louças", Catalog.FindChoreName("kitchen.dishwasher", AppLanguages.Portuguese));
        Assert.Equal("Spülmaschine ausräumen", Catalog.FindChoreName("kitchen.dishwasher", AppLanguages.German));
        Assert.Equal("Svuotare la lavastoviglie", Catalog.FindChoreName("kitchen.dishwasher", AppLanguages.Italian));
        Assert.Equal("Vider le lave-vaisselle", Catalog.FindChoreName("kitchen.dishwasher", "ja"));
    }

    [Fact]
    public void FindChoreName_FollowsTheLanguage()
    {
        Assert.Equal("Vider le lave-vaisselle", Catalog.FindChoreName("kitchen.dishwasher", AppLanguages.French));
        Assert.Equal("Emptying the dishwasher", Catalog.FindChoreName("kitchen.dishwasher", AppLanguages.English));
        Assert.Equal("Vider le lave-vaisselle", Catalog.FindChoreName("kitchen.dishwasher", null));
        Assert.Null(Catalog.FindChoreName("kitchen.unknown", AppLanguages.French));
    }

    [Fact]
    public void FindCategoryName_FollowsTheLanguage()
    {
        Assert.Equal("Salle de bain et WC", Catalog.FindCategoryName("bathroom", AppLanguages.French));
        Assert.Equal("Bathroom and toilet", Catalog.FindCategoryName("bathroom", AppLanguages.English));
    }

    [GeneratedRegex("^#[0-9A-F]{6}$")]
    private static partial Regex ColorRegex();

    [GeneratedRegex(@"^[a-z0-9-]+\.[a-z0-9-]+$")]
    private static partial Regex IdentifierRegex();
}
