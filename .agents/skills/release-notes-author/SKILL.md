---
name: release-notes-author
description: >-
  Authors user-facing release notes in docs/releases/v{Version}.md, assigns clear
  project/version titles and codenames, and enforces strict end-user language
  (never exposing internal variable renames, refactors, or class/file names).
  Use whenever preparing a new release, naming a version, or writing release notes.
---

# Release Notes Authoring & Version Naming Skill

Use this skill when creating a new version release, naming a release, or writing user-facing release notes for **OmniForge Utility Suite**.

> [!IMPORTANT]
> This skill complements `changelog-curator`: `CHANGELOG.md` tracks technical/contributor history, whereas `docs/releases/v{Version}.md` is written **exclusively for end users**.

---

## 1. Version Naming & Codename Convention

Every release MUST have a clear, meaningful title that communicates the **primary value to the user**:

```text
v{MAJOR}.{MINOR}.{PATCH} — {User-Value Title}
```

### Naming Guidelines by Release Type
- **Major (`X.0.0`)**: Use an iconic OmniForge craft-themed codename (e.g., *Foundation Forge*, *Anvil*, *Beacon*, *Quench*, *Temper*).
  - Example: `v1.0.0 — Foundation Forge`
- **Minor (`X.Y.0`)**: Use a concise, benefit-driven 2–4 word title (optionally paired with a craft codename).
  - Example: `v1.1.0 — Calm Updates & Smart Search`
- **Patch (`X.Y.Z`, `Z > 0`)**: Focus on reliability and polish.
  - Example: `v1.0.1 — Stability & Polish`

---

## 2. Strict Content Rules (User-First, Zero Internal Noise)

### DO Write (End-User Value)
- **What users can now do**: New tools, buttons, shortcuts, workflows, or export formats.
- **Noticeable experience improvements**: Faster startup, clearer layout, calmer notifications, better theme/language support.
- **User-visible fixes**: Resolved crashes, broken buttons, layout glitches, or incorrect results.

### DO NOT Write (Forbidden Internal Details)
- **Never** mention variable, property, method, class, interface, or file renames.
- **Never** mention internal refactors (e.g., "merged `IServiceA` into `IServiceB`", "moved logic from code-behind to ViewModel").
- **Never** mention dead-code deletions, test project additions, CI pipeline tweaks, or agent/skill metadata.
- **Never** include raw exception types, stack traces, or commit hashes.

---

## 3. Step-by-Step Authoring Workflow

1. **Gather Changes**: Inspect `CHANGELOG.md` (`## [Unreleased]` or target version) and recent user-facing commits.
2. **Filter & Translate**: Discard all internal refactors/renames. Translate every remaining item into plain, friendly language focused on user benefit.
3. **Name the Version**: Choose a version title following Section 1.
4. **Draft from Template**: Copy [release-note-template.md](./resources/release-note-template.md) to `docs/releases/v{Version}.md` and fill in the bilingual (`English` + `Tiếng Việt`) sections. See [v1.0.0-example.md](./examples/v1.0.0-example.md) for reference.
5. **Update Index**: Add a row for the new version in `docs/releases/README.md`.
6. **Verify**: Confirm zero internal symbols/variable names appear anywhere in `docs/releases/v{Version}.md`.
