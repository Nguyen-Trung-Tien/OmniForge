# Changelog

All notable changes to the **OmniForge Utility Suite** will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

---

## [Unreleased]

### Added
- **Non-Negative Update & Notification UX + Release Modal**:
  - Added `ReleaseNotesDialogContent` modal and `ReleasePageUrl` fallback across `UpdateService`, `SettingsViewModel`, and `MainWindowViewModel`, with silent startup update checks and deduplicated actionable toasts.
- **User-Facing Release Notes Skill (`release-notes-author`) & Archive (`docs/releases/`)**:
  - Added `.agents/skills/release-notes-author/` with version naming conventions, bilingual EN/VI user-facing release note template, and examples, plus `docs/releases/README.md` and `docs/releases/v1.0.0.md`.

### Changed
- **Phase 6 Consolidation & Single Source of Truth**:
  - Unified `Controls/EmptyStateControl` and `Controls/ToolHeaderControl` into `Controls/Shared/EmptyState` and `Controls/Shared/PageHeader`, and consolidated `Controls/SectionCardControl` into `Controls/Primitives/BentoCard` across `BatchRenamePage`, `FileToolsPage`, `LuckyWheelPage`, and `SettingsPage`.
  - Consolidated `CommandPaletteItem` into `Controls/Shared/CommandPaletteDialog`, aligned `MainWindowViewModel` Command Palette categories to `LocalizationKeys`, and shared `NavigationItemViewModel.ResolveTitle`/`ResolveDescription` with `DashboardViewModel`.
  - Merged `IAppSettingsService` into `ISettingsService`, unified `IUpdateService.LaunchInstallerAsync` to a single default-parameter signature, routed `FileSystemService.MapIoErrorCode` to `FileSystemGuard.MapIoErrorCode`, and aligned `SettingsViewModel`, `ClipboardService`, `FilePickerService`, `ILuckyWheelService`, and `SecurityGuard.ValidatePayloadSize` to canonical `ErrorCodes`.
  - Updated `forge.ps1`, `package.bat`, `.github/workflows/*.yml`, `release-profile.json`, `README.md`, and `.agents/skills/` to `.NET 10 LTS` and `Inno Setup 7`, and expanded `.\forge test` to run both `OmniForge.Tests` and `OmniForge.App.Tests`.

### Removed
- **Dead Code & Legacy Governance Purge**:
  - Deleted unused controls (`CommandPaletteDialogContent`, `EmptyStateControl`, `SectionCardControl`, `StatusFooterControl`, `ToolHeaderControl`, `ScrollableContentDialog`, `ValidatedTextBox`, `VirtualizedDataGrid`, `VirtualizedListView`), unused converters (`ErrorCodeToLocalizedConverter`, `StringToBoolConverter`), unused `LocExtension`, and unused `DesignTokens.xaml` / `SharedStyles.xaml` tokens.
  - Deleted `IAppSettingsService`, unused `SettingsService` methods (`GetWindowSizeAsync`, `SetWindowSizeAsync`, `GetUserTemplatesAsync`, `SaveUserTemplateAsync`, `DeleteUserTemplateAsync`), and 1:1 pass-through module services (`IBatchRenameService`, `IChecksumService`, `ITextInspectorService`).
  - Removed 56 orphan keys from `Resources.resw` (and 52 matching constants from `LocalizationKeys.cs`), added missing `Error_VALIDATION_PAYLOAD_TOO_LARGE` and `omniforge.logsdiagnostics.*` keys, and deleted dead root files (`OmniForge.csproj`, `Launcher.cs`, `generate_assets.ps1`) plus 5 legacy unnumbered `.agents/rules/*.md` files.

---

## [1.0.0] - 2026-12-13

### Added
- **Phase 5 Release Hardening & WinUI 3 ViewModel Test Suite (`OmniForge.App.Tests`)**:
  - Added dedicated `net10.0-windows10.0.19041.0` test project verifying concrete ViewModel 5-state transitions, `IDirtyStateAware` guards, and `NetArchTest` code-behind/SQLite boundary enforcement.
  - Added global `Ctrl+,` Settings keyboard accelerator in `MainWindow.xaml.cs` and integrated `OmniForge.App.Tests` into `.\forge verify`.
- **Unified Reusable Modal, Alert & Toast Notification System (`IDialogService` / `INotificationService`)**:
  - Added `IDialogService`, `INotificationService`, and `DialogModels` in `OmniForge.Core` with theme-synchronized `DialogService` and `NotificationService` in `OmniForge.App`.
  - Built reusable XAML modal views (`AlertDialogContent`, `InputPromptDialogContent`, `ErrorDetailsDialogContent`, `SmartImportDialogContent`, `LuckyWheelWinnerDialogContent`, and `CommandPaletteDialogContent`).
  - Upgraded `Ctrl+K` to a full **Command Palette Modal** supporting instant tool navigation and quick system actions (Theme, Language, Settings).
  - Added a global non-blocking **Toast Notification Host** in `MainWindow.xaml` with auto-dismiss.
