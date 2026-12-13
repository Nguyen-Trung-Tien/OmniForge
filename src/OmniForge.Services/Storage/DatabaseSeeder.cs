using System.Globalization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace OmniForge.Services.Storage;

/// <summary>
/// Idempotent database seeder providing built-in default presets (BatchRename Regex, LuckyWheel palettes)
/// using deterministic GUIDs and <c>INSERT OR IGNORE</c>.
/// </summary>
public sealed class DatabaseSeeder
{
    private readonly SqliteConnectionFactory _connectionFactory;
    private readonly ILogger<DatabaseSeeder> _logger;

    private static readonly (string Id, string ModuleId, string Name, string PayloadJson, int IsPinned)[] DefaultPresets =
    [
        (
            "11111111-1111-4111-8111-000000000001",
            "BatchRename",
            "Strip Leading Numbers",
            """{"pattern":"^\\d+[\\s._-]+","replacement":"","useRegex":true}""",
            1
        ),
        (
            "11111111-1111-4111-8111-000000000002",
            "BatchRename",
            "Spaces to Hyphens",
            """{"pattern":"\\s+","replacement":"-","useRegex":true}""",
            0
        ),
        (
            "11111111-1111-4111-8111-000000000003",
            "BatchRename",
            "Normalize Date Prefix",
            """{"pattern":"^(\\d{4})(\\d{2})(\\d{2})_","replacement":"$1-$2-$3_","useRegex":true}""",
            0
        ),
        (
            "22222222-2222-4222-8222-000000000001",
            "LuckyWheel",
            "Fluent Ocean Palette",
            """{"colors":["#0078D4","#0099BC","#00B7C3","#038387","#4F6BED"]}""",
            1
        )
    ];

    public DatabaseSeeder(SqliteConnectionFactory connectionFactory, ILogger<DatabaseSeeder>? logger = null)
    {
        _connectionFactory = connectionFactory ?? throw new ArgumentNullException(nameof(connectionFactory));
        _logger = logger ?? NullLogger<DatabaseSeeder>.Instance;
    }

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.CreateOpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var tx = connection.BeginTransaction();

        var updatedUtc = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);
        var insertedCount = 0;

        foreach (var preset in DefaultPresets)
        {
            await using var cmd = connection.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT OR IGNORE INTO tool_presets (id, module_id, name, payload_json, is_pinned, updated_utc)
                VALUES ($id, $moduleId, $name, $payloadJson, $isPinned, $updatedUtc);
                """;
            cmd.Parameters.AddWithValue("$id", preset.Id);
            cmd.Parameters.AddWithValue("$moduleId", preset.ModuleId);
            cmd.Parameters.AddWithValue("$name", preset.Name);
            cmd.Parameters.AddWithValue("$payloadJson", preset.PayloadJson);
            cmd.Parameters.AddWithValue("$isPinned", preset.IsPinned);
            cmd.Parameters.AddWithValue("$updatedUtc", updatedUtc);

            insertedCount += await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }

        await tx.CommitAsync(cancellationToken).ConfigureAwait(false);

        if (insertedCount > 0)
        {
            _logger.LogInformation("DatabaseSeeder inserted {Count} default preset(s).", insertedCount);
        }
    }
}
