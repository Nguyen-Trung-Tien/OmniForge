using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace OmniForge.Services.Storage;

/// <summary>
/// Append-only SQLite migration runner with SHA-256 checksum tracking and pre-migration backups.
/// </summary>
public sealed class SqliteMigrationRunner
{
    private const int RetainedBackupCount = 5;

    private readonly SqliteConnectionFactory _connectionFactory;
    private readonly string _migrationsDirectory;
    private readonly ILogger<SqliteMigrationRunner> _logger;

    public SqliteMigrationRunner(
        SqliteConnectionFactory connectionFactory,
        ILogger<SqliteMigrationRunner>? logger = null,
        string? migrationsDirectory = null)
    {
        _connectionFactory = connectionFactory ?? throw new ArgumentNullException(nameof(connectionFactory));
        _logger = logger ?? NullLogger<SqliteMigrationRunner>.Instance;
        _migrationsDirectory = string.IsNullOrWhiteSpace(migrationsDirectory)
            ? ResolveDefaultMigrationsDirectory()
            : migrationsDirectory;
    }

    public async Task<int> RunMigrationsAsync(CancellationToken cancellationToken = default)
    {
        if (!Directory.Exists(_migrationsDirectory))
        {
            throw new DirectoryNotFoundException($"SQLite migrations directory not found: '{_migrationsDirectory}'.");
        }

        var migrationFiles = Directory.EnumerateFiles(_migrationsDirectory, "*.sql")
            .Select(path => new
            {
                Path = path,
                Version = ParseVersionPrefix(Path.GetFileName(path))
            })
            .Where(x => x.Version > 0)
            .OrderBy(x => x.Version)
            .ToList();

        if (migrationFiles.Count == 0)
        {
            return 0;
        }

        var dbExistedBefore = File.Exists(_connectionFactory.DatabasePath)
            && new FileInfo(_connectionFactory.DatabasePath).Length > 0;

        int currentVersion;
        HashSet<int> appliedVersions;

        await using (var connection = await _connectionFactory.CreateOpenConnectionAsync(cancellationToken).ConfigureAwait(false))
        {
            await EnsureMigrationsTableAsync(connection, cancellationToken).ConfigureAwait(false);
            appliedVersions = await GetAppliedVersionsAsync(connection, cancellationToken).ConfigureAwait(false);
            currentVersion = appliedVersions.Count > 0 ? appliedVersions.Max() : 0;
        }

        var pending = migrationFiles.Where(m => !appliedVersions.Contains(m.Version)).ToList();
        if (pending.Count == 0)
        {
            return 0;
        }

        // Pre-migration auto-backup whenever an existing database is about to be migrated
        if (dbExistedBefore)
        {
            await CreatePreMigrationBackupAsync(currentVersion, cancellationToken).ConfigureAwait(false);
        }

        var appliedCount = 0;
        await using (var connection = await _connectionFactory.CreateOpenConnectionAsync(cancellationToken).ConfigureAwait(false))
        {
            foreach (var migration in pending)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var sql = await File.ReadAllTextAsync(migration.Path, cancellationToken).ConfigureAwait(false);
                var checksum = ComputeSha256Hex(sql);

                await using var tx = connection.BeginTransaction(System.Data.IsolationLevel.Serializable);
                try
                {
                    await using (var execCmd = connection.CreateCommand())
                    {
                        execCmd.Transaction = tx;
                        execCmd.CommandText = sql;
                        await execCmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
                    }

                    await using (var recordCmd = connection.CreateCommand())
                    {
                        recordCmd.Transaction = tx;
                        recordCmd.CommandText = """
                            INSERT INTO schema_migrations (version, checksum, applied_utc)
                            VALUES ($version, $checksum, $appliedUtc);
                            """;
                        recordCmd.Parameters.AddWithValue("$version", migration.Version);
                        recordCmd.Parameters.AddWithValue("$checksum", checksum);
                        recordCmd.Parameters.AddWithValue("$appliedUtc", DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture));
                        await recordCmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
                    }

                    await tx.CommitAsync(cancellationToken).ConfigureAwait(false);
                    appliedCount++;
                    _logger.LogInformation("Applied SQLite migration {Version:D4} ({FileName}).", migration.Version, Path.GetFileName(migration.Path));
                }
                catch
                {
                    await tx.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
                    throw;
                }
            }
        }

        return appliedCount;
    }

    private async Task CreatePreMigrationBackupAsync(int currentVersion, CancellationToken cancellationToken)
    {
        await _connectionFactory.CheckpointAndCloseAsync(cancellationToken).ConfigureAwait(false);

        if (!Directory.Exists(_connectionFactory.BackupDirectory))
        {
            Directory.CreateDirectory(_connectionFactory.BackupDirectory);
        }

        var timestamp = DateTime.UtcNow.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);
        var backupFileName = $"omniforge.v{currentVersion}.{timestamp}.db";
        var backupPath = Path.Combine(_connectionFactory.BackupDirectory, backupFileName);

        File.Copy(_connectionFactory.DatabasePath, backupPath, overwrite: true);
        _logger.LogInformation("Created pre-migration SQLite backup at {BackupPath}.", backupPath);

        // Retain only the latest N backups
        var oldBackups = Directory.EnumerateFiles(_connectionFactory.BackupDirectory, "omniforge.v*.db")
            .OrderByDescending(File.GetCreationTimeUtc)
            .Skip(RetainedBackupCount)
            .ToList();

        foreach (var old in oldBackups)
        {
            try
            {
                File.Delete(old);
            }
            catch (IOException)
            {
                // Ignore transient file lock
            }
        }
    }

    private static async Task EnsureMigrationsTableAsync(SqliteConnection connection, CancellationToken cancellationToken)
    {
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS schema_migrations (
                version INTEGER PRIMARY KEY,
                checksum TEXT NOT NULL,
                applied_utc TEXT NOT NULL
            );
            """;
        await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task<HashSet<int>> GetAppliedVersionsAsync(SqliteConnection connection, CancellationToken cancellationToken)
    {
        var versions = new HashSet<int>();
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT version FROM schema_migrations;";
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            versions.Add(reader.GetInt32(0));
        }
        return versions;
    }

    private static int ParseVersionPrefix(string fileName)
    {
        var underscoreIndex = fileName.IndexOf('_');
        var prefix = underscoreIndex > 0 ? fileName[..underscoreIndex] : Path.GetFileNameWithoutExtension(fileName);
        return int.TryParse(prefix, NumberStyles.Integer, CultureInfo.InvariantCulture, out var version) ? version : 0;
    }

    private static string ComputeSha256Hex(string content)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(content));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private static string ResolveDefaultMigrationsDirectory()
    {
        var baseDirCandidate = Path.Combine(AppContext.BaseDirectory, "database", "migrations");
        if (Directory.Exists(baseDirCandidate))
        {
            return baseDirCandidate;
        }

        // Walk up from BaseDirectory when running from bin/ during development
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "database", "migrations");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }
            dir = dir.Parent;
        }

        return baseDirCandidate;
    }
}
