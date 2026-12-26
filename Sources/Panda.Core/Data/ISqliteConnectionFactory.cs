using Microsoft.Data.Sqlite;

namespace Panda.Core.Data;

public interface ISqliteConnectionFactory
{
    Task<SqliteConnection> OpenConnectionAsync(CancellationToken cancellationToken = default);
}
