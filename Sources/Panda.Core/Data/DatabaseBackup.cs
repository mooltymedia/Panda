using System.Globalization;
using Microsoft.Data.Sqlite;

namespace Panda.Core.Data;

public sealed class DatabaseBackup(ISqliteConnectionFactory connectionFactory, string backupsDirectory, TimeProvider timeProvider)
{
    public async Task<string> CreateAsync(string label, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);

        Directory.CreateDirectory(backupsDirectory);

        var timestamp = timeProvider.GetLocalNow().ToString("yyyy-MM-dd-HHmmss", CultureInfo.InvariantCulture);
        var backupPath = Path.Combine(backupsDirectory, $"panda-{label}-{timestamp}.db");

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var backup = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = backupPath, Pooling = false }.ToString());
        await backup.OpenAsync(cancellationToken);
        connection.BackupDatabase(backup);

        return backupPath;
    }
}