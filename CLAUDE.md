# CLAUDE.md — OmniForge Utility Suite Governance

This repository is governed by `.agents/AGENTS.md` and `.agents/rules/`.

## Canonical Rules (Read Before Editing)
- `.agents/rules/00-architecture.md` — 3-layer Clean Architecture (`Core`, `Services`, `App`), `IToolModule`, `NetArchTest`
- `.agents/rules/01-code-standards-threading.md` — `.NET 10 LTS`, `Nullable=enable`, `TreatWarningsAsErrors=true`, async/cancellation, `Result<T, AppError>`
- `.agents/rules/02-desktop-ui-anti-slop.md` — `Modern Minimalism UI` + `MicaAlt` shell only, HEX tokens, `Segoe UI Variable` + `Cascadia Mono`, `tabular-nums`, 0 Emoji, `.resw` i18n (`vi-VN` default)
- `.agents/rules/03-security-permissions.md` — DPAPI, `FileSystemGuard`, `NuGetAudit`, 4-Tier File Permission Matrix
- `.agents/rules/04-git-quality-gates.md` — Conventional Commits and `.\forge verify`

## Verification
Always run `.\forge verify` before completing any code task.
