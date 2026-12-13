# 07 — Phased Implementation Roadmap (Brownfield Upgrade)

> **Current Phase:** Phase 0 (Docs-First & Governance) — **COMPLETE UPON APPROVAL**

---

## Phase 1: Foundation, `.NET 10 LTS`, Security & Hybrid Storage
- **Scope:**
  - Upgrade `global.json` & all `.csproj` files (`Core`, `Services`, `App`, `Tests`) to **`.NET 10 LTS`**.
  - Enable `NuGetAudit` (`NuGetAuditMode=all`, `NuGetAuditLevel=moderate`, fail on `NU1902;NU1903;NU1904`) in `Directory.Build.props`.
  - Add `Microsoft.Data.Sqlite` & `SQLitePCLRaw.bundle_e_sqlite3` to `Directory.Packages.props`.
  - Implement `AppError`, `ErrorCodes`, `Result<T, AppError>`, `ISecretStorePort` (DPAPI), `SqliteConnectionFactory` (WAL + `PRAGMA`s), `SqliteMigrationRunner` + `database/migrations/0001_initial_schema.sql`, and `LocalSettingsService` `schemaVersion` + corruption recovery.
  - Implement Single-Instance Mutex + Multi-Monitor safe window restore.
- **Definition of Done:** `.\forge verify` passes with 0 warnings, 0 NuGet vulnerabilities, and NetArchTest + SQLite migration tests green.

## Phase 2: i18n (`.resw`), `Logs & Diagnostics` & Design System Alignment
- **Scope:**
  - Create `Strings/vi-VN/Resources.resw` (default) & `Strings/en-US/Resources.resw` and refactor `LocalizationService` to wrap `.resw` / PRI.
  - Add `i18n:check` and `dotnet list package --vulnerable --include-transitive` to `.\forge verify`.
  - Apply `docs/05-design-system-ui-spec.md` tokens (`MicaAlt` shell only, solid surfaces for data/canvas, `Cascadia Mono`, `tabular-nums`, 0 Emoji) and build `LogsDiagnosticsPage` + wire `CommandPalette` (`Ctrl+K`).
- **Definition of Done:** `i18n:check` reports 100% parity; UI passes `desktop-qa-memory-audit`.

## Phase 3: Module Hardening (SQLite Presets, Undo Journals & 5 UI States)
- **Scope:**
  - Wire `BatchRename` & `BatchFolder` to SQLite `undo_journals` / `undo_entries` and `FileSystemGuard`.
  - Wire `LuckyWheel`, `Checksum`, `TextInspector` presets/history to `tool_presets` & `task_history`.
  - Ensure all 7 existing modules implement the 5 UI states, Dirty State Guard, and UI Virtualization (`> 50` items).
- **Definition of Done:** All module unit/integration tests pass; zero UI freezes on `10,000+` items.

## Phase 4: Performance, Win2D & Memory/Handle Audit
- **Scope:**
  - Audit `Win2D` `CanvasControl` lifecycle, `ArrayPool<byte>` stream buffers, `CancellationToken` propagation, and `IDisposable` cleanup across all ViewModels/Services.
  - Validate Cold Start `< 2.0s` and `60+ FPS` scrolling/rendering.
- **Definition of Done:** `desktop-qa-memory-audit` checklist 100% green on Release x64 build.

## Phase 5: Packaging, Inno Setup 6 & Release Verification
- **Scope:**
  - Update `IUpdateService` with SemVer + SHA-256 verification against `release/checksums.txt`.
  - Build Self-Contained `win-x64` + Inno Setup 6 (`OmniForge-Setup-v{Version}.exe`) in `release/`.
- **Definition of Done:** Clean install/upgrade on standard user Windows 11 machine; `release/checksums.txt` verified.
