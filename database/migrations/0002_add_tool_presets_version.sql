-- =====================================================================
-- OmniForge Utility Suite - Add Optimistic Locking Version to Presets
-- =====================================================================

ALTER TABLE tool_presets
    ADD COLUMN version INTEGER NOT NULL DEFAULT 1;
