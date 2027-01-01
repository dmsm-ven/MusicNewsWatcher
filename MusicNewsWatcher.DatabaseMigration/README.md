# MusicNewsWatcher.DatabaseMigration

One-time utility for copying the existing PostgreSQL database to a local SQLite database.

The utility is intentionally separate from application startup. It never runs automatically when the Desktop application starts.

## Source connection

Set the PostgreSQL connection string in User Secrets (run from the repository root):

```powershell
dotnet user-secrets set "ConnectionStrings:SourcePostgreSql" "Host=localhost;Port=5432;Database=musicnewswatcher;Username=YOUR_USER;Password=YOUR_PASSWORD" --project .\MusicNewsWatcher.DatabaseMigration
```

Use the actual host, port, database name, and credentials for the existing PostgreSQL instance.

The destination defaults to:

`%LOCALAPPDATA%\MusicNewsWatcher\Database\musicnewswatcher.db`

The destination can be overridden with the `ConnectionStrings:TargetSqlite` User Secret or the `ConnectionStrings__TargetSqlite` environment variable.

## Run

First run a preview. It only reads PostgreSQL and prints the row counts:

```powershell
dotnet run --project .\MusicNewsWatcher.DatabaseMigration
```

To perform the copy, explicitly pass `--execute`:

```powershell
dotnet run --project .\MusicNewsWatcher.DatabaseMigration -- --execute
```

## Safety and validation

- The utility only reads from PostgreSQL; it does not issue INSERT, UPDATE, or DELETE commands against the source database.
- The utility requires a new or completely empty SQLite target database. It refuses to overwrite an existing target schema.
- Data is copied in batches of 500 rows in foreign-key order.
- A PostgreSQL repeatable-read transaction provides a consistent source snapshot.
- All six tables are copied with their original primary keys and values.
- The SQLite copy is transactional. Any failure rolls it back.
- Before commit, row counts are compared and SQLite foreign keys are checked.
- The migration is manual and must be run only once for a given target database.
