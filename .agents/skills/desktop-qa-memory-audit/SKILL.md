---
name: desktop-qa-memory-audit
description: Audits WinUI 3 pages and ViewModels for UI virtualization (>50 items), anti-double-scroll, Win2D resource cleanup, IDisposable handles, and 5 UI states. Activate before Phase releases or performance reviews.
---

# Desktop QA & Memory Lifecycle Audit

## Audit Checklist
1. **No Blocking UI Calls:** Verify zero `.Result`, `.Wait()`, `Thread.Sleep`, or sync `File.*` in `OmniForge.App` / `OmniForge.Services`.
2. **UI Virtualization:** Lists `> 50` items use `ListView`/`ItemsRepeater` with virtualization + `BulkObservableCollection<T>`.
3. **Anti-Double-Scroll:** No nested vertical `ScrollViewer`s; zero horizontal overflow across Compact/Medium/Expanded breakpoints.
4. **Memory & Handles:** `IDisposable` implemented for `CancellationTokenSource`/streams; Win2D `CanvasControl` cleaned up on `Unloaded`.
5. **5 UI States & Design Tokens:** Skeleton, Empty, Filtered Empty, Error (`correlationId` + Retry), Active Progress (+ Cancel); 0 Emoji; `MicaAlt` shell only.

See `resources/qa-checklist.md` and `examples/win2d_cleanup.cs`.
