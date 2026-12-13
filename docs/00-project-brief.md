# 00 — Project Brief: OmniForge Utility Suite (Brownfield Upgrade)

> **Status:** Phase 0 (Docs-First & Governance)  
> **Repository Mode:** `BROWNFIELD_UPGRADE` (`OmniForge.sln`)  
> **Target Stack:** C# `.NET 10 LTS` | WinUI 3 (Windows App SDK Stable) | `CommunityToolkit.Mvvm` | `Microsoft.Data.Sqlite` (WAL) | `Win2D`  
> **Topology:** `LOCAL_EMBEDDED` | `INFRA_MODE: NONE` | `PRIVILEGE_MODE: STANDARD_USER` | `SINGLE_OWNER`  
> **Default Language:** `vi-VN` (`vi` ↔ `en` via `.resw`)

---

## 1. Vision & Product Identity

**OmniForge Utility Suite** is a local-first, high-performance Windows 11 desktop power-tool suite consolidating everyday developer, file-system, cryptographic, and payload-inspection workflows into a single native WinUI 3 shell.

This brownfield upgrade elevates the existing `.NET 9` 3-layer Clean Architecture (`OmniForge.Core`, `OmniForge.Services`, `OmniForge.App`) to **`.NET 10 LTS`** with production-grade transactional storage (`SQLite WAL`), strict `NuGetAudit` supply-chain security, bilingual `.resw` localization (`vi` default / `en`), and a disciplined **Modern Minimalism UI + MicaAlt** design system.

---

## 2. Hard Performance & Quality KPIs

| KPI | Target | Measurement / Gate |
| :--- | :--- | :--- |
| **Cold Start Time** | `< 2.0 s` to interactive Dashboard | Measured on x64 Release build (`PublishReadyToRun=True`) |
| **UI Thread Responsiveness** | `0 ms` blocking I/O on Dispatcher; `60+ FPS` Win2D & list scrolling | `.\forge arch` + `desktop-qa-memory-audit` + UI Virtualization (`> 50` items) |
| **Memory & Handle Stability** | Zero LOH spikes on streaming hashes; zero `IDisposable` / Win2D resource leaks | `ArrayPool<byte>.Shared` + `CanvasControl` resource cleanup |
| **Compiler & Static Hygiene** | `0` warnings (`TreatWarningsAsErrors=true`, `Nullable=enable`) | `.\forge verify` |
| **Supply-Chain Security** | `0` Moderate/High/Critical NuGet vulnerabilities (`NU1902;NU1903;NU1904`) | `NuGetAuditMode=all` + `dotnet list package --vulnerable --include-transitive` |
| **Localization Parity** | `100%` key parity between `vi-VN` and `en-US` `.resw` + `ERROR_CODES` | `i18n:check` inside `.\forge verify` |

---

## 3. Architectural Critique & Trade-offs (Brownfield Analysis)

### 3.1 Upgrading `.NET 9` → `.NET 10 LTS` + CPM + `NuGetAudit`
- **Current State:** `global.json` pins `9.0.100`, all `.csproj` files target `net9.0` / `net9.0-windows10.0.26100.0`. `Directory.Packages.props` (CPM) is already active, while `Directory.Build.props` lacks `NuGetAudit`.
- **Trade-off:** Upgrading to `.NET 10 LTS` extends support lifecycle and unlocks .NET 10 runtime/JIT/GC improvements without rewriting business logic. Enabling `NuGetAuditMode=all` and `NuGetAuditLevel=moderate` may block builds when transitive dependencies disclose CVEs, trading short-term friction for deterministic supply-chain safety.

### 3.2 Hybrid Storage: SQLite WAL vs. JSON `LocalSettingsService`
- **Current State:** `LocalSettingsService` stores all settings in flat `%LocalAppData%\OmniForge\settings.json` with no `schemaVersion` and no corruption recovery. Undo journals or tool presets/history have no ACID persistence.
- **Decision:** Keep `settings.json` strictly for lightweight user preferences (now with `schemaVersion` + `.bak` auto-recovery), and introduce `Microsoft.Data.Sqlite` (`SQLitePCLRaw.bundle_e_sqlite3`) in **WAL mode** exclusively for the 3 transactional domains:
  1. **Undo Journals** (Batch Rename / Batch Folder transactional rollback)
  2. **Presets & History** (Regex templates, Lucky Wheel weights/palettes, Checksum history)
  3. **Audit / Task History** (`task_history`, append-only `audit_logs`)
- **Trade-off:** Avoids SQLite lock contention for simple UI settings while guaranteeing ACID crash safety for file-system undo operations.

### 3.3 Single-Instance Mutex & IPC Activation
- **Risk:** Launching OmniForge twice concurrently can race on `settings.json` or SQLite write locks.
- **Mitigation:** Enforce a named Windows `Mutex` (`Local\OmniForge.SingleInstance`) + WinUI `AppInstance.FindOrRegisterForKey` redirection so secondary launches activate and bring the existing window to foreground (and optionally pass file/folder arguments).

### 3.4 Multi-DPI Scaling & Multi-Monitor Window Restore
- **Risk:** Restoring saved `(X, Y, Width, Height)` coordinates after a monitor is disconnected can place the window off-screen.
- **Mitigation:** Validate restored bounds against `DisplayArea.GetFromRect` / active work areas; clamp or center onto the primary `DisplayArea` if off-screen, and handle `DPI 100%–200%` cleanly via `Segoe UI Variable` and `RasterizationScale`-aware Win2D rendering.

### 3.5 Memory & Handle Leaks (Win2D & Large Streams)
- **Risk:** `CanvasControl` device-dependent resources, `FileStream` handles, `CancellationTokenSource`, and large `ObservableCollection` bindings can leak memory or freeze the UI thread.
- **Mitigation:** Enforce `BulkObservableCollection<T>`, UI virtualization for `> 50` items, `ArrayPool<byte>.Shared` for hashing/I/O, deterministic `Dispose()` / `Unload` cleanup, and `ToolViewModelBase.RunSafeAsync` cancellation discipline.
