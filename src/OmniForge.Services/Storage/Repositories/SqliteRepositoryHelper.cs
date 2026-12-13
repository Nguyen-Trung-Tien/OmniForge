using Microsoft.Data.Sqlite;
using OmniForge.Core.Common;

namespace OmniForge.Services.Storage.Repositories;

internal static class SqliteRepositoryHelper
{
    private const int SqliteBusy = 5;
    private const int SqliteLocked = 6;
    private const int SqliteIoErr = 10;
    private const int SqliteCorrupt = 11;
    private const int SqliteNotADb = 26;

    public static string? ResolveOrderByColumn(string requestedColumn, IReadOnlyDictionary<string, string> whitelist)
    {
        if (string.IsNullOrWhiteSpace(requestedColumn))
        {
            return null;
        }

        return whitelist.TryGetValue(requestedColumn.Trim(), out var safeColumn) ? safeColumn : null;
    }

    public static string MapSqliteErrorCode(SqliteException ex) => ex.SqliteErrorCode switch
    {
        SqliteBusy or SqliteLocked => ErrorCodes.DB_BUSY_TIMEOUT,
        SqliteIoErr or SqliteCorrupt or SqliteNotADb => ErrorCodes.DB_CORRUPT_OR_IO,
        _ => ErrorCodes.INTERNAL_UNEXPECTED
    };
}
