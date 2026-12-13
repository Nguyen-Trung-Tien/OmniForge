using OmniForge.Core.Models;

namespace OmniForge.Core.Contracts;

/// <summary>
/// Service contract providing strongly typed application configuration, theme preferences,
/// and window placement persistence.
/// </summary>
public interface ISettingsService
{
    /// <summary>
    /// Raised when a setting value is modified.
    /// </summary>
    event EventHandler<string>? SettingChanged;

    /// <summary>
    /// Retrieves a setting by key or returns <paramref name="defaultValue"/> if not found.
    /// </summary>
    Task<T> GetSettingAsync<T>(string key, T defaultValue, CancellationToken cancellationToken = default);

    /// <summary>
    /// Persists a setting value by key.
    /// </summary>
    Task SetSettingAsync<T>(string key, T value, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the user's selected application theme ("Light", "Dark", or "Default").
    /// </summary>
    Task<string> GetThemeAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Persists the user's selected application theme.
    /// </summary>
    Task SetThemeAsync(string theme, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the identifier of the last opened utility module.
    /// </summary>
    Task<string?> GetLastOpenedModuleAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Persists the identifier of the last opened utility module.
    /// </summary>
    Task SetLastOpenedModuleAsync(string moduleId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the persisted window placement (X, Y, Width, Height, IsMaximized), or null if not yet saved.
    /// </summary>
    Task<WindowPlacement?> GetWindowPlacementAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Persists the main window placement for multi-monitor restore.
    /// </summary>
    Task SetWindowPlacementAsync(WindowPlacement placement, CancellationToken cancellationToken = default);
}

