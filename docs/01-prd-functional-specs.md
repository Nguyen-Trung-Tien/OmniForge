# 01 — PRD & Functional Specifications

> **Scope:** 7 Existing Modules (`Dashboard`, `BatchRename`, `Checksum`, `TextInspector`, `BatchFolder`, `LuckyWheel`, `FileTools`) + `Settings` + `CommandPalette` (`Ctrl+K`) + `Logs & Diagnostics`.

---

## 1. Global Capabilities & Non-Functional Requirements (NFRs)

- **NFR-01 (Non-Blocking I/O):** All file, folder, hashing, and SQLite operations run asynchronously off the UI thread with `CancellationToken` support and `IProgress<BatchProgressReport>`.
- **NFR-02 (Bilingual i18n):** `vi-VN` (default) and `en-US` loaded from `.resw` with hot-reload via `ILocalizationService` without restarting the app.
- **NFR-03 (Error Isolation):** A module failure never crashes `MainWindow`. Errors surface as localized `InfoBar` / `ErrorDetailsDialog` with `correlationId` and `Retry`.
- **NFR-04 (Dirty State Guard):** Navigating away from unsaved edits (e.g., modified Regex rules, Lucky Wheel weights, Settings) prompts a `ConfirmDialog` (`Save` / `Discard` / `Cancel`).

---

## 2. Module Specifications

### 2.1 `Dashboard` (`Modules/Dashboard`)
- **Purpose:** Bento-grid home hub for quick tool launching, recent jobs, system telemetry, and quick-hash dropzone.
- **User Flow:** App opens → Bento grid displays Hero Quick-Launch cards (8 cols) + Recent Jobs from `task_history` (SQLite) | System Telemetry + Quick Hash Dropzone (4 cols). Dropping a file computes SHA-256 immediately or navigates to `Checksum`.
- **Acceptance Criteria:**
  - Cold render `< 200ms` after shell init.
  - Clicking a Recent Job re-opens the corresponding tool or displays job summary.
- **Edge Cases:** Empty `task_history` renders `EmptyStateControl` with CTA to launch a tool.

### 2.2 `BatchRename` (`Modules/BatchRename`)
- **Purpose:** Multi-rule bulk file/folder renaming with live collision-checked preview and transactional Undo.
- **User Flow:** Select files/folder → Add/reorder rules (`ReplaceRule`, `ChangeCaseRule`, `NumberingRule`, `PrefixSuffixRule`, Regex with tokens `{index}`, `{date}`, `{parent}`) → Inspect 35/65 SplitView live diff → Click **Apply** → Confirm if overwriting/high-count → Execute with progress & cancel → Record in SQLite `undo_journals` + `undo_entries`.
- **Acceptance Criteria:**
  - Dry-run preview detects filename collisions and invalid Windows characters (`<>:"/\|?*`) before touching disk.
  - Regex evaluation enforces a strict `RegexMatchTimeout` (e.g. `250ms`) to prevent ReDoS.
  - **Undo** restores original paths atomically in reverse order via `undo_journals`.
- **Edge Cases:** Locked file (`IO_FILE_LOCKED`), path `> 260` chars without long-path support, symlink skipped by `FileSystemGuard`.

### 2.3 `Checksum` (`Modules/Checksum`)
- **Purpose:** Zero-LOH streaming hash computation (`MD5`, `SHA-1`, `SHA-256`, `SHA-384`, `SHA-512`) and expected-digest verification.
- **User Flow:** Drag-and-drop or pick files → Select algorithms → Stream hash via `StreamHashEngine` (`ArrayPool<byte>`) → Compare against pasted expected hash → Save result to SQLite `tool_presets` / `task_history` or export.
- **Acceptance Criteria:**
  - Constant-time / case-insensitive normalized hex comparison.
  - Cancelling mid-file (`> 1GB`) aborts within `< 100ms` and releases file handle.
- **Edge Cases:** 0-byte file, unreadable system file (`OS_PERM_DENIED`), malformed expected hash string (`VALIDATION_INVALID_HASH`).

### 2.4 `TextInspector` (`Modules/TextInspector`)
- **Purpose:** JSON/XML validation, formatting, minification, Base64/URL encode-decode, JWT header/payload inspection, and line-by-line text diff.
- **User Flow:** Paste or load payload → Choose mode (JSON, XML, Base64, URL, JWT, Diff) → View formatted output / validation error with line/column → Copy or save preset.
- **Acceptance Criteria:**
  - XML parsing disables DTD/external entities (`DtdProcessing.Prohibit`, `XmlResolver = null`) to block XXE.
  - Large payloads (`> 1MB`) format on background thread with cancellation.
- **Edge Cases:** Truncated JWT, invalid UTF-8 bytes, deeply nested JSON (`MaxDepth` guard).

