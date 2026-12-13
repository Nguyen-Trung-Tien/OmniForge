# ADR-005: Fail-Safe Auto-Update & Clean Installer Handoff

- **Status:** Accepted
- **Date:** 2026-12-13

## Context
Self-contained WinUI 3 apps distributed via Inno Setup 7 (`installer/OmniForge.iss`) can suffer file-locking failures (`ERROR_SHARING_VIOLATION`), corrupt SQLite WAL state, or broken single-instance locks if an installer is launched while background workers, database connections, or the app Mutex are still active.

## Decision
1. **Explicit Update State Machine:**
   `Idle` → `Checking` → `UpToDate` / `Available` → `Downloading` (streaming `IProgress<double>` + `CancellationToken`) → `Verifying` → `ReadyToInstall` → `Error`.
2. **Non-Blocking Startup & Safe Staging:**
   - Startup update checks run strictly in the background **after** Cold Start completes.
   - Strict manifest parsing and SemVer comparison (`latest > current`) with explicit HTTP timeouts.
   - Download into `%LOCALAPPDATA%\OmniForge\Updates\<filename>.part`, verify **SHA-256** against `checksums.txt`/manifest before renaming to `.exe`. On hash mismatch (`UPDATE_HASH_MISMATCH`), delete the `.part` file immediately.
   - Automatically purge stale files in `Updates/` when launching a newer version.
3. **Deterministic Clean Handoff Sequence:**
   Before launching the installer:
   1. Check Active Background Jobs & Dirty State; prompt `ConfirmDialog` if any job or unsaved edit is active.
   2. Cancel all active `CancellationTokenSource` workers and await clean unwind.
   3. Flush and execute `PRAGMA wal_checkpoint(TRUNCATE);` then close and dispose all `SqliteConnection` instances.
   4. Release the **Single-Instance Mutex** (`Global\OmniForge_SingleInstance_Mutex`).
   5. Launch Inno Setup via `Process.Start` with `UseShellExecute = true` (supporting UAC elevation) and arguments `/SILENT /CLOSEAPPLICATIONS /RESTARTAPPLICATIONS`.
   6. Catch `Win32Exception` with native error code `1223` (user cancelled UAC) and map to `UPDATE_UAC_CANCELLED`, keeping the app alive in `ReadyToInstall`.
   7. Synchronize `AppMutex=Global\OmniForge_SingleInstance_Mutex` inside `installer/OmniForge.iss`.

## Consequences
- Zero SQLite WAL corruption or locked `.dll`/`.exe` failures during upgrades.
- Graceful recovery when standard users cancel UAC elevation.
