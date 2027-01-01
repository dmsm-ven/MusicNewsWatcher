# MusicNewsWatcher.DatabaseMigration

One-time utility for copying the existing PostgreSQL database to a local SQLite database.

The utility is intentionally separate from application startup. It will never run automatically when the Desktop application starts.

## Configuration

Connection strings will be supplied through User Secrets or environment variables:

- `ConnectionStrings:SourcePostgreSql`
- `ConnectionStrings:TargetSqlite`

The migration will preserve primary keys, foreign keys, timestamps, and all six application tables.
