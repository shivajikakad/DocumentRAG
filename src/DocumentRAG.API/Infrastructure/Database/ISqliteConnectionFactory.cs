
using Microsoft.Data.Sqlite;

namespace DocumentRAG.API.Infrastructure.Database;

public interface ISqliteConnectionFactory
{
    Task<SqliteConnection> OpenConnectionAsync(
        CancellationToken cancellationToken = default);
}
