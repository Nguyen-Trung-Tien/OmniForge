# ADR-004: Single-Instance Mutex, Crash Isolation & `.resw` i18n

- **Status:** Accepted
- **Date:** 2026-12-13

## Context
Concurrent app launches can corrupt local JSON/SQLite state, unhandled module exceptions can crash `MainWindow`, and `LocalizationService` currently embeds 800+ lines of hardcoded C# string dictionaries instead of standard WinUI 3 `.resw` resources.

## Decision
1. **Single-Instance Mutex:** Enforce `Local\OmniForge.SingleInstance` + WinUI `AppInstance` activation redirection so secondary launches focus the existing window.
2. **Module Crash Isolation & Unified Errors:** Core/Services return `Result<T, AppError>` with canonical `ERROR_CODES` (zero hardcoded UI error strings). `ToolViewModelBase.RunSafeAsync` and shell fault boundaries isolate module errors with `correlationId` and `Retry`.
3. **`.resw` i18n Single Source of Truth:** Migrate strings to `Strings/vi-VN/Resources.resw` (default `vi-VN`) and `Strings/en-US/Resources.resw`, wrapped by `ILocalizationService` with hot-reload and verified by `i18n:check` in `.\forge verify`.

## Consequences
- Eliminates multi-instance file races, prevents silent crashes, and ensures 100% bilingual key parity.
