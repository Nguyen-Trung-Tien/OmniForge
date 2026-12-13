using Microsoft.Data.Sqlite;
using OmniForge.Core.Common;
using OmniForge.Core.Models;
using OmniForge.Services.Storage;
using OmniForge.Services.Storage.Repositories;

namespace OmniForge.Tests.Services;

public sealed class SqliteRepositoryTests : IDisposable
{
    private readonly string _tempDir;
    private readonly SqliteConnectionFactory _factory;

    public SqliteRepositoryTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "OmniForge_RepoTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
        var dbPath = Path.Combine(_tempDir, "test_repos.db");
        _factory = new SqliteConnectionFactory(dbPath, Path.Combine(_tempDir, "Backups"));
    }

    private async Task InitializeDatabaseAsync()
    {
        var migrationsDir = Path.Combine(AppContext.BaseDirectory, "database", "migrations");
        var runner = new SqliteMigrationRunner(_factory, migrationsDirectory: migrationsDir);
        await runner.RunMigrationsAsync();
    }

    [Fact]
    public async Task UndoJournalRepository_ErrorMidTransaction_ShouldRollbackEntireJournal()
    {
        await InitializeDatabaseAsync();
        var repo = new SqliteUndoJournalRepository(_factory);

        var journal = new UndoJournalRecord(
            Id: "journal-rollback-1",
            ModuleId: "BatchRename",
            Summary: "Test rollback",
            Status: "Committed",
            CreatedUtc: DateTimeOffset.UtcNow);

        // Second entry violates CHECK (op_type IN ('Rename', 'CreateDir'))
        var entries = new List<UndoEntryRecord>
        {
            new(0, journal.Id, 1, "Rename", @"C:\a.txt", @"C:\b.txt", "Applied"),
            new(0, journal.Id, 2, "INVALID_OP_TYPE", @"C:\c.txt", @"C:\d.txt", "Applied")
        };

        var result = await repo.CreateJournalWithEntriesAsync(journal, entries);
        Assert.True(result.IsFailure);

        // Verify transaction rolled back so journal header does NOT exist
        var lookup = await repo.GetJournalWithEntriesAsync(journal.Id);
        Assert.True(lookup.IsSuccess);
        Assert.Null(lookup.Value);
    }

    [Fact]
    public async Task ToolPresetRepository_OptimisticLocking_ShouldDetectStaleVersionConflict()
    {
        await InitializeDatabaseAsync();
        var repo = new SqliteToolPresetRepository(_factory);

        var created = await repo.CreateAsync(new ToolPresetRecord(
            Id: "preset-1",
            ModuleId: "BatchRename",
            Name: "Default",
            PayloadJson: "{}",
            IsPinned: false,
            UpdatedUtc: DateTimeOffset.UtcNow));

        Assert.True(created.IsSuccess);
        Assert.Equal(1, created.Value.Version);

        // First update succeeds and increments version to 2
        var update1 = await repo.UpdateWithOptimisticLockAsync(created.Value with { Name = "Updated v2" });
        Assert.True(update1.IsSuccess);
        Assert.Equal(2, update1.Value.Version);

        // Stale update using version 1 must fail with VALIDATION_COLLISION
        var staleUpdate = await repo.UpdateWithOptimisticLockAsync(created.Value with { Name = "Stale Write" });
        Assert.True(staleUpdate.IsFailure);
        Assert.Equal(ErrorCodes.VALIDATION_COLLISION, staleUpdate.Error.Code);
    }

    [Fact]
    public async Task Repositories_InvalidOrderByColumn_ShouldRejectPotentialSqlInjection()
    {
        await InitializeDatabaseAsync();
        var presetRepo = new SqliteToolPresetRepository(_factory);

        var result = await presetRepo.ListByModuleAsync("BatchRename", orderBy: "updated_utc; DROP TABLE tool_presets;--");
        Assert.True(result.IsFailure);
        Assert.Equal(ErrorCodes.VALIDATION_EMPTY_INPUT, result.Error.Code);
    }

    [Fact]
    public async Task AuditLogRepository_AppendAndQuery_ShouldPersistImmutableRecords()
    {
        await InitializeDatabaseAsync();
        var auditRepo = new SqliteAuditLogRepository(_factory);

        var append = await auditRepo.AppendAsync(new AuditLogRecord(
            Id: 0,
            CorrelationId: "corr-audit-1",
            ModuleId: "BatchRename",
            Action: "Execute",
            DetailJson: "{\"count\":5}",
            CreatedUtc: DateTimeOffset.UtcNow));

        Assert.True(append.IsSuccess);

        var queried = await auditRepo.QueryAsync(correlationId: "corr-audit-1");
        Assert.True(queried.IsSuccess);
        Assert.Single(queried.Value);
        Assert.Equal("Execute", queried.Value[0].Action);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try
        {
            if (Directory.Exists(_tempDir))
            {
                Directory.Delete(_tempDir, recursive: true);
            }
        }
        catch
        {
            // Ignore temp cleanup
        }
    }
}
