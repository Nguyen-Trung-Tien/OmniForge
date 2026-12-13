using System.Globalization;
using Microsoft.Data.Sqlite;
using OmniForge.Core.Common;
using OmniForge.Core.Contracts;
using OmniForge.Core.Models;

namespace OmniForge.Services.Storage.Repositories;

public sealed class SqliteUndoJournalRepository : IUndoJournalRepository
{
    private static readonly IReadOnlyDictionary<string, string> OrderByWhitelist = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["created_utc"] = "created_utc",
        ["module_id"] = "module_id",
        ["status"] = "status"
    };

    private readonly SqliteConnectionFactory _connectionFactory;

    public SqliteUndoJournalRepository(SqliteConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory ?? throw new ArgumentNullException(nameof(connectionFactory));
    }

    public async Task<Result> CreateJournalWithEntriesAsync(
        UndoJournalRecord journal,
        IReadOnlyList<UndoEntryRecord> entries,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(journal);
        ArgumentNullException.ThrowIfNull(entries);

        try
        {
            await using var connection = await _connectionFactory.CreateOpenConnectionAsync(cancellationToken).ConfigureAwait(false);
            await using var tx = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

            await using (var journalCmd = connection.CreateCommand())
            {
                journalCmd.Transaction = tx;
                journalCmd.CommandText = """
                    INSERT INTO undo_journals (id, module_id, summary, status, created_utc, rolled_back_utc)
                    VALUES (@id, @module_id, @summary, @status, @created_utc, @rolled_back_utc);
                    """;
                journalCmd.Parameters.AddWithValue("@id", journal.Id);
                journalCmd.Parameters.AddWithValue("@module_id", journal.ModuleId);
                journalCmd.Parameters.AddWithValue("@summary", journal.Summary);
                journalCmd.Parameters.AddWithValue("@status", journal.Status);
                journalCmd.Parameters.AddWithValue("@created_utc", journal.CreatedUtc.ToUniversalTime().ToString("O"));
                journalCmd.Parameters.AddWithValue("@rolled_back_utc", (object?)journal.RolledBackUtc?.ToUniversalTime().ToString("O") ?? DBNull.Value);
                await journalCmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            }

            foreach (var entry in entries)
            {
                await using var entryCmd = connection.CreateCommand();
                entryCmd.Transaction = tx;
                entryCmd.CommandText = """
                    INSERT INTO undo_entries (journal_id, seq_order, op_type, source_path, target_path, status)
                    VALUES (@journal_id, @seq_order, @op_type, @source_path, @target_path, @status);
                    """;
                entryCmd.Parameters.AddWithValue("@journal_id", journal.Id);
                entryCmd.Parameters.AddWithValue("@seq_order", entry.SeqOrder);
                entryCmd.Parameters.AddWithValue("@op_type", entry.OpType);
                entryCmd.Parameters.AddWithValue("@source_path", entry.SourcePath);
                entryCmd.Parameters.AddWithValue("@target_path", entry.TargetPath);
                entryCmd.Parameters.AddWithValue("@status", entry.Status);
                await entryCmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            }

            await tx.CommitAsync(cancellationToken).ConfigureAwait(false);
            return Result.Success();
        }
        catch (OperationCanceledException)
        {
            return Result.Failure(ErrorCodes.INTERNAL_CANCELLED);
        }
        catch (SqliteException ex)
        {
            return Result.Failure(SqliteRepositoryHelper.MapSqliteErrorCode(ex));
        }
    }

    public async Task<Result<(UndoJournalRecord Journal, IReadOnlyList<UndoEntryRecord> Entries)?>> GetJournalWithEntriesAsync(
        string journalId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(journalId))
        {
            return Result.Failure<(UndoJournalRecord, IReadOnlyList<UndoEntryRecord>)?>(ErrorCodes.VALIDATION_EMPTY_INPUT);
        }

        try
        {
            await using var connection = await _connectionFactory.CreateOpenConnectionAsync(cancellationToken).ConfigureAwait(false);

            UndoJournalRecord? journal = null;
            await using (var journalCmd = connection.CreateCommand())
            {
                journalCmd.CommandText = """
                    SELECT id, module_id, summary, status, created_utc, rolled_back_utc
                    FROM undo_journals
                    WHERE id = @id;
                    """;
                journalCmd.Parameters.AddWithValue("@id", journalId);

                await using var reader = await journalCmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
                if (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                {
                    journal = ReadJournal(reader);
                }
            }

            if (journal is null)
            {
                return Result.SuccessNullable<(UndoJournalRecord, IReadOnlyList<UndoEntryRecord>)?>(null);
            }

            var entries = new List<UndoEntryRecord>();
            await using (var entriesCmd = connection.CreateCommand())
            {
                entriesCmd.CommandText = """
                    SELECT id, journal_id, seq_order, op_type, source_path, target_path, status
                    FROM undo_entries
                    WHERE journal_id = @journal_id
                    ORDER BY seq_order ASC;
                    """;
                entriesCmd.Parameters.AddWithValue("@journal_id", journalId);

                await using var reader = await entriesCmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
                while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                {
                    entries.Add(new UndoEntryRecord(
                        reader.GetInt64(0),
                        reader.GetString(1),
                        reader.GetInt32(2),
                        reader.GetString(3),
                        reader.GetString(4),
                        reader.GetString(5),
                        reader.GetString(6)));
                }
            }

            return Result.Success<(UndoJournalRecord, IReadOnlyList<UndoEntryRecord>)?>(
                (journal, entries));
        }
        catch (OperationCanceledException)
        {
            return Result.Failure<(UndoJournalRecord, IReadOnlyList<UndoEntryRecord>)?>(ErrorCodes.INTERNAL_CANCELLED);
        }
        catch (SqliteException ex)
        {
            return Result.Failure<(UndoJournalRecord, IReadOnlyList<UndoEntryRecord>)?>(SqliteRepositoryHelper.MapSqliteErrorCode(ex));
        }
    }

    public async Task<Result> UpdateJournalAndEntriesStatusAsync(
        string journalId,
        string journalStatus,
        DateTimeOffset? rolledBackUtc,
        IReadOnlyDictionary<long, string> entryStatuses,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(journalId) || string.IsNullOrWhiteSpace(journalStatus))
        {
            return Result.Failure(ErrorCodes.VALIDATION_EMPTY_INPUT);
        }

        ArgumentNullException.ThrowIfNull(entryStatuses);

        try
        {
            await using var connection = await _connectionFactory.CreateOpenConnectionAsync(cancellationToken).ConfigureAwait(false);
            await using var tx = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

            await using (var journalCmd = connection.CreateCommand())
            {
                journalCmd.Transaction = tx;
                journalCmd.CommandText = """
                    UPDATE undo_journals
                    SET status = @status, rolled_back_utc = @rolled_back_utc
                    WHERE id = @id;
                    """;
                journalCmd.Parameters.AddWithValue("@id", journalId);
                journalCmd.Parameters.AddWithValue("@status", journalStatus);
                journalCmd.Parameters.AddWithValue("@rolled_back_utc", (object?)rolledBackUtc?.ToUniversalTime().ToString("O") ?? DBNull.Value);
                await journalCmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            }

            foreach (var (entryId, status) in entryStatuses)
            {
                await using var entryCmd = connection.CreateCommand();
                entryCmd.Transaction = tx;
                entryCmd.CommandText = """
                    UPDATE undo_entries
                    SET status = @status
                    WHERE id = @id AND journal_id = @journal_id;
                    """;
                entryCmd.Parameters.AddWithValue("@id", entryId);
                entryCmd.Parameters.AddWithValue("@journal_id", journalId);
                entryCmd.Parameters.AddWithValue("@status", status);
                await entryCmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            }

            await tx.CommitAsync(cancellationToken).ConfigureAwait(false);
            return Result.Success();
        }
        catch (OperationCanceledException)
        {
            return Result.Failure(ErrorCodes.INTERNAL_CANCELLED);
        }
        catch (SqliteException ex)
        {
            return Result.Failure(SqliteRepositoryHelper.MapSqliteErrorCode(ex));
        }
    }

    public async Task<Result<IReadOnlyList<UndoJournalRecord>>> ListRecentAsync(
        string? moduleId = null,
        int limit = 50,
        string orderBy = "created_utc",
        bool descending = true,
        CancellationToken cancellationToken = default)
    {
        var safeColumn = SqliteRepositoryHelper.ResolveOrderByColumn(orderBy, OrderByWhitelist);
        if (safeColumn is null)
        {
            return Result.Failure<IReadOnlyList<UndoJournalRecord>>(ErrorCodes.VALIDATION_EMPTY_INPUT, new Dictionary<string, string> { ["orderBy"] = orderBy });
        }

        int boundedLimit = Math.Clamp(limit, 1, 500);
        string direction = descending ? "DESC" : "ASC";

        try
        {
            await using var connection = await _connectionFactory.CreateOpenConnectionAsync(cancellationToken).ConfigureAwait(false);
            await using var cmd = connection.CreateCommand();
            cmd.CommandText = string.IsNullOrWhiteSpace(moduleId)
                ? $"SELECT id, module_id, summary, status, created_utc, rolled_back_utc FROM undo_journals ORDER BY {safeColumn} {direction} LIMIT @limit;"
                : $"SELECT id, module_id, summary, status, created_utc, rolled_back_utc FROM undo_journals WHERE module_id = @module_id ORDER BY {safeColumn} {direction} LIMIT @limit;";

            if (!string.IsNullOrWhiteSpace(moduleId))
            {
                cmd.Parameters.AddWithValue("@module_id", moduleId);
            }
            cmd.Parameters.AddWithValue("@limit", boundedLimit);

            var list = new List<UndoJournalRecord>();
            await using var reader = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                list.Add(ReadJournal(reader));
            }

            return Result.Success<IReadOnlyList<UndoJournalRecord>>(list);
        }
        catch (OperationCanceledException)
        {
            return Result.Failure<IReadOnlyList<UndoJournalRecord>>(ErrorCodes.INTERNAL_CANCELLED);
        }
        catch (SqliteException ex)
        {
            return Result.Failure<IReadOnlyList<UndoJournalRecord>>(SqliteRepositoryHelper.MapSqliteErrorCode(ex));
        }
    }

    private static UndoJournalRecord ReadJournal(SqliteDataReader reader)
    {
        var created = DateTimeOffset.Parse(reader.GetString(4), CultureInfo.InvariantCulture);
        DateTimeOffset? rolledBack = reader.IsDBNull(5)
            ? null
            : DateTimeOffset.Parse(reader.GetString(5), CultureInfo.InvariantCulture);

        return new UndoJournalRecord(
            reader.GetString(0),
            reader.GetString(1),
            reader.GetString(2),
            reader.GetString(3),
            created,
            rolledBack);
    }
}
