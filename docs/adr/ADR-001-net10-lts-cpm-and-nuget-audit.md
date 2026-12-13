# ADR-001: .NET 10 LTS Upgrade, Central Package Management & NuGetAudit

- **Status:** Accepted
- **Date:** 2026-12-13

## Context
OmniForge currently targets `.NET 9` (`global.json` `9.0.100`, `net9.0` / `net9.0-windows10.0.26100.0`). While `Directory.Packages.props` (CPM) is enabled, `Directory.Build.props` does not enforce `NuGetAudit`, leaving transitive dependencies unchecked during builds. Additionally, `IUpdateService` needs a deterministic, zero-server distribution & verification model (`INFRA_MODE: NONE`).

## Decision
1. Upgrade all projects and `global.json` to **`.NET 10 LTS`**.
2. Enforce **Central Package Management** (`Directory.Packages.props`) for all dependencies, including `Microsoft.Data.Sqlite` and `SQLitePCLRaw.bundle_e_sqlite3`.
3. Enable **`NuGetAudit`** in `Directory.Build.props` (`NuGetAuditMode=all`, `NuGetAuditLevel=moderate`, `WarningsAsErrors` including `NU1902;NU1903;NU1904`) and integrate `dotnet list package --vulnerable --include-transitive` into `.\forge verify`.
4. Retain **Self-Contained + Inno Setup 6** (`release/`) with `PublishTrimmed=False` and `PublishReadyToRun=True`. `IUpdateService` will query read-only HTTPS GitHub Releases / `release-manifest.json`, compare `SemanticVersion`, and verify **SHA-256** against `release/checksums.txt` before launching the installer.

## Consequences
- Long-term support stability on `.NET 10 LTS` and automated supply-chain vulnerability blocking.
- Requires keeping `Directory.Packages.props` updated when security advisories are published.
