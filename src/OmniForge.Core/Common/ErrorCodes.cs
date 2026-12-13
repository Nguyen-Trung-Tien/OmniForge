namespace OmniForge.Core.Common;

/// <summary>
/// Single source of truth for canonical OmniForge error codes mapped 1-to-1 to localization resource keys.
/// </summary>
public static class ErrorCodes
{
    // I/O
    public const string IO_FILE_NOT_FOUND = "IO_FILE_NOT_FOUND";
    public const string IO_DIR_NOT_FOUND = "IO_DIR_NOT_FOUND";
    public const string IO_FILE_LOCKED = "IO_FILE_LOCKED";
    public const string IO_PATH_TOO_LONG = "IO_PATH_TOO_LONG";
    public const string IO_SETTINGS_RECOVERED = "IO_SETTINGS_RECOVERED";

    // OS Permissions & Security
    public const string OS_PERM_DENIED = "OS_PERM_DENIED";
    public const string OS_PERM_TRAVERSAL_BLOCKED = "OS_PERM_TRAVERSAL_BLOCKED";

    // Database (SQLite WAL)
    public const string DB_BUSY_TIMEOUT = "DB_BUSY_TIMEOUT";
    public const string DB_MIGRATION_FAILED = "DB_MIGRATION_FAILED";
    public const string DB_CORRUPT_OR_IO = "DB_CORRUPT_OR_IO";

    // Validation
    public const string VALIDATION_EMPTY_INPUT = "VALIDATION_EMPTY_INPUT";
    public const string VALIDATION_COLLISION = "VALIDATION_COLLISION";
    public const string VALIDATION_INVALID_HASH = "VALIDATION_INVALID_HASH";
    public const string VALIDATION_INVALID_JSON_XML = "VALIDATION_INVALID_JSON_XML";
    public const string VALIDATION_INVALID_WEIGHTS = "VALIDATION_INVALID_WEIGHTS";
    public const string VALIDATION_PAYLOAD_TOO_LARGE = "VALIDATION_PAYLOAD_TOO_LARGE";

    // Regex
    public const string REGEX_INVALID_PATTERN = "REGEX_INVALID_PATTERN";
    public const string REGEX_TIMEOUT = "REGEX_TIMEOUT";

    // Cryptography
    public const string CRYPTO_CHECKSUM_MISMATCH = "CRYPTO_CHECKSUM_MISMATCH";
    public const string CRYPTO_DPAPI_FAILED = "CRYPTO_DPAPI_FAILED";

    // Auto-Update
    public const string UPDATE_NETWORK_ERROR = "UPDATE_NETWORK_ERROR";
    public const string UPDATE_INVALID_MANIFEST = "UPDATE_INVALID_MANIFEST";
    public const string UPDATE_HASH_MISMATCH = "UPDATE_HASH_MISMATCH";
    public const string UPDATE_DISK_SPACE_LOW = "UPDATE_DISK_SPACE_LOW";
    public const string UPDATE_ACTIVE_JOBS = "UPDATE_ACTIVE_JOBS";
    public const string UPDATE_UAC_CANCELLED = "UPDATE_UAC_CANCELLED";
    public const string UPDATE_INSTALLER_LAUNCH_FAILED = "UPDATE_INSTALLER_LAUNCH_FAILED";

    // Internal
    public const string INTERNAL_CANCELLED = "INTERNAL_CANCELLED";
    public const string INTERNAL_UNEXPECTED = "INTERNAL_UNEXPECTED";

    private static readonly HashSet<string> TransientCodes = new(StringComparer.Ordinal)
    {
        IO_FILE_LOCKED,
        DB_BUSY_TIMEOUT,
        UPDATE_NETWORK_ERROR,
        UPDATE_UAC_CANCELLED,
        UPDATE_INSTALLER_LAUNCH_FAILED,
        INTERNAL_UNEXPECTED
    };

    private static readonly string[] AllCodes =
    [
        IO_FILE_NOT_FOUND,
        IO_DIR_NOT_FOUND,
        IO_FILE_LOCKED,
        IO_PATH_TOO_LONG,
        IO_SETTINGS_RECOVERED,
        OS_PERM_DENIED,
        OS_PERM_TRAVERSAL_BLOCKED,
        DB_BUSY_TIMEOUT,
        DB_MIGRATION_FAILED,
        DB_CORRUPT_OR_IO,
        VALIDATION_EMPTY_INPUT,
        VALIDATION_COLLISION,
        VALIDATION_INVALID_HASH,
        VALIDATION_INVALID_JSON_XML,
        VALIDATION_INVALID_WEIGHTS,
        VALIDATION_PAYLOAD_TOO_LARGE,
        REGEX_INVALID_PATTERN,
        REGEX_TIMEOUT,
        CRYPTO_CHECKSUM_MISMATCH,
        CRYPTO_DPAPI_FAILED,
        UPDATE_NETWORK_ERROR,
        UPDATE_INVALID_MANIFEST,
        UPDATE_HASH_MISMATCH,
        UPDATE_DISK_SPACE_LOW,
        UPDATE_ACTIVE_JOBS,
        UPDATE_UAC_CANCELLED,
        UPDATE_INSTALLER_LAUNCH_FAILED,
        INTERNAL_CANCELLED,
        INTERNAL_UNEXPECTED
    ];

    /// <summary>
    /// Gets all canonical error codes registered in the dictionary.
    /// </summary>
    public static IReadOnlyList<string> All => AllCodes;

    /// <summary>
    /// Returns the 1-to-1 localization resource key for the specified error code.
    /// </summary>
    public static string GetResourceKey(string code) =>
        string.IsNullOrWhiteSpace(code) ? string.Empty : $"Error_{code}";

    /// <summary>
    /// Determines whether the specified error code represents a transient failure where a retry action is meaningful.
    /// </summary>
    public static bool IsTransient(string code) =>
        !string.IsNullOrWhiteSpace(code) && TransientCodes.Contains(code);
}
