using Microsoft.EntityFrameworkCore;

namespace MusicNewsWatcher.API.DataAccess;

public static class ProviderLogsSchemaInitializer
{
    public static async Task InitializeAsync(MusicWatcherDbContext db, CancellationToken cancellationToken = default)
    {
        string sql;
        if (db.Database.IsSqlite())
        {
            sql = """
                CREATE TABLE IF NOT EXISTS provider_logs (
                    id INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
                    timestamp_utc TEXT NOT NULL,
                    provider_id INTEGER NOT NULL,
                    provider_name TEXT NOT NULL,
                    artist_name TEXT NOT NULL,
                    level TEXT NOT NULL,
                    message TEXT NOT NULL,
                    uri TEXT NOT NULL,
                    http_status_code INTEGER NULL
                );
                """;
        }
        else if (db.Database.IsNpgsql())
        {
            sql = """
                CREATE TABLE IF NOT EXISTS provider_logs (
                    id BIGSERIAL PRIMARY KEY,
                    timestamp_utc timestamp with time zone NOT NULL,
                    provider_id integer NOT NULL,
                    provider_name text NOT NULL,
                    artist_name text NOT NULL,
                    level text NOT NULL,
                    message text NOT NULL,
                    uri text NOT NULL,
                    http_status_code integer NULL
                );
                """;
        }
        else
        {
            throw new NotSupportedException($"Database provider '{db.Database.ProviderName}' is not supported.");
        }

        await db.Database.ExecuteSqlRawAsync(sql, cancellationToken);
        await db.Database.ExecuteSqlRawAsync(
            "CREATE INDEX IF NOT EXISTS ix_provider_logs_provider_timestamp ON provider_logs (provider_id, timestamp_utc DESC);",
            cancellationToken);
    }
}
