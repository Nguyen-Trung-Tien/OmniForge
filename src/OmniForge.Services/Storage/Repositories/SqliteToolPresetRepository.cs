using System.Globalization;
using Microsoft.Data.Sqlite;
using OmniForge.Core.Common;
using OmniForge.Core.Contracts;
using OmniForge.Core.Models;

namespace OmniForge.Services.Storage.Repositories;

public sealed class SqliteToolPresetRepository : IToolPresetRepository
{
    private static readonly IReadOnlyDictionary<string, string> OrderByWhitelist = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["updated_utc"] = "updated_utc",
        ["name"] = "name",
        ["is_pinned"] = "is_pinned",
        ["version"] = "version"
    };

    private readonly SqliteConnectionFactory _connectionFactory;

    public SqliteToolPresetRepository(SqliteConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory ?? throw new ArgumentNullException(nameof(connectionFactory));
    }

    public async Task<Result<ToolPresetRecord>> CreateAsync(ToolPresetRecord preset, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(preset);
        if (string.IsNullOrWhiteSpace(preset.Id) || string.IsNullOrWhiteSpace(preset.Name))
        {
            return Result.Failure<ToolPresetRecord>(ErrorCodes.VALIDATION_EMPTY_INPUT);
        }

        try
        {
            var normalized = preset with { Version = 1, UpdatedUtc = preset.UpdatedUtc.ToUniversalTime() };
            await using var connection = await _connectionFactory.CreateOpenConnectionAsync(cancellationToken).ConfigureAwait(false);
            await using var cmd = connection.CreateCommand();
            cmd.CommandText = """
                INSERT INTO tool_presets (id, module_id, name, payload_json, is_pinned, updated_utc, version)
                VALUES (@id, @module_id, @name, @payload_json, @is_pinned, @updated_utc, @version);
                """;
            cmd.Parameters.AddWithValue("@id", normalized.Id);
            cmd.Parameters.AddWithValue("@module_id", normalized.ModuleId);
            cmd.Parameters.AddWithValue("@name", normalized.Name);
            cmd.Parameters.AddWithValue("@payload_json", normalized.PayloadJson);
            cmd.Parameters.AddWithValue("@is_pinned", normalized.IsPinned ? 1 : 0);
            cmd.Parameters.AddWithValue("@updated_utc", normalized.UpdatedUtc.ToString("O"));
            cmd.Parameters.AddWithValue("@version", normalized.Version);

            await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            return Result.Success(normalized);
        }
        catch (OperationCanceledException)
        {
            return Result.Failure<ToolPresetRecord>(ErrorCodes.INTERNAL_CANCELLED);
        }
        catch (SqliteException ex)
        {
            return Result.Failure<ToolPresetRecord>(SqliteRepositoryHelper.MapSqliteErrorCode(ex));
        }
    }

    public async Task<Result<ToolPresetRecord>> UpdateWithOptimisticLockAsync(ToolPresetRecord preset, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(preset);
        if (string.IsNullOrWhiteSpace(preset.Id) || string.IsNullOrWhiteSpace(preset.Name))
        {
            return Result.Failure<ToolPresetRecord>(ErrorCodes.VALIDATION_EMPTY_INPUT);
        }

        try
        {
            var nextVersion = preset.Version + 1;
            var updatedUtc = DateTimeOffset.UtcNow;

            await using var connection = await _connectionFactory.CreateOpenConnectionAsync(cancellationToken).ConfigureAwait(false);
            await using var cmd = connection.CreateCommand();
            cmd.CommandText = """
                UPDATE tool_presets
                SET name = @name,
                    payload_json = @payload_json,
                    is_pinned = @is_pinned,
                    updated_utc = @updated_utc,
                    version = @next_version
                WHERE id = @id AND version = @expected_version;
                """;
            cmd.Parameters.AddWithValue("@id", preset.Id);
            cmd.Parameters.AddWithValue("@name", preset.Name);
            cmd.Parameters.AddWithValue("@payload_json", preset.PayloadJson);
            cmd.Parameters.AddWithValue("@is_pinned", preset.IsPinned ? 1 : 0);
            cmd.Parameters.AddWithValue("@updated_utc", updatedUtc.ToString("O"));
            cmd.Parameters.AddWithValue("@next_version", nextVersion);
            cmd.Parameters.AddWithValue("@expected_version", preset.Version);

            int affected = await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            if (affected == 0)
            {
                return Result.Failure<ToolPresetRecord>(
                    ErrorCodes.VALIDATION_COLLISION,
                    new Dictionary<string, string> { ["presetId"] = preset.Id, ["expectedVersion"] = preset.Version.ToString(CultureInfo.InvariantCulture) });
            }

            return Result.Success(preset with { Version = nextVersion, UpdatedUtc = updatedUtc });
        }
        catch (OperationCanceledException)
        {
            return Result.Failure<ToolPresetRecord>(ErrorCodes.INTERNAL_CANCELLED);
        }
        catch (SqliteException ex)
        {
            return Result.Failure<ToolPresetRecord>(SqliteRepositoryHelper.MapSqliteErrorCode(ex));
        }
    }

    public async Task<Result<ToolPresetRecord?>> GetByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return Result.Failure<ToolPresetRecord?>(ErrorCodes.VALIDATION_EMPTY_INPUT);
        }

        try
        {
            await using var connection = await _connectionFactory.CreateOpenConnectionAsync(cancellationToken).ConfigureAwait(false);
            await using var cmd = connection.CreateCommand();
            cmd.CommandText = """
                SELECT id, module_id, name, payload_json, is_pinned, updated_utc, version
                FROM tool_presets
                WHERE id = @id;
                """;
            cmd.Parameters.AddWithValue("@id", id);

            await using var reader = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            if (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                return Result.Success<ToolPresetRecord?>(ReadPreset(reader));
            }

            return Result.SuccessNullable<ToolPresetRecord?>(null);
        }
        catch (OperationCanceledException)
        {
            return Result.Failure<ToolPresetRecord?>(ErrorCodes.INTERNAL_CANCELLED);
        }
        catch (SqliteException ex)
        {
            return Result.Failure<ToolPresetRecord?>(SqliteRepositoryHelper.MapSqliteErrorCode(ex));
        }
    }

    public async Task<Result<IReadOnlyList<ToolPresetRecord>>> ListByModuleAsync(
        string moduleId,
        string orderBy = "updated_utc",
        bool descending = true,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(moduleId))
        {
            return Result.Failure<IReadOnlyList<ToolPresetRecord>>(ErrorCodes.VALIDATION_EMPTY_INPUT);
        }

        var safeColumn = SqliteRepositoryHelper.ResolveOrderByColumn(orderBy, OrderByWhitelist);
        if (safeColumn is null)
        {
            return Result.Failure<IReadOnlyList<ToolPresetRecord>>(ErrorCodes.VALIDATION_EMPTY_INPUT, new Dictionary<string, string> { ["orderBy"] = orderBy });
        }

        string direction = descending ? "DESC" : "ASC";

        try
        {
            await using var connection = await _connectionFactory.CreateOpenConnectionAsync(cancellationToken).ConfigureAwait(false);
            await using var cmd = connection.CreateCommand();
            cmd.CommandText = $"""
                SELECT id, module_id, name, payload_json, is_pinned, updated_utc, version
                FROM tool_presets
                WHERE module_id = @module_id
                ORDER BY is_pinned DESC, {safeColumn} {direction};
                """;
            cmd.Parameters.AddWithValue("@module_id", moduleId);

            var list = new List<ToolPresetRecord>();
            await using var reader = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                list.Add(ReadPreset(reader));
            }

            return Result.Success<IReadOnlyList<ToolPresetRecord>>(list);
        }
        catch (OperationCanceledException)
        {
            return Result.Failure<IReadOnlyList<ToolPresetRecord>>(ErrorCodes.INTERNAL_CANCELLED);
        }
        catch (SqliteException ex)
        {
            return Result.Failure<IReadOnlyList<ToolPresetRecord>>(SqliteRepositoryHelper.MapSqliteErrorCode(ex));
        }
    }

    public async Task<Result> DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return Result.Failure(ErrorCodes.VALIDATION_EMPTY_INPUT);
        }

        try
        {
            await using var connection = await _connectionFactory.CreateOpenConnectionAsync(cancellationToken).ConfigureAwait(false);
            await using var cmd = connection.CreateCommand();
            cmd.CommandText = "DELETE FROM tool_presets WHERE id = @id;";
            cmd.Parameters.AddWithValue("@id", id);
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

    private static ToolPresetRecord ReadPreset(SqliteDataReader reader) =>
        new(
            reader.GetString(0),
            reader.GetString(1),
            reader.GetString(2),
            reader.GetString(3),
            reader.GetInt32(4) == 1,
            DateTimeOffset.Parse(reader.GetString(5), CultureInfo.InvariantCulture),
            reader.GetInt32(6));
}
