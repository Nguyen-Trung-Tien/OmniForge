namespace OmniForge.Core.Contracts;

/// <summary>
/// Enforces single-instance application execution synchronized with the installer mutex
/// and supports clean handoff during auto-update.
/// </summary>
public interface ISingleInstanceService : IDisposable
{
    /// <summary>
    /// Gets a value indicating whether the current process owns the primary instance mutex.
    /// </summary>
    bool IsPrimaryInstance { get; }

    /// <summary>
    /// Attempts to acquire the global single-instance mutex.
    /// </summary>
    /// <returns><c>true</c> if this process is the primary instance; <c>false</c> if another instance is already running.</returns>
    bool TryAcquire();

    /// <summary>
    /// Attempts to bring the existing primary instance window to the foreground.
    /// </summary>
    /// <returns><c>true</c> if an existing window handle was found and activated; otherwise <c>false</c>.</returns>
    bool ActivateExistingInstance();

    /// <summary>
    /// Releases the single-instance mutex cleanly so an external installer (e.g. Inno Setup) can proceed without lock contention.
    /// </summary>
    void ReleaseMutexForUpdate();
}
