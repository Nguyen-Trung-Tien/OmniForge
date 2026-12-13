# 03 — Database & Local Storage Schema

> **Topology:** `LOCAL_EMBEDDED`  
> **Transactional Engine:** `Microsoft.Data.Sqlite` + `SQLitePCLRaw.bundle_e_sqlite3` (WAL Mode)  
> **Lightweight Config:** `%LocalAppData%\OmniForge\settings.json` (`schemaVersion`)

---

## 1. Storage Separation Policy

| Store | Location | Purpose |
| :--- | :--- | :--- |
| **SQLite WAL (`omniforge.db`)** | `%LocalAppData%\OmniForge\data\omniforge.db` | (1) Undo Journals (`BatchRename`, `BatchFolder`), (2) Tool Presets & History (`Regex`, `LuckyWheel`, `Checksum`), (3) `task_history` & append-only `audit_logs`. |
| **JSON (`settings.json`)** | `%LocalAppData%\OmniForge\settings.json` | Lightweight user preferences (Theme, Language, Window bounds, Update channel, Telemetry toggle). |

---

## 2. SQLite WAL Entity-Relationship Diagram

```mermaid
erDiagram
    undo_journals ||--|{ undo_entries : "contains"
    undo_journals {
        TEXT id PK "GUID"
        TEXT module_id "BatchRename | BatchFolder"
        TEXT summary "Display summary"
        TEXT status "Committed | RolledBack | PartialRollback"
        TEXT created_utc "ISO-8601 UTC"
        TEXT rolled_back_utc "Nullable ISO-8601 UTC"
    }
    undo_entries {
        INTEGER id PK "AUTOINCREMENT"
        TEXT journal_id FK
        INTEGER seq_order "Execution order"
        TEXT op_type "Rename | CreateDir"
        TEXT source_path "Original path"
        TEXT target_path "New path"
        TEXT status "Applied | Reverted | Failed"
    }
    tool_presets {
        TEXT id PK "GUID"
        TEXT module_id "BatchRename | LuckyWheel | Checksum | TextInspector"
        TEXT name "Preset name"
        TEXT payload_json "Serialized config"
        INTEGER is_pinned "0 or 1"
        TEXT updated_utc "ISO-8601 UTC"
    }
    task_history {
        TEXT id PK "GUID"
        TEXT module_id
        TEXT correlation_id
        TEXT status "Success | Cancelled | Failed"
        INTEGER items_processed
        INTEGER duration_ms
        TEXT error_code "Nullable ERROR_CODES"
        TEXT created_utc "ISO-8601 UTC"
    }
    audit_logs {
        INTEGER id PK "AUTOINCREMENT"
        TEXT correlation_id
        TEXT module_id
        TEXT action "Execute | Rollback | Migrate | SettingsRecover"
        TEXT detail_json
        TEXT created_utc "ISO-8601 UTC"
    }
```

---

## 3. Production SQLite `PRAGMA` Configuration

Every opened `SqliteConnection` must execute the following initialization pragmas:

```sql
PRAGMA journal_mode = WAL;
PRAGMA synchronous = NORMAL;
PRAGMA foreign_keys = ON;
PRAGMA busy_timeout = 5000;
PRAGMA temp_store = MEMORY;
```

- **WAL Mode** allows concurrent reads (e.g., Dashboard reading `task_history`) while a background worker writes `undo_entries`.
- **`busy_timeout = 5000`** prevents transient `SQLITE_BUSY` errors under rapid UI/worker overlap.

---

## 4. Append-Only Migration & Auto-Backup Protocol

1. **Migration Location:** `database/migrations/` (Tier 2 Create-Only governance: never edit or delete a released `.sql` migration file).
2. **Naming:** `0001_initial_schema.sql`, `0002_<descriptive_name>.sql` tracked in `schema_migrations (version INTEGER PK, checksum TEXT, applied_utc TEXT)`.
3. **Pre-Migration Auto-Backup:** Before applying any pending migration, `SqliteMigrationRunner` copies `omniforge.db` (and `-wal`/`-shm` if present, after `PRAGMA wal_checkpoint(TRUNCATE)`) to `%LocalAppData%\OmniForge\data\backups\omniforge_v{current}_{yyyyMMddHHmmss}.db` (retaining the last 5 backups).
4. **Transaction Wrap:** Each migration runs inside an explicit `BEGIN IMMEDIATE ... COMMIT` transaction; failure rolls back cleanly without corrupting the database.

---

## 5. `settings.json` Schema (`schemaVersion`) & Corruption Recovery

```json
{
  "schemaVersion": 1,
  "general": {
    "language": "vi-VN",
    "theme": "System",
    "confirmBeforeExit": false
  },
  "window": {
    "x": 120,
    "y": 80,
    "width": 1280,
    "height": 800,
    "isMaximized": false
  },
  "updates": {
    "channel": "Stable",
    "autoCheckOnStartup": true
  }
}
```

- **Atomic Write:** Write to `settings.json.tmp`, flush to disk, then `File.Replace` / `File.Move(..., overwrite: true)` to prevent half-written JSON on power loss.
- **Corruption Recovery:** If `JsonSerializer.DeserializeAsync` throws `JsonException` on startup:
  1. Copy the corrupt file to `settings.json.corrupt.{timestamp}.bak`.
  2. Restore clean defaults (`schemaVersion: 1`, `language: "vi-VN"`).
  3. Emit an `audit_logs` / `InfoBar` warning (`IO_SETTINGS_RECOVERED`) so the user knows settings were reset safely.