- **Disk Space Analyzer, Duplicate Finder & Cross-Module Handoff**:
  - Added `DiskAnalyzerEngine` (breakdown by top folder and file extension) and 3-phase `DuplicateFinderEngine` (size grouping, head/tail 4KB partial hash, and full SHA-256 verification via `StreamHashEngine`).
  - Upgraded `FileToolsPage` with 3 segmented views (*File Explorer* with sorting, *Space Breakdown*, *Duplicate Finder* with safe deletion) and direct handoff to Batch Rename & Checksum.
  - Added `IWorkspaceHandoffService` and Dashboard **Smart Drop Zone** for instant drag-and-drop routing across modules.
  - Added **Hex Codec** to `TextInspector` and **Text / String Hash** mode to `Checksum`.
  - Grouped Sidebar navigation by `ToolCategory`, added `Ctrl+K` quick-search shortcut, moved `LuckyWheel` settings from code-behind to MVVM, and expanded EN/VI localization coverage.
- **Issue-to-Skill Distiller Automation & Autonomous Evolution Protocol**:
  - Created specialized `issue-skill-distiller` skill (`.agents/skills/issue-skill-distiller`) to autonomously package newly solved issues, runtime bugs, and root-cause runbooks into permanent 4-part skills.
  - Added CLI task `.\forge distill-issue <Name> [-Symptom "..."] [-RootCause "..."] [-Resolution "..."]` in `forge.ps1`.
  - Added Section 7.5 to `.agents/AGENTS.md` mandating issue distillation for newly encountered bugs and technical obstacles.
- **Agent Skill Creation Protocol & Automation Tooling**:
  - Established Section 7 in `.agents/AGENTS.md` and `.agents/rules/agent-skills-rules.md` requiring agents to read official Antigravity skill instructions (`https://antigravity.google/docs/skills/`) before creating skills.
  - Standardized the 4-part skill directory structure (`SKILL.md`, `scripts/`, `examples/`, `resources/`) under `.agents/skills/`.
  - Added CLI task `.\forge new-skill <Name> [-Description "..."]` in `forge.ps1` for rapid, compliant skill scaffolding.
- **Modal Confirmation Dialog & Auto-Dismiss Notifications**:
  - Replaced inline warning infobars in `ToolHeaderControl` with an official modal popup `ContentDialog` featuring warning badges, message cards, and theme-synchronized styling.
  - Implemented 5-second auto-dismiss timers on Settings status notices, update notifications, and tool success messages.
- **UI/UX Architecture Standardization & Fluent Design System Overhaul**:
  - Standardized semantic tokens (`SpaceInsetMicro-Large`, `ControlCornerRadius`, `CardCornerRadius`) in `SharedStyles.xaml` for consistent visual hierarchy across all controls.
  - Integrated quick Waffle App Launcher (`\uED35`) in `MainWindow.xaml` pane header, allowing direct jumps to any utility module.
  - Upgraded Batch Rename with progressive disclosure overflow flyouts and a primary action `SplitButton` for instant execution and undo.
  - Added cryptographic digest export options to Checksum card and interactive category filters on Dashboard.
- **Desktop Window Startup Centering & Responsive Layout Overhaul**:
  - Implemented startup window centering in `MainWindow.xaml.cs` via `DisplayArea.GetFromWindowId`, accounting for multi-monitor setups, taskbars, and DPI scaling.
  - Tuned adaptive thresholds and narrow-state visual layouts (< 720px) across all modular utility pages.
- **Production-Grade Application Update Architecture & Settings Integration**:
  - Implemented decoupled contract `IUpdateService` supporting SemVer 2.0.0 checks, streaming downloads, SHA-256 verification, and safe installer launching.
  - Built rich update preferences and real-time update card in `SettingsPage.xaml` with download throughput indicators and release notes previews.
- **Batch Folder Creator UX & Architecture Overhaul**:
  - Smart Import modal dialog supporting Excel (`.xlsx`), CSV, TSV, and plain text.
  - Numbered Series generator, directory tree diagram generation, and ASCII preview switcher.

### Changed
- **Modernized `package.bat` Visual CLI & English Localization**:
  - Upgraded `package.bat` with native ANSI terminal color formatting, structured status badges, and English messaging.
  - Added real-time .NET SDK and Inno Setup 6 compiler detection, post-build binary verification, and installer size reporting.
- **Batch Folder & Lucky Wheel Layout Refactoring**:
  - Streamlined `BatchFolderPage.xaml` card hierarchy and grouped categorized actions.
  - Re-architected `LuckyWheelPage.xaml` layout to eliminate text clipping, layout shift, and viewport overflow.
