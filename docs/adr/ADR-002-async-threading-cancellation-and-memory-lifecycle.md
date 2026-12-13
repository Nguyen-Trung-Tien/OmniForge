# ADR-002: Async Threading, Cancellation & Memory Lifecycle

- **Status:** Accepted
- **Date:** 2026-12-13

## Context
Desktop utility suites frequently suffer UI thread freezes, `IDisposable` handle leaks, LOH allocations during large file hashing, and Win2D `CanvasControl` resource leaks when navigating between pages.

## Decision
1. **Zero Blocking UI Calls:** Prohibit `.Result`, `.Wait()`, `Thread.Sleep`, and synchronous `File.*` / `Directory.*` APIs across `OmniForge.App` and `OmniForge.Services` (enforced by `.\forge arch`).
2. **Mandatory Cancellation:** Every async service/engine method accepts `CancellationToken cancellationToken = default` and propagates it to all I/O and SQLite calls.
3. **Zero-LOH Streaming & Virtualization:** Use `ArrayPool<byte>.Shared` for hashing/I/O streams, `BulkObservableCollection<T>` for batch updates, and UI virtualization for lists `> 50` items.
4. **Deterministic Disposal:** ViewModels owning `CancellationTokenSource`, streams, or timers implement `IDisposable`; Win2D pages explicitly clean up `CanvasControl` resources on `Unloaded`.

## Consequences
- Guarantees `60+ FPS` UI responsiveness and bounded memory footprint on `1GB+` files and `10,000+` item lists.