### 2.5 `BatchFolder` (`Modules/BatchFolder`)
- **Purpose:** Declarative tree/template folder scaffolding (`FolderParser`, `TokenEvaluator`) with live `TreeView` preview and Undo.
- **User Flow:** Enter indented/template folder spec or load preset from SQLite → Preview `FolderPreviewNode` tree → Select target root → Execute creation → Record in `undo_journals`.
- **Acceptance Criteria:**
  - Path traversal (`..`, rooted subpaths) rejected by `FileSystemGuard` before creation.
  - Undo removes newly created empty folders safely without deleting pre-existing user files.
- **Edge Cases:** Pre-existing folder collision, insufficient permissions (`OS_PERM_DENIED`).

### 2.6 `LuckyWheel` (`Modules/LuckyWheel`)
- **Purpose:** Hardware-accelerated `Win2D` (`CanvasControl`) weighted randomizer wheel with custom palettes and winner history.
- **User Flow:** Configure items, weights, and color palettes (persisted in SQLite `tool_presets`) → Spin wheel (`60+ FPS` Win2D animation) → Display `LuckyWheelWinnerDialog` → Log winner to history.
- **Acceptance Criteria:**
  - Respects OS Reduce Motion (instant/shortened settle if enabled).
  - Properly releases Win2D `CanvasControl` resources on page unload.
- **Edge Cases:** `< 2` active items, zero-sum weights (`VALIDATION_INVALID_WEIGHTS`).

### 2.7 `FileTools` (`Modules/FileTools`)
- **Purpose:** Existing brownfield module providing `DiskAnalyzerEngine` (directory size breakdown) and `DuplicateFinderEngine` (size-bucketed + hash-verified duplicate detection).
- **User Flow:** Pick target directory → Scan asynchronously with progress/cancel → Inspect results in virtualized list → Review before any delete/action.
- **Acceptance Criteria:**
  - Skips reparse points/symlinks by default to prevent directory cycles.
  - Virtualized list supports `> 10,000` scanned entries without UI lag.
- **Edge Cases:** Access denied on protected OS folders (logs warning, continues scan).

### 2.8 `Settings` (`Views/SettingsPage`) & Fail-Safe Auto-Update (`IUpdateService`)
- **Purpose:** Theme (`System`/`Light`/`Dark`), Language (`vi-VN` default / `en-US`), Update channel & fail-safe update lifecycle (`IUpdateService` + Inno Setup 6), Default paths, and Diagnostics shortcuts.
- **Update State Machine:** `Idle` → `Checking` → `UpToDate` / `Available` → `Downloading` (streaming `IProgress<double>` + `CancellationToken`) → `Verifying` → `ReadyToInstall` → `Error`.
- **User Flow & Fail-Safe Handoff:**
  1. Background check runs strictly **after** Cold Start completes (never blocking startup).
  2. Strict SemVer comparison (`latest > current`) against HTTPS manifest; downloads to `%LOCALAPPDATA%\OmniForge\Updates\*.part`, verifies **SHA-256** against `checksums.txt`/manifest before renaming to `.exe` (deletes `.part` immediately on mismatch).
  3. Old artifacts in `Updates/` are cleaned up automatically on startup of a newer version.
  4. On **Install & Restart**, checks active background jobs / Dirty State (`ConfirmDialog` if busy), then runs deterministic handoff: Cancel workers → Flush & `PRAGMA wal_checkpoint(TRUNCATE)` close SQLite → Release Single-Instance Mutex → `Process.Start` (`UseShellExecute = true`, `/SILENT /CLOSEAPPLICATIONS /RESTARTAPPLICATIONS`) → Clean exit.
  5. If UAC is cancelled (`Win32Exception` code `1223`), app remains running in `ReadyToInstall` state.
- **Acceptance Criteria:** Persists settings to `settings.json` (`schemaVersion`) immediately; language/theme changes apply live; failed network/permission updates offer manual download fallback.

### 2.9 `CommandPalette` (`Ctrl+K`)
- **Purpose:** Global keyboard-first launcher (`CommandPaletteDialogContent`) to jump to any module, run recent presets, or trigger actions (`Toggle Theme`, `Switch Language`, `Open Logs`).
- **Acceptance Criteria:** Opens in `< 50ms` from any page via `Ctrl+K`; supports fuzzy/prefix filtering and `Esc` to dismiss.

### 2.10 `Logs & Diagnostics` (New Module / Page)
- **Purpose:** Inspect structured application logs (`%LocalAppData%\OmniForge\logs`), SQLite `audit_logs` / `task_history`, app version, `correlationId` lookup, and export diagnostic bundle.
- **Acceptance Criteria:** Virtualized log viewer with severity filter (`Info`, `Warning`, `Error`), search, and "Copy Diagnostic Info" action (redacting any sensitive paths/tokens).
