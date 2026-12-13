# 01 — Code Standards, Async Threading & Lifecycle

Extends `.agents/rules/async-io-rules.md` and `.agents/rules/clean-code-rules.md`.

1. **Compiler Strictness:** `<Nullable>enable</Nullable>`, `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`, `<AnalysisLevel>latest-recommended</AnalysisLevel>`.
2. **Zero Blocking Calls:** Never call `.Result`, `.Wait()`, `.GetAwaiter().GetResult()`, `Thread.Sleep`, or synchronous `File.*` / `Directory.*` methods in `OmniForge.App` or `OmniForge.Services`.
3. **Mandatory Cancellation:** Every async method must accept `CancellationToken cancellationToken = default` and propagate it to all I/O, SQLite, and `Task.Run` calls.
4. **Memory & Resource Lifecycle:**
   - Use `ArrayPool<byte>.Shared` for streaming/hashing buffers (`StreamHashEngine`).
   - Use `BulkObservableCollection<T>` for batch UI updates.
   - ViewModels owning `CancellationTokenSource`, timers, or streams must implement `IDisposable`. Win2D `CanvasControl` resources must be released on `Unloaded`.
5. **Unified Errors:** Return `Result<T, AppError>` with `ErrorCodes` mapped 1-to-1 to `.resw` keys. Never return hardcoded UI error strings from `Core` or `Services`.
