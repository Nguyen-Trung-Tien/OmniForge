using OmniForge.Core.Contracts;

namespace OmniForge.Services.Storage;

/// <summary>
/// Coordinates SQLite WAL migration, idempotent seeding, and clean WAL checkpoint/shutdown.
/// </summary>
public sealed class SqliteStorageLifecycleService : IStorageLifecycleService
{
    private readonly SqliteConnectionFactory _connectionFactory;
    private readonly SqliteMigrationRunner _migrationRunner;
    private readonly DatabaseSeeder _seeder;

    public SqliteStorageLifecycleService(
        SqliteConnectionFactory connectionFactory,
        SqliteMigrationRunner migrationRunner,
        DatabaseSeeder seeder)
    {
        _connectionFactory = connectionFactory ?? throw new ArgumentNullException(nameof(connectionFactory));
        _migrationRunner = migrationRunner ?? throw new ArgumentNullException(nameof(migrationRunner));
        _seeder = seeder ?? throw new ArgumentNullException(nameof(seeder));
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await _migrationRunner.RunMigrationsAsync(cancellationToken).ConfigureAwait(false);
        await _seeder.SeedAsync(cancellationToken).ConfigureAwait(false);
    }

    public Task CheckpointAndCloseAsync(CancellationToken cancellationToken = default)
    {
        return _connectionFactory.CheckpointAndCloseAsync(cancellationToken);
    }
}
