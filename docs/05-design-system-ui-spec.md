# 05 — Design System & UI/UX Specification

> **Style Pair:** `Modern Minimalism UI` (Backbone) + `Glassmorphism 2.0` (Subtle **Windows 11 MicaAlt** accent on Shell / TitleBar / NavigationRail ONLY).  
> **Strict Rule:** **NO Glassmorphism / Acrylic** on `DataGrid`, `ListView`, `Diff Viewer`, `JSON Editor`, or `Win2D Canvas` — use solid opaque surfaces (`Surface L1` / `L2`) to guarantee `60+ FPS` and **WCAG AA** contrast.

---

## 1. Locked Color Palette (HEX Tokens)

| Semantic Token | Light Mode | Dark Mode | Window Inactive | Usage |
| :--- | :--- | :--- | :--- | :--- |
| `CanvasBackground` | `#F3F3F3` | `#202020` | Light `#ECECEC` / Dark `#1C1C1C` | Page canvas & shell backdrop fallback |
| `SurfaceL1` | `#FBFBFB` | `#272727` | Same as Theme | Primary cards, SplitView left config pane |
| `SurfaceL2` | `#FFFFFF` | `#2E2E2E` | Same as Theme | Elevated panels, DataGrid, JSON/Diff editors |
| `BorderSubtle` | `#E5E5E5` (`1px`) | `#383838` (`1px`) | Same as Theme | Card borders, SplitView dividers |
| `TextPrimary` | `#1A1A1A` | `#F3F3F3` | Dimmed 70% | Primary headings, body, table cells |
| `TextSecondary` | `#5C5C5C` | `#A6A6A6` | Dimmed 55% | Captions, metadata, timestamps |
| `BrandAccent` | `#0067C0` | `#4CC2FF` | System Neutral | Primary CTAs, active nav indicator, focus ring |

---

## 2. Typography & Tabular Numerals

- **UI Font:** `Segoe UI Variable` (crisp Vietnamese diacritics across `100%–200%` DPI).
- **Monospace Font:** `Cascadia Mono` (Hash digests, Regex patterns, JSON/XML/JWT payloads, Diff views, Logs).
- **Tabular Numerals:** `Typography.NumeralAlignment="Tabular"` (`tabular-nums`) is **mandatory** for all file sizes, counts, percentages, durations, and checksums.

---

## 3. Spatial Architecture & Asymmetric Layouts

- **Custom TitleBar:** `ExtendsContentIntoTitleBar = true`, height `48px`, drag region + app icon + title + `Ctrl+K` Command Palette pill + active window state dimming (`#ECECEC` / `#1C1C1C`).
- **Dashboard Bento Grid (12-Column Asymmetric):**
  - **Left 8 Columns:** Hero Quick-Launch grid + Recent Jobs (`task_history`).
  - **Right 4 Columns:** System Telemetry + Quick Hash Dropzone.
- **Tool Pages SplitView (`35 / 65`):**
  - **Left 35% (`SurfaceL1`):** Configuration, rules, algorithm toggles, action buttons.
  - **Right 65% (`SurfaceL2`):** Live Preview, Diff grid, TreeView, or Win2D Canvas.

---

## 4. Anti-Slop, Ergonomics & Motion

1. **Zero Emoji Policy:** `0` Unicode emojis anywhere in XAML, C#, or `.resw` strings. Use **100% Fluent System Icons** (`FontIcon` with `Segoe Fluent Icons`).
2. **Anti-Double-Scroll:** Never nest a `ScrollViewer` inside another vertical `ScrollViewer`. Only the inner data pane (List/Grid/Editor) scrolls. Zero horizontal overflow at all supported breakpoints.
3. **UI Virtualization:** Any list/grid capable of exceeding `50` items (`BatchRename`, `FileTools`, `Logs & Diagnostics`, `Checksum`) must use `ListView`/`ItemsRepeater` with `ItemsStackPanel` virtualization + `BulkObservableCollection<T>`.
4. **Motion Discipline:** Transitions `150ms–250ms` (`CubicBezierEaseOut`). Must query `UISettings.AnimationsEnabled` and skip/minimize animations when OS Reduce Motion is enabled.
5. **Multi-Monitor Window Restore:** Clamp saved `(X, Y, Width, Height)` against `DisplayArea.FindAll()` work areas; if off-screen, center on primary `DisplayArea`.

---

## 5. Five Mandatory UI States

Every data-driven page must explicitly implement:
1. **Skeleton / Loading:** Shimmer or `ProgressRing` placeholder without layout shift.
2. **Empty State:** `EmptyStateControl` with Fluent Icon, localized title/description, and primary CTA.
3. **Filtered Empty State:** Distinct message when search/filter yields 0 matches + "Clear Filter" button.
4. **Error State:** `InfoBar` (`Severity="Error"`) showing localized `AppError`, `correlationId`, "View Details", and **Retry** (when `IsTransient`).
5. **Active Progress + Cancel:** Determinate `ProgressBar`, item counter (`tabular-nums`), and non-blocking **Cancel** button.

---

## 6. Global Keyboard Shortcuts

| Shortcut | Action | Scope |
| :--- | :--- | :--- |
| `Ctrl+K` | Open Command Palette | Global |
| `Ctrl+S` | Save current preset / Settings | Active Tool / Settings |
| `Ctrl+,` | Navigate to Settings | Global |
| `F5` | Refresh / Re-run preview or scan | Active Tool / Logs |
| `Esc` | Cancel active operation or close dialog/palette | Global |
