using System.Globalization;
using Microsoft.Data.Sqlite;
using OmniForge.Core.Common;
using OmniForge.Core.Contracts;
using OmniForge.Core.Models;

namespace OmniForge.Services.Storage.Repositories;

public sealed class SqliteTaskHistoryRepository : ITaskHistoryRepository
{
    private static readonly IReadOnlyDictionary<string, string> OrderByWhitelist = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["created_utc"] = "created_utc",
        ["duration_ms"] = "duration_ms",
        ["items_processed"] = "items_processed",
        ["module_id"] = "module_id"
    };

    private readonly SqliteConnectionFactory _connectionFactory;

    public SqliteTaskHistoryRepository(SqliteConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory ?? throw new ArgumentNullException(nameof(connectionFactory));
    }

    public async Task<Result> RecordAsync(TaskHistoryRecord record, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(record);

        try
        {
            await using var connection = await _connectionFactory.CreateOpenConnectionAsync(cancellationToken).ConfigureAwait(false);
            await using var cmd = connection.CreateCommand();
            cmd.CommandText = """
                INSERT INTO task_history (id, module_id, correlation_id, status, items_processed, duration_ms, error_code, created_utc)
                VALUES (@id, @module_id, @correlation_id, @status, @items_processed, @duration_ms, @error_code, @created_utc);
                """;
            cmd.Parameters.AddWithValue("@id", record.Id);
            cmd.Parameters.AddWithValue("@module_id", record.ModuleId);
            cmd.Parameters.AddWithValue("@correlation_id", record.CorrelationId);
            cmd.Parameters.AddWithValue("@status", record.Status);
            cmd.Parameters.AddWithValue("@items_processed", record.ItemsProcessed);
            cmd.Parameters.AddWithValue("@duration_ms", record.DurationMs);
            cmd.Parameters.AddWithValue("@error_code", (object?)record.ErrorCode ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@created_utc", record.CreatedUtc.ToUniversalTime().ToString("O"));

            await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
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

    public async Task<Result<IReadOnlyList<TaskHistoryRecord>>> QueryAsync(
        string? moduleId = null,
        int limit = 100,
        string orderBy = "created_utc",
        bool descending = true,
        CancellationToken cancellationToken = default)
    {
        var safeColumn = SqliteRepositoryHelper.ResolveOrderByColumn(orderBy, OrderByWhitelist);
        if (safeColumn is null)
        {
            return Result.Failure<IReadOnlyList<TaskHistoryRecord>>(ErrorCodes.VALIDATION_EMPTY_INPUT, new Dictionary<string, string> { ["orderBy"] = orderBy });
        }

        int boundedLimit = Math.Clamp(limit, 1, 500);
        string direction = descending ? "DESC" : "ASC";

        try
        {
            await using var connection = await _connectionFactory.CreateOpenConnectionAsync(cancellationToken).ConfigureAwait(false);
            await using var cmd = connection.CreateCommand();
            cmd.CommandText = string.IsNullOrWhiteSpace(moduleId)
                ? $"SELECT id, module_id, correlation_id, status, items_processed, duration_ms, error_code, created_utc FROM task_history ORDER BY {safeColumn} {direction} LIMIT @limit;"
                : $"SELECT id, module_id, correlation_id, status, items_processed, duration_ms, error_code, created_utc FROM task_history WHERE module_id = @module_id ORDER BY {safeColumn} {direction} LIMIT @limit;";

            if (!string.IsNullOrWhiteSpace(moduleId))
            {
                cmd.Parameters.AddWithValue("@module_id", moduleId);
            }
            cmd.Parameters.AddWithValue("@limit", boundedLimit);

            var list = new List<TaskHistoryRecord>();
            await using var reader = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                list.Add(new TaskHistoryRecord(
                    reader.GetString(0),
                    reader.GetString(1),
                    reader.GetString(2),
                    reader.GetString(3),
                    reader.GetInt32(4),
                    reader.GetInt64(5),
                    reader.IsDBNull(6) ? null : reader.GetString(6),
                    DateTimeOffset.Parse(reader.GetString(7), CultureInfo.InvariantCulture)));
            }

            return Result.Success<IReadOnlyList<TaskHistoryRecord>>(list);
        }
        catch (OperationCanceledException)
        {
            return Result.Failure<IReadOnlyList<TaskHistoryRecord>>(ErrorCodes.INTERNAL_CANCELLED);
        }
        catch (SqliteException ex)
        {
            return Result.Failure<IReadOnlyList<TaskHistoryRecord>>(SqliteRepositoryHelper.MapSqliteErrorCode(ex));
        }
    }
}
