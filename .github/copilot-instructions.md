# GitHub Copilot Instructions — OmniForge Utility Suite

Follow `.agents/AGENTS.md` and all rules under `.agents/rules/`:
1. `.agents/rules/00-architecture.md` — 3-layer Clean Architecture (`OmniForge.Core`, `OmniForge.Services`, `OmniForge.App`), zero code-behind logic.
2. `.agents/rules/01-code-standards-threading.md` — Async non-blocking I/O, `CancellationToken` propagation, `Result<T, AppError>` with `ErrorCodes`.
3. `.agents/rules/02-desktop-ui-anti-slop.md` — `MicaAlt` shell only, solid data/canvas surfaces, `Cascadia Mono` + `tabular-nums`, 0 Emoji, `.resw` (`vi-VN` default / `en-US`).
4. `.agents/rules/03-security-permissions.md` — `FileSystemGuard`, DPAPI, parameterized SQLite, `NuGetAudit`, 4-Tier File Permission Matrix.
5. `.agents/rules/04-git-quality-gates.md` — Run `.\forge verify` for all changes.
