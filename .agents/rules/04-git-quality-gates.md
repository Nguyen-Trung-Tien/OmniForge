# 04 — Git Workflow & Quality Gates

Extends `.agents/rules/testing-rules.md`.

1. **Conventional Commits:** Use `feat:`, `fix:`, `docs:`, `refactor:`, `test:`, `chore:`, `security:` prefixes.
2. **Mandatory Pre-Merge / Pre-Package Gate (`.\forge verify`):**
   - Step 1: Static architecture scan (`.\forge arch` / `check-architecture.ps1`).
   - Step 2: Solution build (`TreatWarningsAsErrors=true`, `NuGetAudit` enabled).
   - Step 3: `dotnet list package --vulnerable --include-transitive` (0 Moderate/High/Critical).
   - Step 4: `i18n:check` (100% key parity between `Strings/vi-VN/Resources.resw`, `Strings/en-US/Resources.resw`, and `ErrorCodes`).
   - Step 5: `dotnet test` (`xUnit` + `NetArchTest`).
3. **Changelog Discipline:** Update `CHANGELOG.md` under `[Unreleased]` for every feature or architectural change without duplicate category headers.
