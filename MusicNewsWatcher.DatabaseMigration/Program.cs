using System.Data;
using System.IO;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using MusicNewsWatcher.API.DataAccess;

namespace MusicNewsWatcher.DatabaseMigration;

internal static class Program
{
    private const int BatchSize = 500;

    private static async Task<int> Main(string[] args)
    {
        try
        {
            AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);

            IConfiguration configuration = new ConfigurationBuilder()
                .SetBasePath(AppContext.BaseDirectory)
                .AddJsonFile("appsettings.json", optional: true, reloadOnChange: false)
                .AddUserSecrets("musicnewswatcher-database-migration-8c3d1a42", optional: true)
                .AddEnvironmentVariables()
                .Build();

            string sourceConnectionString = configuration.GetConnectionString("SourcePostgreSql")
                ?? throw new InvalidOperationException("ConnectionStrings:SourcePostgreSql is not configured.");

            string defaultDatabasePath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "MusicNewsWatcher", "Database", "musicnewswatcher.db");

            string targetConnectionString = configuration.GetConnectionString("TargetSqlite")
                ?? $"Data Source={defaultDatabasePath};Foreign Keys=True";

            var sqliteConnectionString = new SqliteConnectionStringBuilder(targetConnectionString);
            if (!string.IsNullOrWhiteSpace(sqliteConnectionString.DataSource) &&
                !string.Equals(sqliteConnectionString.DataSource, ":memory:", StringComparison.OrdinalIgnoreCase))
            {
                string targetDirectory = Path.GetDirectoryName(Path.GetFullPath(sqliteConnectionString.DataSource))
                    ?? throw new InvalidOperationException("Unable to determine the SQLite database directory.");
                Directory.CreateDirectory(targetDirectory);
            }

            var sourceOptions = new DbContextOptionsBuilder<MusicWatcherDbContext>()
                .UseNpgsql(sourceConnectionString)
                .Options;

            var targetOptions = new DbContextOptionsBuilder<MusicWatcherDbContext>()
                .UseSqlite(targetConnectionString)
                .Options;

            await using var source = new MusicWatcherDbContext(sourceOptions);

            Console.WriteLine("MusicNewsWatcher database migration");
            Console.WriteLine("Source: PostgreSQL");
            Console.WriteLine($"Target: SQLite ({sqliteConnectionString.DataSource})");
            Console.WriteLine();

            DatabaseCounts sourcePreview = await GetCountsAsync(source);
            PrintCounts("Source PostgreSQL", sourcePreview);

            if (!args.Contains("--execute", StringComparer.OrdinalIgnoreCase))
            {
                Console.WriteLine();
                Console.WriteLine("Preview only. No data has been changed.");
                Console.WriteLine("Run with --execute to perform the migration.");
                return 0;
            }

            await using var target = new MusicWatcherDbContext(targetOptions);

            await EnsureTargetIsEmptyAsync(target);
            await target.Database.EnsureCreatedAsync();

