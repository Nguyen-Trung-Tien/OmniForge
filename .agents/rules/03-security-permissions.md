# 03 — Security, Input Hardening & File Permission Matrix

Extends `.agents/skills/security-and-input-hardening/SKILL.md` and `docs/02-security-privilege-rbac.md`.

1. **Standard User & Input Hardening:**
   - Run under `STANDARD_USER` (`PrivilegesRequired=lowest`).
   - Validate all paths via `FileSystemGuard` (canonicalization, root containment, skip `FileAttributes.ReparsePoint`).
   - Enforce `RegexMatchTimeout` (`<= 250ms`) against ReDoS; disable DTD/external entities on XML parsing.
   - Use 100% parameterized `SqliteCommand` queries and Windows **DPAPI** (`ISecretStorePort`) for any sensitive data.
2. **Supply-Chain (`NuGetAudit` & CPM):**
   - Pin all packages in `Directory.Packages.props`.
   - Enforce `NuGetAuditMode=all`, `NuGetAuditLevel=moderate`, fail on `NU1902;NU1903;NU1904`.
3. **4-Tier File Permission Matrix (Agent Governance):**
   - **Tier 1 (Read/Write):** `src/`, `docs/`, `tests/`, `Strings/`
   - **Tier 2 (Create-Only — Never Edit/Delete Existing):** `database/migrations/`
   - **Tier 3 (Read-Only Without Explicit User Approval):** `.agents/rules/`, `Directory.Build.props`, `Directory.Packages.props`
   - **Tier 4 (Deny-All — Never Read/Write/Log):** `.env*`, `*.pfx`, `*.snk`, private keys, OS credential stores
