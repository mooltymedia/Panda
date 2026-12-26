using Microsoft.Data.Sqlite;
using Panda.Core.Data.Migrations;

namespace Panda.Tests.Data;

public sealed class DatabaseMigratorTests : IDisposable
{
    private const string Now = "2026-12-23T10:00:00Z";

    private readonly TemporaryDatabase _database = new();
    private readonly MutableTimeProvider _clock = new(new DateTimeOffset(2026, 12, 23, 10, 0, 0, TimeSpan.Zero));

    public void Dispose() => _database.Dispose();

    [Fact]
    public void LoadEmbedded_FindsInitialSchema()
    {
        var first = Assert.Single(DatabaseMigration.LoadEmbedded(), migration => migration.Version == 1);

        Assert.Equal("initial_schema", first.Name);
    }

    [Fact]
    public async Task MigrateAsync_OnNewDatabase_CreatesTheFourTables()
    {
        var migrator = CreateMigrator();

        var result = await migrator.MigrateAsync(TestContext.Current.CancellationToken);

        Assert.True(result.WasCreated);
        Assert.Null(result.BackupPath);
        Assert.Equal(migrator.LatestVersion, await _database.ExecuteScalarAsync("PRAGMA user_version;"));
        Assert.Equal(
            ["categories", "chores", "members", "ticks"],
            await _database.QueryStringsAsync("SELECT name FROM sqlite_schema WHERE type = 'table' ORDER BY name;"));
    }

    [Fact]
    public async Task MigrateAsync_WhenAlreadyUpToDate_DoesNothing()
    {
        var migrator = CreateMigrator();
        await migrator.MigrateAsync(TestContext.Current.CancellationToken);

        var result = await migrator.MigrateAsync(TestContext.Current.CancellationToken);

        Assert.False(result.WasCreated);
        Assert.False(result.WasUpgraded);
        Assert.Equal(migrator.LatestVersion, result.CurrentVersion);
    }

    [Fact]
    public async Task MigrateAsync_WhenTheDatabaseIsNewer_Refuses()
    {
        var migrator = CreateMigrator();
        await migrator.MigrateAsync(TestContext.Current.CancellationToken);
        await _database.ExecuteAsync($"PRAGMA user_version = {migrator.LatestVersion + 1};");

        await Assert.ThrowsAsync<InvalidOperationException>(() => migrator.MigrateAsync(TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    public async Task Schema_RejectsPointsOutsideTheScale(int points)
    {
        await CreateMigrator().MigrateAsync(TestContext.Current.CancellationToken);
        await InsertCategoryAsync();

        await Assert.ThrowsAsync<SqliteException>(() => _database.ExecuteAsync(
            $"INSERT INTO chores (id, category_id, points, position, created_at, updated_at) VALUES ('kitchen.meal', 'kitchen', {points}, 10, '{Now}', '{Now}');"));
    }

    [Fact]
    public async Task Schema_RejectsAChoreWithoutItsCategory()
    {
        await CreateMigrator().MigrateAsync(TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<SqliteException>(() => _database.ExecuteAsync(
            $"INSERT INTO chores (id, category_id, points, position, created_at, updated_at) VALUES ('kitchen.meal', 'kitchen', 2, 10, '{Now}', '{Now}');"));
    }

    [Fact]
    public async Task Schema_RejectsATickWithAMalformedDay()
    {
        await CreateMigrator().MigrateAsync(TestContext.Current.CancellationToken);
        await InsertCategoryAsync();
        await _database.ExecuteAsync(
            $"INSERT INTO chores (id, category_id, points, position, created_at, updated_at) VALUES ('kitchen.meal', 'kitchen', 2, 10, '{Now}', '{Now}');");
        await _database.ExecuteAsync(
            $"INSERT INTO members (id, name, color, position, created_at, updated_at) VALUES ('m1', 'Léa', 'bamboo', 1, '{Now}', '{Now}');");

        await Assert.ThrowsAsync<SqliteException>(() => _database.ExecuteAsync(
            $"INSERT INTO ticks (id, member_id, chore_id, points, done_on, done_at, created_at, updated_at) VALUES ('t1', 'm1', 'kitchen.meal', 2, '23/12/2026', '{Now}', '{Now}', '{Now}');"));
    }

    [Fact]
    public async Task Schema_RejectsACustomChoreWithoutAName()
    {
        await CreateMigrator().MigrateAsync(TestContext.Current.CancellationToken);
        await InsertCategoryAsync();

        await Assert.ThrowsAsync<SqliteException>(() => _database.ExecuteAsync(
            $"INSERT INTO chores (id, category_id, points, position, is_custom, created_at, updated_at) VALUES ('x', 'kitchen', 2, 10, 1, '{Now}', '{Now}');"));
    }

    private Task InsertCategoryAsync() => _database.ExecuteAsync(
        $"INSERT INTO categories (id, icon, color, color_light, position, created_at, updated_at) VALUES ('kitchen', 'kitchen', '#0FA89A', '#3DD6C2', 10, '{Now}', '{Now}');");

    private DatabaseMigrator CreateMigrator() => new(_database.ConnectionFactory, _database.BackupsDirectory, _clock);
}
