---
name: db-migration-safe
description: Enforces append-only SQLite WAL migrations, production PRAGMAs, parameterized queries, and pre-migration auto-backups for OmniForge. Activate when creating or reviewing SQLite schema migrations or data access code.
---

# Safe SQLite WAL Migration Workflow

## Mandatory Rules
1. **Append-Only Migrations:** Place new SQL files in `database/migrations/` named `NNNN_<name>.sql`. Never modify or delete an already-applied migration file (Tier 2 Create-Only).
2. **Pre-Migration Backup:** Always checkpoint WAL (`PRAGMA wal_checkpoint(TRUNCATE);`) and copy `omniforge.db` to `%LocalAppData%\OmniForge\data\backups\` before applying pending migrations.
3. **Production PRAGMAs:** Every connection must set `journal_mode=WAL`, `synchronous=NORMAL`, `foreign_keys=ON`, `busy_timeout=5000`.
4. **Parameterized Queries:** Zero string interpolation in SQL.

See `resources/pragmas.sql` and `examples/migration_template.sql`.
