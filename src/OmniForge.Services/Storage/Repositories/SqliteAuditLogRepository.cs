using System.Globalization;
using Microsoft.Data.Sqlite;
using OmniForge.Core.Common;
using OmniForge.Core.Contracts;
using OmniForge.Core.Models;

namespace OmniForge.Services.Storage.Repositories;

/// <summary>
/// Append-only SQLite repository for <c>audit_logs</c>.
/// </summary>
public sealed class SqliteAuditLogRepository : IAuditLogRepository
{
    private static readonly IReadOnlyDictionary<string, string> OrderByWhitelist = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["created_utc"] = "created_utc",
        ["id"] = "id",
        ["module_id"] = "module_id"
    };

    private readonly SqliteConnectionFactory _connectionFactory;

    public SqliteAuditLogRepository(SqliteConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory ?? throw new ArgumentNullException(nameof(connectionFactory));
    }

    public async Task<Result> AppendAsync(AuditLogRecord record, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(record);

        try
        {
            await using var connection = await _connectionFactory.CreateOpenConnectionAsync(cancellationToken).ConfigureAwait(false);
            await using var cmd = connection.CreateCommand();
            cmd.CommandText = """
                INSERT INTO audit_logs (correlation_id, module_id, action, detail_json, created_utc)
                VALUES (@correlation_id, @module_id, @action, @detail_json, @created_utc);
                """;
            cmd.Parameters.AddWithValue("@correlation_id", record.CorrelationId);
            cmd.Parameters.AddWithValue("@module_id", record.ModuleId);
            cmd.Parameters.AddWithValue("@action", record.Action);
            cmd.Parameters.AddWithValue("@detail_json", record.DetailJson);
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

    public async Task<Result<IReadOnlyList<AuditLogRecord>>> QueryAsync(
        string? correlationId = null,
        int limit = 100,
        string orderBy = "created_utc",
        bool descending = true,
        CancellationToken cancellationToken = default)
    {
        var safeColumn = SqliteRepositoryHelper.ResolveOrderByColumn(orderBy, OrderByWhitelist);
        if (safeColumn is null)
        {
            return Result.Failure<IReadOnlyList<AuditLogRecord>>(ErrorCodes.VALIDATION_EMPTY_INPUT, new Dictionary<string, string> { ["orderBy"] = orderBy });
        }

        int boundedLimit = Math.Clamp(limit, 1, 500);
        string direction = descending ? "DESC" : "ASC";

        try
        {
            await using var connection = await _connectionFactory.CreateOpenConnectionAsync(cancellationToken).ConfigureAwait(false);
            await using var cmd = connection.CreateCommand();
            cmd.CommandText = string.IsNullOrWhiteSpace(correlationId)
                ? $"SELECT id, correlation_id, module_id, action, detail_json, created_utc FROM audit_logs ORDER BY {safeColumn} {direction} LIMIT @limit;"
                : $"SELECT id, correlation_id, module_id, action, detail_json, created_utc FROM audit_logs WHERE correlation_id = @correlation_id ORDER BY {safeColumn} {direction} LIMIT @limit;";

            if (!string.IsNullOrWhiteSpace(correlationId))
            {
                cmd.Parameters.AddWithValue("@correlation_id", correlationId);
            }
            cmd.Parameters.AddWithValue("@limit", boundedLimit);

            var list = new List<AuditLogRecord>();
            await using var reader = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                list.Add(new AuditLogRecord(
                    reader.GetInt64(0),
                    reader.GetString(1),
                    reader.GetString(2),
                    reader.GetString(3),
                    reader.GetString(4),
                    DateTimeOffset.Parse(reader.GetString(5), CultureInfo.InvariantCulture)));
            }

            return Result.Success<IReadOnlyList<AuditLogRecord>>(list);
        }
        catch (OperationCanceledException)
        {
            return Result.Failure<IReadOnlyList<AuditLogRecord>>(ErrorCodes.INTERNAL_CANCELLED);
        }
        catch (SqliteException ex)
        {
            return Result.Failure<IReadOnlyList<AuditLogRecord>>(SqliteRepositoryHelper.MapSqliteErrorCode(ex));
        }
    }
}
