# 02 — Desktop UI, Anti-Slop & Design System

Extends `.agents/rules/winui3-rules.md` and `docs/05-design-system-ui-spec.md`.

1. **Style & Backdrop:** `Modern Minimalism UI` + `MicaAlt` on Shell/TitleBar/NavigationRail only. **Never** apply Glassmorphism/Acrylic to `DataGrid`, `Diff Viewer`, `JSON Editor`, or `Win2D Canvas` (solid `#FBFBFB`/`#FFFFFF` Light, `#272727`/`#2E2E2E` Dark).
2. **Typography:** `Segoe UI Variable` for UI (`vi-VN` / `en-US`) and `Cascadia Mono` for Hash, Regex, JSON/JWT, Diff, and Logs. Always set `Typography.NumeralAlignment="Tabular"` (`tabular-nums`) for numbers/sizes/hashes.
3. **Zero Emoji Policy:** `0` Unicode emojis in XAML, C#, or `.resw`. Use 100% `Segoe Fluent Icons`.
4. **Anti-Double-Scroll & Virtualization:** Never nest vertical `ScrollViewer`s. Zero horizontal overflow. Mandatory UI Virtualization for lists `> 50` items.
5. **5 UI States & Ergonomics:** Every data view implements Skeleton, Empty, Filtered Empty, Error (`correlationId` + Retry), and Active Progress (+ Cancel). Respect OS Reduce Motion (`150–250ms`) and clamp restored multi-monitor window bounds.
6. **i18n:** All user-facing strings live in `Strings/vi-VN/Resources.resw` (default `vi-VN`) and `Strings/en-US/Resources.resw`.
7. **Non-Negative Notification & Update Fallback UX:**
   - **Calm, Constructive Tone:** Never surface harsh red `Error` banners/toasts for recoverable external failures (e.g., offline update checks, rate limits, download interruptions). Use `Informational` (or `Warning` for integrity mismatches) with actionable recovery guidance.
   - **Silent Background Checks:** Startup or background update checks must fail silently when offline or unreachable; only notify the user when an actionable update is available.
   - **Actionable Fallback:** When in-app update download fails, preserve update metadata and present a clear **"Open Release Page"** action (`ReleasePageUrl` / `html_url`) alongside Retry, plus a **Release Modal** (`ContentDialog`) for release notes.
   - **Toast Discipline:** Deduplicate identical active toasts via `DeduplicationKey` and attach action buttons to `InfoBar.ActionButton` when user follow-up is helpful.
