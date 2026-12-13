namespace OmniForge.Core.Contracts;

/// <summary>
/// Manages local SQLite WAL initialization, append-only migrations, idempotent seeding,
/// and clean WAL checkpoint/shutdown for auto-update handoff.
/// </summary>
public interface IStorageLifecycleService
{
    /// <summary>
    /// Runs pending database migrations (with automatic pre-migration backup) and idempotent seeders.
    /// </summary>
    Task InitializeAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Flushes WAL pages (<c>PRAGMA wal_checkpoint(TRUNCATE)</c>) and closes pooled connections
    /// so external installers or backups can access the database file without lock contention.
    /// </summary>
    Task CheckpointAndCloseAsync(CancellationToken cancellationToken = default);
}
