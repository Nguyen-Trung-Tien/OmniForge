# 06 — Page-by-Page Blueprint

> **Responsive Breakpoints:**
> - **Compact (`< 640px`):** `NavigationView` Overlay/Minimal; Bento & SplitView stack vertically.
> - **Medium (`640px–1007px`):** `NavigationView` Compact rail (`48px`); SplitView `40/60` or stacked on narrow panes.
> - **Expanded (`>= 1008px`):** `NavigationView` Expanded (`240px`–`280px`); Bento `8/4`; Tool SplitView `35/65`.

---

## 1. `DashboardPage`
- **Layout:** Asymmetric Bento (`8 cols` Hero Quick-Launch + Recent Jobs | `4 cols` System Telemetry + Quick Hash Dropzone).
- **5 UI States:** Skeleton on initial `task_history` load; Empty ("No recent jobs yet" + Launch CTA); Error (`InfoBar` + Retry if SQLite busy); Active Progress on Quick Hash Dropzone.
- **Dialogs:** None (navigates directly or launches Quick Hash).

## 2. `BatchRenamePage` (`35/65` SplitView)
- **Left (35%):** Folder/file picker, Rule stack (`Replace`, `ChangeCase`, `Numbering`, `PrefixSuffix`, `Regex`), Preset selector (SQLite), **Apply** & **Undo Last** buttons.
- **Right (65%):** Virtualized Live Preview Diff (`Original` → `New Name` + Collision badge).
- **5 UI States:** Empty ("Drop files or pick folder"); Filtered Empty ("No files match filter"); Error (`REGEX_TIMEOUT`, `VALIDATION_COLLISION`, `IO_FILE_LOCKED` + `correlationId`); Active Progress + Cancel.
- **Guards:** `ConfirmDialog` before executing `> 50` renames or overwrites; Dirty State Guard when unsaved rule edits exist.

## 3. `ChecksumPage` (`35/65` SplitView)
- **Left (35%):** Algorithm checkboxes (`MD5`, `SHA-1`, `SHA-256`, `SHA-384`, `SHA-512`), Expected Digest input, Copy/Export actions.
- **Right (65%):** Drag-and-drop file queue + virtualized hash results (`Cascadia Mono`, `tabular-nums`) + Match/Mismatch badge.
- **5 UI States:** Empty dropzone; Error (`IO_FILE_NOT_FOUND`, `VALIDATION_INVALID_HASH`); Active Progress (per-file MB/s + Cancel).

## 4. `TextInspectorPage` (`35/65` SplitView)
- **Left (35%):** Mode selector (`JSON`, `XML`, `Base64`, `URL`, `JWT`, `Diff`), Indent/Minify options, Load Preset.
- **Right (65%):** Solid `SurfaceL2` `Cascadia Mono` editor/viewer + line-by-line diff pane.
- **5 UI States:** Empty prompt; Error (`VALIDATION_INVALID_JSON_XML` with line/col); Active Progress for `> 1MB` payloads.
- **Guards:** Dirty State Guard if modified unsaved preset.

## 5. `BatchFolderPage` (`35/65` SplitView)
- **Left (35%):** Template editor (`FolderParser` syntax + tokens), Target root picker, Preset selector, **Create** & **Undo Last**.
- **Right (65%):** Live `TreeView` preview (`FolderPreviewNode`).
- **5 UI States:** Empty template; Error (`OS_PERM_TRAVERSAL_BLOCKED`, `OS_PERM_DENIED`); Active Progress + Cancel.
- **Guards:** `ConfirmDialog` before creating folders on disk; Dirty State Guard on unsaved template edits.

## 6. `LuckyWheelPage` (`35/65` SplitView)
- **Left (35%):** Weighted item list, Palette selector, Spin button, Preset save/load (SQLite).
- **Right (65%):** Solid `SurfaceL2` `Win2D` `CanvasControl` wheel + Winner History list.
- **5 UI States:** Empty (`< 2` items CTA); Error (`VALIDATION_INVALID_WEIGHTS`); Active Spin (respects OS Reduce Motion).
- **Dialogs:** `LuckyWheelWinnerDialog` on spin completion; Dirty State Guard on unsaved weights.

## 7. `FileToolsPage` (`35/65` SplitView)
- **Left (35%):** Mode (`Disk Analyzer` / `Duplicate Finder`), Root folder picker, Scan options, Cancel.
- **Right (65%):** Virtualized tree/list (`> 10,000` items) with `tabular-nums` sizes.
- **5 UI States:** Empty; Filtered Empty; Error (`OS_PERM_DENIED` summary); Active Progress + Cancel.

## 8. `SettingsPage` & `About / Updates`
- **Sections:** General (`vi-VN` / `en-US` live switch, Theme), Updates (`IUpdateService` state machine: `Idle` → `Checking` → `UpToDate`/`Available` → `Downloading` → `Verifying` → `ReadyToInstall` → `Error`), Storage & Backup (`settings.json` `schemaVersion`, DB path), About.
- **Updates UI & 5 States:**
  - **Skeleton:** Shimmer while checking manifest.
  - **UpToDate / Empty:** Current SemVer badge + "Check for Updates" CTA.
  - **Available:** Release notes / Changelog viewer + "Download Update" CTA.
  - **Active Progress (`Downloading` / `Verifying`):** Determinate `ProgressBar` (`tabular-nums` % and MB/s) + **Cancel** button.
  - **ReadyToInstall:** Dedicated **"Install & Restart"** (`Cài đặt & Khởi động lại`) CTA; triggers Active-Job/Dirty-State `ConfirmDialog` before clean handoff.
  - **Error:** `InfoBar` with `correlationId`, **Retry**, and **Manual Download** fallback link when network/UAC permissions fail.
- **Guards:** Dirty State Guard if pending settings changes are unapplied.

## 9. `LogsDiagnosticsPage` (New)
- **Layout:** Top filter bar (Severity, Search, `correlationId`) + Virtualized log/audit viewer (`Cascadia Mono`) + Export Diagnostic Bundle button.
- **5 UI States:** Skeleton, Empty, Filtered Empty, Error, Active Export.
