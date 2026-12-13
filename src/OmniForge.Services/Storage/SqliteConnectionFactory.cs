using Microsoft.Data.Sqlite;
using SQLitePCL;

namespace OmniForge.Services.Storage;

/// <summary>
/// Creates and configures <see cref="SqliteConnection"/> instances with mandatory WAL,
/// foreign keys, and busy-timeout pragmas.
/// </summary>
public sealed class SqliteConnectionFactory
{
    private static int _batteriesInitialized;

    public string DatabasePath { get; }
    public string BackupDirectory { get; }

    public SqliteConnectionFactory()
        : this(GetDefaultDatabasePath())
    {
    }

    public SqliteConnectionFactory(string databasePath, string? backupDirectory = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        DatabasePath = databasePath;

        var dbDir = Path.GetDirectoryName(databasePath)
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OmniForge", "Data");
        BackupDirectory = string.IsNullOrWhiteSpace(backupDirectory)
            ? Path.Combine(dbDir, "Backups")
            : backupDirectory;

        EnsureBatteriesInitialized();
    }

    public static string GetDefaultDatabasePath()
    {
        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "OmniForge",
            "Data",
            "omniforge.db");
    }

    public async Task<SqliteConnection> CreateOpenConnectionAsync(CancellationToken cancellationToken = default)
    {
        var directory = Path.GetDirectoryName(DatabasePath);
        if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = DatabasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared,
            Pooling = true
        };

        var connection = new SqliteConnection(builder.ToString());
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            PRAGMA journal_mode = WAL;
            PRAGMA synchronous = NORMAL;
            PRAGMA foreign_keys = ON;
            PRAGMA busy_timeout = 5000;
            PRAGMA temp_store = MEMORY;
            """;
        await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);

        return connection;
    }

    public async Task CheckpointAndCloseAsync(CancellationToken cancellationToken = default)
    {
        if (File.Exists(DatabasePath))
        {
            await using var connection = await CreateOpenConnectionAsync(cancellationToken).ConfigureAwait(false);
            await using var cmd = connection.CreateCommand();
            cmd.CommandText = "PRAGMA wal_checkpoint(TRUNCATE);";
            await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }

        SqliteConnection.ClearAllPools();
    }

    private static void EnsureBatteriesInitialized()
    {
        if (Interlocked.Exchange(ref _batteriesInitialized, 1) == 0)
        {
            Batteries_V2.Init();
        }
    }
}
