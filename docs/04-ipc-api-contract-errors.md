# 04 — IPC, Result Contract & Unified Error Dictionary

> **Core Law:** `OmniForge.Core` and `OmniForge.Services` **MUST NEVER** return hardcoded English or Vietnamese UI error messages. Every operational failure returns a structured `Result<T, AppError>` (or `Result` / `Result<T>` carrying `AppError`) with a canonical `ERROR_CODE` mapped 1-to-1 to `.resw` localization keys.

---

## 1. Standardized `AppError` & `Result<T, AppError>` Contract

```csharp
namespace OmniForge.Core.Common;

public sealed record AppError(
    string Code,                 // Canonical ERROR_CODES constant (e.g., "IO_FILE_NOT_FOUND")
    string ResourceKey,          // 1-to-1 .resw key (e.g., "Error_IO_FILE_NOT_FOUND")
    string CorrelationId,        // GUID for tracing in Logs & Diagnostics
    IReadOnlyDictionary<string, string>? Metadata = null, // Safe formatting args (never secrets)
    bool IsTransient = false     // True if Retry action is meaningful
);
```

- **UI Mapping:** `OmniForge.App` resolves `ILocalizationService.GetFormattedString(error.ResourceKey, ...)` and displays `correlationId` in `ErrorDetailsDialog` / `InfoBar` with a **Retry** button when `IsTransient == true`.
- **Single-Instance IPC:** Secondary process activation passes sanitized CLI args via Windows App SDK `AppActivationArguments` (`ExtendedActivationKind.Launch` / `File`) to the primary instance's `MainWindowViewModel`.

---

## 2. Canonical `ERROR_CODES` Dictionary (Single Source of Truth)

All codes live in `OmniForge.Core.Common.ErrorCodes` and have a mandatory 1-to-1 key in both `Strings/vi-VN/Resources.resw` and `Strings/en-US/Resources.resw`.

| Category | Code Constant | `.resw` Key | Transient | Typical Trigger |
| :--- | :--- | :--- | :---: | :--- |
| **I/O** | `IO_FILE_NOT_FOUND` | `Error_IO_FILE_NOT_FOUND` | No | Target file missing before read/hash/rename |
| **I/O** | `IO_DIR_NOT_FOUND` | `Error_IO_DIR_NOT_FOUND` | No | Target directory missing |
| **I/O** | `IO_FILE_LOCKED` | `Error_IO_FILE_LOCKED` | Yes | Sharing violation (`HResult 0x80070020`) |
| **I/O** | `IO_PATH_TOO_LONG` | `Error_IO_PATH_TOO_LONG` | No | Path exceeds OS limit |
| **I/O** | `IO_SETTINGS_RECOVERED` | `Error_IO_SETTINGS_RECOVERED` | No | Corrupt `settings.json` backed up & reset |
| **OS Perm** | `OS_PERM_DENIED` | `Error_OS_PERM_DENIED` | No | `UnauthorizedAccessException` |
| **OS Perm** | `OS_PERM_TRAVERSAL_BLOCKED` | `Error_OS_PERM_TRAVERSAL_BLOCKED` | No | `FileSystemGuard` blocked `..` / symlink escape |
| **Database** | `DB_BUSY_TIMEOUT` | `Error_DB_BUSY_TIMEOUT` | Yes | SQLite `busy_timeout` exceeded |
| **Database** | `DB_MIGRATION_FAILED` | `Error_DB_MIGRATION_FAILED` | No | Migration transaction rolled back |
| **Database** | `DB_CORRUPT_OR_IO` | `Error_DB_CORRUPT_OR_IO` | No | SQLite integrity/disk failure |
| **Validation** | `VALIDATION_EMPTY_INPUT` | `Error_VALIDATION_EMPTY_INPUT` | No | Required field or file list empty |
| **Validation** | `VALIDATION_COLLISION` | `Error_VALIDATION_COLLISION` | No | Duplicate target filename in Batch Rename |
| **Validation** | `VALIDATION_INVALID_HASH` | `Error_VALIDATION_INVALID_HASH` | No | Malformed expected checksum string |
| **Validation** | `VALIDATION_INVALID_JSON_XML` | `Error_VALIDATION_INVALID_JSON_XML` | No | Syntax error in Text Inspector |
| **Validation** | `VALIDATION_INVALID_WEIGHTS` | `Error_VALIDATION_INVALID_WEIGHTS` | No | Lucky Wheel has `< 2` items or zero total weight |
| **Regex** | `REGEX_INVALID_PATTERN` | `Error_REGEX_INVALID_PATTERN` | No | `RegexParseException` |
| **Regex** | `REGEX_TIMEOUT` | `Error_REGEX_TIMEOUT` | No | `RegexMatchTimeoutException` (ReDoS guard) |
| **Crypto** | `CRYPTO_CHECKSUM_MISMATCH` | `Error_CRYPTO_CHECKSUM_MISMATCH` | No | Downloaded update or file failed SHA-256 |
| **Crypto** | `CRYPTO_DPAPI_FAILED` | `Error_CRYPTO_DPAPI_FAILED` | No | `CryptographicException` in `SecretStorePort` |
| **Update** | `UPDATE_NETWORK_ERROR` | `Error_UPDATE_NETWORK_ERROR` | Yes | Network timeout or HTTP failure during check/download |
| **Update** | `UPDATE_INVALID_MANIFEST` | `Error_UPDATE_INVALID_MANIFEST` | No | Malformed release manifest or invalid SemVer |
| **Update** | `UPDATE_HASH_MISMATCH` | `Error_UPDATE_HASH_MISMATCH` | No | Installer SHA-256 mismatch (`.part` deleted) |
| **Update** | `UPDATE_DISK_SPACE_LOW` | `Error_UPDATE_DISK_SPACE_LOW` | No | Insufficient free space in `%LOCALAPPDATA%\OmniForge\Updates\` |
| **Update** | `UPDATE_UAC_CANCELLED` | `Error_UPDATE_UAC_CANCELLED` | Yes | User cancelled UAC prompt (`Win32Exception` `1223`) |
| **Update** | `UPDATE_INSTALLER_LAUNCH_FAILED` | `Error_UPDATE_INSTALLER_LAUNCH_FAILED` | Yes | `Process.Start` failed to launch Inno Setup |
| **Internal** | `INTERNAL_CANCELLED` | `Error_INTERNAL_CANCELLED` | No | `OperationCanceledException` |
| **Internal** | `INTERNAL_UNEXPECTED` | `Error_INTERNAL_UNEXPECTED` | Yes | Unhandled exception caught by `RunSafeAsync` |
