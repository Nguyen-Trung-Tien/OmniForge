using OmniForge.Core.Contracts;
using OmniForge.Core.Models;

namespace OmniForge.Services;

/// <summary>
/// Production settings service implementing <see cref="ISettingsService"/>,
/// backed by persistent JSON storage in %LocalAppData%/OmniForge/settings.json.
/// </summary>
public sealed class SettingsService : ISettingsService
{
    public const string ThemeSettingKey = "Theme";
    public const string LastOpenedModuleKey = "LastOpenedModule";
    public const string WindowPlacementKey = "Window.Placement";

    private readonly ILocalSettingsService _localSettings;

    public event EventHandler<string>? SettingChanged;

    public SettingsService(ILocalSettingsService localSettings)
    {
        _localSettings = localSettings ?? throw new ArgumentNullException(nameof(localSettings));
        _localSettings.SettingChanged += OnInnerSettingChanged;
    }

    public Task<T> GetSettingAsync<T>(string key, T defaultValue, CancellationToken cancellationToken = default)
    {
        return _localSettings.ReadSettingAsync(key, defaultValue, cancellationToken);
    }

    public Task SetSettingAsync<T>(string key, T value, CancellationToken cancellationToken = default)
    {
        return _localSettings.SaveSettingAsync(key, value, cancellationToken);
    }

    public Task<string> GetThemeAsync(CancellationToken cancellationToken = default)
    {
        return _localSettings.ReadSettingAsync(ThemeSettingKey, "Default", cancellationToken);
    }

    public Task SetThemeAsync(string theme, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(theme);
        return _localSettings.SaveSettingAsync(ThemeSettingKey, theme, cancellationToken);
    }

    public Task<string?> GetLastOpenedModuleAsync(CancellationToken cancellationToken = default)
    {
        return _localSettings.ReadSettingAsync<string?>(LastOpenedModuleKey, null, cancellationToken);
    }

    public Task SetLastOpenedModuleAsync(string moduleId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(moduleId);
        return _localSettings.SaveSettingAsync(LastOpenedModuleKey, moduleId, cancellationToken);
    }

    public Task<WindowPlacement?> GetWindowPlacementAsync(CancellationToken cancellationToken = default)
    {
        return _localSettings.ReadSettingAsync<WindowPlacement?>(WindowPlacementKey, null, cancellationToken);
    }

    public async Task SetWindowPlacementAsync(WindowPlacement placement, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(placement);
        if (placement.Width >= 300 && placement.Height >= 200)
        {
            await _localSettings.SaveSettingAsync(WindowPlacementKey, placement, cancellationToken).ConfigureAwait(false);
        }
    }

    private void OnInnerSettingChanged(object? sender, string key)
    {
        SettingChanged?.Invoke(this, key);
    }
}

