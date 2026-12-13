using Microsoft.Data.Sqlite;
using OmniForge.Services.Storage;

namespace OmniForge.Tests.Services;

public sealed class SqliteStorageTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _dbPath;
    private readonly string _backupDir;

    public SqliteStorageTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"OmniForge_SqliteTests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
        _dbPath = Path.Combine(_tempDir, "omniforge.db");
        _backupDir = Path.Combine(_tempDir, "Backups");
    }

    [Fact]
    public async Task ConnectionFactory_ShouldEnableWalForeignKeysAndBusyTimeout()
    {
        var factory = new SqliteConnectionFactory(_dbPath, _backupDir);

        await using (var conn = await factory.CreateOpenConnectionAsync())
        {
            var journalMode = await ExecuteScalarAsync<string>(conn, "PRAGMA journal_mode;");
            var foreignKeys = await ExecuteScalarAsync<long>(conn, "PRAGMA foreign_keys;");
            var busyTimeout = await ExecuteScalarAsync<long>(conn, "PRAGMA busy_timeout;");

            Assert.Equal("wal", journalMode, ignoreCase: true);
            Assert.Equal(1L, foreignKeys);
            Assert.Equal(5000L, busyTimeout);
        }

        await factory.CheckpointAndCloseAsync();
    }

    [Fact]
    public async Task MigrationAndSeeder_RunTwiceConsecutively_ShouldBeIdempotentWithNoDuplicates()
    {
        var factory = new SqliteConnectionFactory(_dbPath, _backupDir);
        var runner = new SqliteMigrationRunner(factory);
        var seeder = new DatabaseSeeder(factory);
        var lifecycle = new SqliteStorageLifecycleService(factory, runner, seeder);

        // First run
        await lifecycle.InitializeAsync();
        // Second consecutive run
        await lifecycle.InitializeAsync();

        await using (var conn = await factory.CreateOpenConnectionAsync())
        {
            var migrationCount = await ExecuteScalarAsync<long>(conn, "SELECT COUNT(*) FROM schema_migrations WHERE version = 1;");
            Assert.Equal(1L, migrationCount);

            var presetCount = await ExecuteScalarAsync<long>(conn, "SELECT COUNT(*) FROM tool_presets;");
            Assert.Equal(4L, presetCount);

            var tableCount = await ExecuteScalarAsync<long>(conn,
                "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name IN ('undo_journals','undo_entries','tool_presets','task_history','audit_logs','schema_migrations');");
            Assert.Equal(6L, tableCount);
        }

        await lifecycle.CheckpointAndCloseAsync();

        // Verify PRAGMA wal_checkpoint(TRUNCATE) truncated the WAL file cleanly
        var walPath = _dbPath + "-wal";
        if (File.Exists(walPath))
        {
            Assert.Equal(0L, new FileInfo(walPath).Length);
        }
    }

    [Fact]
    public async Task MigrationRunner_WhenNewMigrationAdded_ShouldCreatePreMigrationBackup()
    {
        var migrationsDir = Path.Combine(_tempDir, "migrations");
        Directory.CreateDirectory(migrationsDir);

        var sourceMigration = Path.Combine(AppContext.BaseDirectory, "database", "migrations", "0001_initial_schema.sql");
        Assert.True(File.Exists(sourceMigration), $"Expected migration file at {sourceMigration}");
        File.Copy(sourceMigration, Path.Combine(migrationsDir, "0001_initial_schema.sql"));

        var factory = new SqliteConnectionFactory(_dbPath, _backupDir);
        var runner = new SqliteMigrationRunner(factory, migrationsDirectory: migrationsDir);

        var firstApplied = await runner.RunMigrationsAsync();
        Assert.Equal(1, firstApplied);

        // Add a second migration to trigger pre-migration backup on existing DB
        await File.WriteAllTextAsync(
            Path.Combine(migrationsDir, "0002_test_marker.sql"),
            "CREATE TABLE IF NOT EXISTS test_marker (id INTEGER PRIMARY KEY);");

        var secondApplied = await runner.RunMigrationsAsync();
        Assert.Equal(1, secondApplied);

        Assert.True(Directory.Exists(_backupDir));
        var backups = Directory.GetFiles(_backupDir, "omniforge.v1.*.db");
        Assert.Single(backups);

        await factory.CheckpointAndCloseAsync();
    }

    private static async Task<T?> ExecuteScalarAsync<T>(SqliteConnection conn, string sql)
    {
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        var result = await cmd.ExecuteScalarAsync();
        if (result is null || result is DBNull)
        {
            return default;
        }
        return (T)Convert.ChangeType(result, typeof(T), System.Globalization.CultureInfo.InvariantCulture);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_tempDir))
        {
            try
            {
                Directory.Delete(_tempDir, recursive: true);
            }
            catch (IOException)
            {
                // Ignore SQLite handle release timing in temp cleanup
            }
        }
    }
}
