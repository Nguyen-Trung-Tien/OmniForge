-- =====================================================================
-- OmniForge Utility Suite - Initial SQLite WAL Schema (v1)
-- Matches docs/03-database-storage-schema.md
-- =====================================================================

CREATE TABLE IF NOT EXISTS schema_migrations (
    version INTEGER PRIMARY KEY,
    checksum TEXT NOT NULL,
    applied_utc TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS undo_journals (
    id TEXT PRIMARY KEY,
    module_id TEXT NOT NULL CHECK (module_id IN ('BatchRename', 'BatchFolder')),
    summary TEXT NOT NULL,
    status TEXT NOT NULL CHECK (status IN ('Committed', 'RolledBack', 'PartialRollback')),
    created_utc TEXT NOT NULL,
    rolled_back_utc TEXT NULL
);

CREATE TABLE IF NOT EXISTS undo_entries (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    journal_id TEXT NOT NULL,
    seq_order INTEGER NOT NULL,
    op_type TEXT NOT NULL CHECK (op_type IN ('Rename', 'CreateDir')),
    source_path TEXT NOT NULL,
    target_path TEXT NOT NULL,
    status TEXT NOT NULL CHECK (status IN ('Applied', 'Reverted', 'Failed')),
    FOREIGN KEY (journal_id) REFERENCES undo_journals(id) ON DELETE CASCADE
);

CREATE TABLE IF NOT EXISTS tool_presets (
    id TEXT PRIMARY KEY,
    module_id TEXT NOT NULL CHECK (module_id IN ('BatchRename', 'LuckyWheel', 'Checksum', 'TextInspector')),
    name TEXT NOT NULL,
    payload_json TEXT NOT NULL,
    is_pinned INTEGER NOT NULL DEFAULT 0 CHECK (is_pinned IN (0, 1)),
    updated_utc TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS task_history (
    id TEXT PRIMARY KEY,
    module_id TEXT NOT NULL,
    correlation_id TEXT NOT NULL,
    status TEXT NOT NULL CHECK (status IN ('Success', 'Cancelled', 'Failed')),
    items_processed INTEGER NOT NULL DEFAULT 0,
    duration_ms INTEGER NOT NULL DEFAULT 0,
    error_code TEXT NULL,
    created_utc TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS audit_logs (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    correlation_id TEXT NOT NULL,
    module_id TEXT NOT NULL,
    action TEXT NOT NULL CHECK (action IN ('Execute', 'Rollback', 'Migrate', 'SettingsRecover')),
    detail_json TEXT NOT NULL,
    created_utc TEXT NOT NULL
);

CREATE INDEX IF NOT EXISTS idx_undo_entries_journal_seq
    ON undo_entries (journal_id, seq_order);

CREATE INDEX IF NOT EXISTS idx_tool_presets_module_pinned
    ON tool_presets (module_id, is_pinned DESC, updated_utc DESC);

CREATE INDEX IF NOT EXISTS idx_task_history_module_created
    ON task_history (module_id, created_utc DESC);

CREATE INDEX IF NOT EXISTS idx_audit_logs_correlation_created
    ON audit_logs (correlation_id, created_utc DESC);
