using Panda.Core.Catalog;
using Panda.Core.Data.Migrations;
using Panda.Tests.Data;

namespace Panda.Tests.Catalog;

public sealed class CatalogSynchronizerTests : IDisposable
{
    private static readonly ChoreCatalog Catalog = ChoreCatalog.Embedded;

    private readonly TemporaryDatabase _database = new();
    private readonly MutableTimeProvider _clock = new(new DateTimeOffset(2026, 12, 23, 10, 0, 0, TimeSpan.Zero));

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task SynchronizeAsync_OnNewDatabase_AddsTheWholeCatalog()
    {
        await MigrateAsync();

        var changes = await CreateSynchronizer(Catalog).SynchronizeAsync(TestContext.Current.CancellationToken);

        var choreCount = Catalog.Categories.Sum(category => category.Chores.Count);
        Assert.Equal(new CatalogChanges(Catalog.Categories.Count, choreCount), changes);
        Assert.Equal(Catalog.Categories.Count, await _database.ExecuteScalarAsync("SELECT COUNT(*) FROM categories;"));
        Assert.Equal(choreCount, await _database.ExecuteScalarAsync("SELECT COUNT(*) FROM chores;"));
    }

    [Fact]
    public async Task SynchronizeAsync_HidesOptionalCategoriesUntilTheyAreChosen()
    {
        await MigrateAsync();

        await CreateSynchronizer(Catalog).SynchronizeAsync(TestContext.Current.CancellationToken);

        Assert.Equal(
            ["children", "outdoors", "paperwork", "pets", "sport"],
            await _database.QueryStringsAsync("SELECT id FROM categories WHERE is_hidden = 1 ORDER BY id;"));
    }

    [Fact]
    public async Task SynchronizeAsync_KeepsTheCatalogOrder()
    {
        await MigrateAsync();

        await CreateSynchronizer(Catalog).SynchronizeAsync(TestContext.Current.CancellationToken);

        Assert.Equal(
            Catalog.Categories.Select(category => category.Id),
            await _database.QueryStringsAsync("SELECT id FROM categories ORDER BY position;"));
        Assert.Equal(
            Catalog.Categories[1].Chores.Select(chore => chore.Id),
            await _database.QueryStringsAsync("SELECT id FROM chores WHERE category_id = 'kitchen' ORDER BY position;"));
    }

    [Fact]
    public async Task SynchronizeAsync_RunTwice_AddsNothingAndKeepsWhatTheHouseholdChanged()
    {
        await MigrateAsync();
        var synchronizer = CreateSynchronizer(Catalog);
        await synchronizer.SynchronizeAsync(TestContext.Current.CancellationToken);
        await _database.ExecuteAsync("UPDATE chores SET points = 9, is_hidden = 1 WHERE id = 'kitchen.dishes';");
        await _database.ExecuteAsync("UPDATE categories SET is_hidden = 0 WHERE id = 'pets';");

        var changes = await synchronizer.SynchronizeAsync(TestContext.Current.CancellationToken);

        Assert.Equal(new CatalogChanges(0, 0), changes);
        Assert.Equal(9, await _database.ExecuteScalarAsync("SELECT points FROM chores WHERE id = 'kitchen.dishes';"));
        Assert.Equal(1, await _database.ExecuteScalarAsync("SELECT is_hidden FROM chores WHERE id = 'kitchen.dishes';"));
        Assert.Equal(0, await _database.ExecuteScalarAsync("SELECT is_hidden FROM categories WHERE id = 'pets';"));
    }

    [Fact]
    public async Task SynchronizeAsync_WhenTheCatalogGrows_AddsOnlyWhatIsNew()
    {
        await MigrateAsync();
        var smaller = new ChoreCatalog(
        [
            Catalog.Categories[0],
            new CatalogCategory
            {
                Id = Catalog.Categories[1].Id,
                Icon = Catalog.Categories[1].Icon,
                Color = Catalog.Categories[1].Color,
                ColorLight = Catalog.Categories[1].ColorLight,
                Name = Catalog.Categories[1].Name,
                Chores = [.. Catalog.Categories[1].Chores.Take(3)],
            },
        ]);
        await CreateSynchronizer(smaller).SynchronizeAsync(TestContext.Current.CancellationToken);

        var changes = await CreateSynchronizer(Catalog).SynchronizeAsync(TestContext.Current.CancellationToken);

        var totalChores = Catalog.Categories.Sum(category => category.Chores.Count);
        Assert.Equal(Catalog.Categories.Count - 2, changes.AddedCategories);
        Assert.Equal(totalChores - Catalog.Categories[0].Chores.Count - 3, changes.AddedChores);
        Assert.Equal(totalChores, await _database.ExecuteScalarAsync("SELECT COUNT(*) FROM chores;"));
    }

    private CatalogSynchronizer CreateSynchronizer(ChoreCatalog catalog) => new(_database.ConnectionFactory, catalog, _clock);

    private Task<DatabaseMigrationResult> MigrateAsync() =>
        new DatabaseMigrator(_database.ConnectionFactory, _database.BackupsDirectory, _clock).MigrateAsync(TestContext.Current.CancellationToken);
}
