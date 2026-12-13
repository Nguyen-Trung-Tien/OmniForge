# ADR-003: Hybrid Storage — SQLite WAL & Versioned JSON Settings

- **Status:** Accepted
- **Date:** 2026-12-13

## Context
`LocalSettingsService` currently persists flat JSON without a `schemaVersion` or corruption recovery, and OmniForge lacks ACID transactional persistence for Undo Journals, tool presets, and audit/task history.

## Decision
Adopt a **hybrid `LOCAL_EMBEDDED` storage architecture**:
1. **SQLite WAL (`Microsoft.Data.Sqlite` + `SQLitePCLRaw.bundle_e_sqlite3`)** at `%LocalAppData%\OmniForge\data\omniforge.db` strictly for:
   - Undo Journals (`undo_journals`, `undo_entries`)
   - Tool Presets & History (`tool_presets`)
   - Task & Audit History (`task_history`, append-only `audit_logs`)
   Configured with `journal_mode=WAL`, `synchronous=NORMAL`, `foreign_keys=ON`, `busy_timeout=5000`, and append-only migrations (`database/migrations/`) with automatic pre-migration `.db` backups.
2. **JSON (`settings.json`)** retained for lightweight user preferences, upgraded with `schemaVersion`, atomic temp-file replacement, and automatic `.corrupt.{timestamp}.bak` backup + default recovery on `JsonException`.

## Consequences
- Transactional safety for destructive file-system operations without burdening simple UI preferences with database queries.
