using System.Diagnostics;
using Dapper;
using Panda.Core.Catalog;
using Panda.Core.Cloud;
using Panda.Core.Configuration;
using Panda.Core.Data;

namespace Panda.Core.Household;

public sealed class HouseholdReset(
    ISqliteConnectionFactory connectionFactory,
    ICatalogSynchronizer catalog,
    DatabaseBackup localBackup,
    IPandaSettingsStore settings,
    CloudBackup? backup = null)
{
    public const string BeforeResetLabel = "avant-remise-a-zero";

    private const string ErasePointsSql = "DELETE FROM ticks;";

    private const string EraseHouseholdSql =
        """
        DELETE FROM ticks;
        DELETE FROM chores;
        DELETE FROM categories;
        DELETE FROM members;
        """;

    public async Task ErasePointsAsync(CancellationToken cancellationToken = default)
    {
        await EraseAsync(ErasePointsSql, cancellationToken);
        await UpdateCopyAsync(copy => copy.SaveAsync(cancellationToken));
    }

    public async Task EraseHouseholdAsync(CancellationToken cancellationToken = default)
    {
        await EraseAsync(EraseHouseholdSql, cancellationToken);
        await UpdateCopyAsync(copy => copy.ForgetOwnAsync(cancellationToken));
        await catalog.SynchronizeAsync(cancellationToken);
        settings.Settings.ActiveMemberId = string.Empty;
        settings.Settings.IsMemberSettled = false;
        settings.Settings.CelebratedWeek = string.Empty;
        settings.Save();
    }

    private async Task EraseAsync(string sql, CancellationToken cancellationToken)
    {
        await localBackup.CreateAsync(BeforeResetLabel, cancellationToken);

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var isShared = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(*) FROM sync_state WHERE household_id IS NOT NULL;",
            transaction: transaction,
            cancellationToken: cancellationToken)) > 0;
        if (isShared)
        {
            throw new InvalidOperationException("A shared household cannot be reset.");
        }

        await connection.ExecuteAsync(new CommandDefinition(sql, transaction: transaction, cancellationToken: cancellationToken));
        await transaction.CommitAsync(cancellationToken);
    }

    private async Task UpdateCopyAsync(Func<CloudBackup, Task> update)
    {
        if (backup is null)
        {
            return;
        }

        try
        {
            await update(backup);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            Trace.TraceError(exception.ToString());
        }
    }
}