- **Unified Build Output & Release Deliverable Architecture**:
  - Consolidated all published application binaries (`release/publish/win-x64`) and packaging distribution artifacts (`release/installer/`, `release/checksums.txt`) into a unified `release/` root directory.
  - Eliminated the redundant root `artifacts/` directory and updated `forge.ps1`, `package.bat`, `installer/OmniForge.iss`, and deployment automation scripts to target `release/publish/`.
  - Comprehensively updated and modernized `README.md` to showcase all 7 utility modules, 17 AI agent skills, the consolidated `release/` distribution pipeline, and 143 passing test suites.

### Removed
- **Redundant Global Usings & Bridge Classes**:
  - Removed redundant alias files `src/OmniForge.App/Modules/BatchFolder/FolderParser.cs` and `TokenEvaluator.cs`, using canonical `OmniForge.Core.Modules.FolderCreator` directly.
  - Removed obsolete `src/OmniForge.Core/Modules/BatchOps/NamespaceForwarding.cs` as contracts are already imported across all batch operations.
  - Removed unused wrapper `src/OmniForge.Services/AppSettingsService.cs` and its redundant registration in DI, unifying under `ISettingsService`.

### Fixed
- **Settings Nested ScrollViewer & Win2D Lifecycle Idempotency**:
  - Removed nested `<ScrollViewer>` in `SettingsPage.xaml` Release Notes expander to enforce zero double-scroll.
  - Added idempotent cleanup guard in `LuckyWheelPage.xaml.cs` so `OnNavigatedFrom`, `Unloaded`, and `Dispose()` never double-release Win2D resources.
  - Updated `DashboardToolItemViewModel`, `DashboardHistoryItemViewModel`, and `LogEntryViewModel` to inherit from `ObservableObject`.
- **Startup Module Activation Error Banner Race Condition**:
  - Fixed startup race condition where `MainWindowViewModel` attempted to restore and navigate to the initial module inside its constructor before `NavigationService` was initialized with the host WinUI 3 `Frame`.
  - Moved initial module selection restoration to an explicit `RestoreInitialSelectionAsync` invocation in `MainWindow.xaml.cs` after `navService.Initialize(ContentFrame)` is complete.
  - Wrapped UI property updates and navigation execution in `IDispatcherService.TryEnqueue` to prevent cross-thread COM exceptions, and injected structured logging for diagnosis.
- **WinUI 3 Unpackaged Publish XAML Resources & PRI Missing Bug**:
  - Fixed startup crash (`0xc000027b`, `XamlParseException: Cannot locate resource from 'ms-appx:///Views/MainWindow.xaml'`) in installed Inno Setup builds.
  - Added MSBuild target `CopyWinUIResourcesToPublishDir` in `OmniForge.App.csproj` to automatically bundle compiled `.xbf` binaries and `resources.pri` / `OmniForge.App.pri` into the publish directory.
  - Enhanced `forge.ps1` with a unified `package` command that builds, publishes, and compiles Inno Setup installers to `release/installer/`.
- **Dark/Light Mode Theme Synchronization & Mica Contrast**:
  - Fixed DWM Immersive Dark Mode synchronization (`DwmSetWindowAttribute`), preventing black-on-black sidebar text and caption button glitches.
  - Added fallback backgrounds for `RootGrid` when Mica is disabled or unsupported.
- **Confirmation Dialog Message Synchronization**:
  - Fixed race condition in `ToolHeaderControl.xaml.cs` where confirmation dialogs opened before message text was populated.
- **Crash Resilience & Forbidden `async void` Elimination**:
  - Replaced unprotected `async void` property-changed handlers in `SettingsViewModel` with fault-isolated `RunSafeAsync` wrappers.
  - Fixed UI-thread synchronous file I/O in `BatchRenameViewModel` by offloading scanning to `Task.Run`.
- **Case-Only Batch Rename Collision Detection**:
  - Resolved NTFS case-insensitive collision false-positives during case-only renames (`BatchRenameEngine.BuildPreview`).
- **Build Infrastructure & MSB3026 File Lock Elimination**:
  - Added `KillLockingProcessesBeforeBuild` to terminate lingering `Microsoft.UI.Xaml.Markup.Compiler.exe` and `OmniForge.App.exe` before compilation.

### Security
- **XML Entity Expansion (XXE / Billion Laughs) & Zip Bomb Defense**:
  - Added `SecurityGuard.CreateSafeXmlReaderSettings` enforcing `DtdProcessing = Prohibit`, `MaxCharactersFromEntities = 1024`, and document size caps.
  - Hardened `TextPayloadEngine`, `FolderParser`, and `LuckyWheelCatalog` against malicious payloads and zip bombs.
- **Multi-Segment Path & Reserved Device Name Hardening**:
  - Enhanced `SecurityGuard.ValidateSafePath` to inspect all path segments against reserved Windows device names (`CON`, `PRN`, `AUX`, `NUL`, etc.) and path traversal attempts.
