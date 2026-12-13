# 02 — Security, Privilege & Supply-Chain Governance

> **Privilege Model:** `PRIVILEGE_MODE: STANDARD_USER` | `Roles: SINGLE_OWNER` | `INFRA_MODE: NONE`

---

## 1. Threat Model & Trust Boundaries

OmniForge runs locally under a **standard unprivileged Windows user** account (`PrivilegesRequired=lowest` in `OmniForge.iss`). It never requests UAC elevation and exposes no network server or listening socket.

| Trust Boundary | Untrusted Input | Mitigation |
| :--- | :--- | :--- |
| **File System & User Paths** | Drag-and-drop paths, template tokens, batch rename outputs | `FileSystemGuard` canonicalization, root containment check, symlink/reparse-point isolation |
| **Regex & Text Payloads** | User-supplied Regex patterns, JSON, XML, JWT | Mandatory `RegexMatchTimeout` (`250ms`), `DtdProcessing.Prohibit` + `XmlResolver = null`, `JsonDocumentOptions.MaxDepth` |
| **Local Database (SQLite)** | Preset names, search filters, file paths | 100% parameterized `SqliteCommand` queries; zero string-interpolated SQL |
| **Secrets & Tokens** | Future API tokens / sensitive config | `ISecretStorePort` backed by Windows **DPAPI** (`ProtectedData.Protect` with `DataProtectionScope.CurrentUser`) |
| **Supply Chain (NuGet)** | Direct & transitive NuGet packages | Central Package Management (`Directory.Packages.props`) + `NuGetAudit` |
| **Application Updates** | GitHub Releases metadata & installer binary | HTTPS-only fetch with explicit network timeout + strict SemVer (`latest > current`) + staging as `.part` in `%LOCALAPPDATA%\OmniForge\Updates\` + mandatory **SHA-256** verification against `checksums.txt` before `.exe` rename (auto-delete on mismatch) + UAC-safe `UseShellExecute = true` handoff (`Win32Exception 1223` safe) + `AppMutex` sync in `OmniForge.iss` against `release/checksums.txt` before launching Inno Setup 6 against `release/checksums.txt` |

---

## 2. `FileSystemGuard` & Input Hardening

1. **Path Traversal Defense:**
   - Resolve full canonical paths via `Path.GetFullPath(...)` and verify `StartsWith(normalizedRoot, StringComparison.OrdinalIgnoreCase)` with trailing directory separator check.
   - Reject `..` segments, null bytes (`\0`), and reserved Windows device names (`CON`, `PRN`, `AUX`, `NUL`, `COM1–9`, `LPT1–9`).
2. **Symlink & Reparse Point Isolation:**
   - Check `FileAttributes.ReparsePoint` during directory traversal (`FileTools`, `BatchRename`, `BatchFolder`). Skip junctions/symlinks by default to prevent infinite loops or escaping target roots.
3. **ReDoS Prevention:**
   - All `Regex` instances in `BatchRenameEngine` and `TextPayloadEngine` must specify `RegexOptions.NonBacktracking` (where supported) or a strict `TimeSpan.FromMilliseconds(250)` match timeout, catching `RegexMatchTimeoutException` and mapping to `REGEX_TIMEOUT`.

---

## 3. Windows DPAPI (`ISecretStorePort`)

- Sensitive values must never be written in plaintext to `settings.json`, SQLite, or log files.
- `ISecretStorePort` (in `OmniForge.Core`) is implemented in `OmniForge.Services` using Windows **DPAPI** (`CurrentUser` scope) with optional entropy, storing encrypted blobs separately from human-readable `settings.json`.

---

## 4. Supply-Chain Security (`NuGetAudit` & CPM)

- **Central Package Management (`Directory.Packages.props`):** All package versions are pinned in one root file; `.csproj` files must not specify `Version="..."`.
- **`Directory.Build.props` Enforcement:**
  ```xml
  <NuGetAudit>true</NuGetAudit>
  <NuGetAuditMode>all</NuGetAuditMode>
  <NuGetAuditLevel>moderate</NuGetAuditLevel>
  <WarningsAsErrors>$(WarningsAsErrors);NU1902;NU1903;NU1904</WarningsAsErrors>
  ```
- **CI & Local Gate:** `.\forge verify` runs `dotnet list package --vulnerable --include-transitive` and fails on any Moderate (`NU1902`), High (`NU1903`), or Critical (`NU1904`) advisory.

---

## 5. Append-Only Audit Logging (`audit_logs`)

- Critical local mutations (Batch Rename execution/rollback, Batch Folder execution/rollback, Settings reset/recovery, DB migration) append immutable records to `audit_logs` in SQLite (`action`, `module_id`, `correlation_id`, `summary`, `created_utc`).
- No `UPDATE` or `DELETE` operations are permitted on `audit_logs` by application code.