            await using var sourceTransaction = await source.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead);
            await using var targetTransaction = await target.Database.BeginTransactionAsync();

            DatabaseCounts sourceCounts = await GetCountsAsync(source);
            if (sourceCounts != sourcePreview)
            {
                throw new InvalidOperationException(
                    "The source database changed after the preview. Run the utility again to review the latest counts.");
            }

            Console.WriteLine();
            Console.WriteLine("Copying data...");

            await CopyAsync(source.MusicProviders, target.MusicProviders, target, "musicproviders");
            await CopyAsync(source.Artists, target.Artists, target, "artists");
            await CopyAsync(source.Albums, target.Albums, target, "albums");
            await CopyAsync(source.Tracks, target.Tracks, target, "tracks");
            await CopyAsync(source.Settings, target.Settings, target, "settings");
            await CopyAsync(source.DownloadHistory, target.DownloadHistory, target, "download_hist");

            DatabaseCounts targetCounts = await GetCountsAsync(target);
            PrintCounts("Target SQLite", targetCounts);

            if (sourceCounts != targetCounts)
            {
                throw new InvalidOperationException(
                    $"Record count validation failed. Source: {sourceCounts}; target: {targetCounts}.");
            }

            await ValidateForeignKeysAsync(target);

            await targetTransaction.CommitAsync();
            await sourceTransaction.CommitAsync();

            Console.WriteLine();
            Console.WriteLine("Migration completed successfully.");
            Console.WriteLine("All six tables were copied and record counts and foreign keys were validated.");
            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine();
            Console.Error.WriteLine("Migration failed:");
            Console.Error.WriteLine(exception);
            return 1;
        }
    }

    private static async Task EnsureTargetIsEmptyAsync(MusicWatcherDbContext target)
    {
        await target.Database.OpenConnectionAsync();

        try
        {
            await using var command = target.Database.GetDbConnection().CreateCommand();
            command.CommandText = """
                SELECT name
                FROM sqlite_master
                WHERE type = 'table'
                  AND name NOT LIKE 'sqlite_%'
                LIMIT 1;
                """;

            object? existingTable = await command.ExecuteScalarAsync();
            if (existingTable is not null)
            {
                throw new InvalidOperationException(
                    $"The SQLite database already contains the table '{existingTable}'. " +
                    "Migration requires a new or completely empty target database. Existing data will not be overwritten.");
            }
        }
        finally
        {
            await target.Database.CloseConnectionAsync();
        }
    }

    private static async Task<DatabaseCounts> GetCountsAsync(MusicWatcherDbContext db)
    {
        return new DatabaseCounts(
            await db.MusicProviders.LongCountAsync(),
            await db.Artists.LongCountAsync(),
            await db.Albums.LongCountAsync(),
            await db.Tracks.LongCountAsync(),
            await db.Settings.LongCountAsync(),
            await db.DownloadHistory.LongCountAsync());
    }

    private static void PrintCounts(string title, DatabaseCounts counts)
    {
        Console.WriteLine(title + ":");
        Console.WriteLine($"  musicproviders: {counts.MusicProviders}");
        Console.WriteLine($"  artists:        {counts.Artists}");
        Console.WriteLine($"  albums:         {counts.Albums}");
        Console.WriteLine($"  tracks:         {counts.Tracks}");
        Console.WriteLine($"  settings:       {counts.Settings}");
        Console.WriteLine($"  download_hist:  {counts.DownloadHistory}");
    }

    private static async Task CopyAsync<TEntity>(
        IQueryable<TEntity> source,
        DbSet<TEntity> destination,
        MusicWatcherDbContext target,
        string tableName)
        where TEntity : class
    {
        var batch = new List<TEntity>(BatchSize);
        long copied = 0;

        await foreach (TEntity entity in source.AsNoTracking().AsAsyncEnumerable())
        {
            batch.Add(entity);

            if (batch.Count >= BatchSize)
            {
                await SaveBatchAsync(destination, target, batch);
                copied += batch.Count;
                batch.Clear();
            }
        }

        if (batch.Count > 0)
        {
            await SaveBatchAsync(destination, target, batch);
            copied += batch.Count;
        }

        Console.WriteLine($"  {tableName}: {copied} rows copied");
    }

    private static async Task SaveBatchAsync<TEntity>(DbSet<TEntity> destination, MusicWatcherDbContext target, List<TEntity> batch)
        where TEntity : class
    {
        destination.AddRange(batch);
        await target.SaveChangesAsync();
        target.ChangeTracker.Clear();
    }

    private static async Task ValidateForeignKeysAsync(MusicWatcherDbContext target)
    {
        await target.Database.OpenConnectionAsync();

        try
        {
            await using var command = target.Database.GetDbConnection().CreateCommand();
            command.CommandText = "PRAGMA foreign_key_check;";
            command.Transaction = target.Database.CurrentTransaction?.GetDbTransaction();

            await using var reader = await command.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                string table = reader.GetString(0);
                string rowId = reader.IsDBNull(1) ? "NULL" : reader.GetValue(1).ToString() ?? "NULL";
                string parentTable = reader.GetString(2);

                throw new InvalidOperationException(
                    $"SQLite foreign key validation failed in table '{table}', row '{rowId}', parent table '{parentTable}'.");
            }
        }
        finally
        {
            await target.Database.CloseConnectionAsync();
        }
    }

    private sealed record DatabaseCounts(
        long MusicProviders,
        long Artists,
        long Albums,
        long Tracks,
        long Settings,
        long DownloadHistory);
}
