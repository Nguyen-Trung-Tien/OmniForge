---
name: i18n-sync
description: Maintains 100% key parity between Strings/vi-VN/Resources.resw (default), Strings/en-US/Resources.resw, and Core ErrorCodes. Activate when adding UI strings, error codes, or running i18n:check.
---

# i18n `.resw` Synchronization Workflow

## Mandatory Rules
1. **Single Source of Truth:** All user-facing strings live in `Strings/vi-VN/Resources.resw` (default `vi-VN`) and `Strings/en-US/Resources.resw`.
2. **1-to-1 Error Mapping:** Every `ErrorCodes` constant in `OmniForge.Core` must have a matching `Error_<CODE>` key in both `.resw` files.
3. **Zero Emoji:** Never include Unicode emojis in `.resw` values.
4. **Parity Gate:** Run `scripts/check_i18n_parity.ps1` (integrated into `.\forge verify` as `i18n:check`).
