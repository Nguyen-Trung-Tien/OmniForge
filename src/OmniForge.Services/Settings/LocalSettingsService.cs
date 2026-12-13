using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using OmniForge.Core.Contracts;

namespace OmniForge.Services.Settings;

/// <summary>
/// Provides persistent asynchronous application settings storage backed by versioned JSON in %LocalAppData%\OmniForge\settings.json
/// with automatic corruption backup and default recovery.
/// </summary>
public sealed class LocalSettingsService : ILocalSettingsService, IDisposable
{
    public const string SchemaVersionKey = "schemaVersion";
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true
    };

    private readonly string _settingsFilePath;
    private readonly ILogger<LocalSettingsService> _logger;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly ConcurrentDictionary<string, JsonElement> _cache = new(StringComparer.OrdinalIgnoreCase);
    private bool _isLoaded;

    public event EventHandler<string>? SettingChanged;

    public LocalSettingsService()
        : this(NullLogger<LocalSettingsService>.Instance)
    {
    }

    public LocalSettingsService(ILogger<LocalSettingsService> logger)
    {
        _logger = logger ?? NullLogger<LocalSettingsService>.Instance;
        var appDataFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "OmniForge");

        _settingsFilePath = Path.Combine(appDataFolder, "settings.json");
    }

    public LocalSettingsService(string customSettingsFilePath, ILogger<LocalSettingsService>? logger = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(customSettingsFilePath);
        _settingsFilePath = customSettingsFilePath;
        _logger = logger ?? NullLogger<LocalSettingsService>.Instance;
    }

    public async Task<T> ReadSettingAsync<T>(string key, T defaultValue, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        await EnsureLoadedAsync(cancellationToken).ConfigureAwait(false);

        if (_cache.TryGetValue(key, out var element))
        {
            try
            {
                var deserialized = element.Deserialize<T>();
                if (deserialized is not null)
                {
                    return deserialized;
                }
            }
            catch (JsonException)
            {
                // Return defaultValue if individual key schema has diverged
            }
        }

        return defaultValue;
    }

    public async Task SaveSettingAsync<T>(string key, T value, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        await EnsureLoadedAsync(cancellationToken).ConfigureAwait(false);

        var element = JsonSerializer.SerializeToElement(value);
        _cache[key] = element;
        _cache[SchemaVersionKey] = JsonSerializer.SerializeToElement(CurrentSchemaVersion);

        await FlushToFileAsync(cancellationToken).ConfigureAwait(false);
        SettingChanged?.Invoke(this, key);
    }

    private async Task EnsureLoadedAsync(CancellationToken cancellationToken)
    {
        if (_isLoaded) return;

        await _lock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_isLoaded) return;

            var needsRecoveryFlush = false;

            if (File.Exists(_settingsFilePath))
            {
                try
                {
                    Dictionary<string, JsonElement>? dict;
                    await using (var stream = new FileStream(
                        _settingsFilePath,
                        FileMode.Open,
                        FileAccess.Read,
                        FileShare.Read,
                        bufferSize: 4096,
                        useAsync: true))
                    {
                        dict = await JsonSerializer.DeserializeAsync<Dictionary<string, JsonElement>>(
                            stream,
                            cancellationToken: cancellationToken).ConfigureAwait(false);
                    }

                    if (dict is null)
                    {
                        BackupCorruptSettings("Null JSON root object");
                        ResetToDefaults();
                        needsRecoveryFlush = true;
                    }
                    else
                    {
                        foreach (var (k, v) in dict)
                        {
                            _cache[k] = v;
                        }

                        if (!ValidateOrUpgradeSchema())
                        {
                            BackupCorruptSettings("Invalid schemaVersion value");
                            ResetToDefaults();
                            needsRecoveryFlush = true;
                        }
                    }
                }
                catch (JsonException ex)
                {
                    _logger.LogWarning(ex, "Corrupt settings.json detected; backing up and restoring defaults.");
                    BackupCorruptSettings(ex.Message);
                    ResetToDefaults();
                    needsRecoveryFlush = true;
                }
            }
            else
            {
                ResetToDefaults();
            }

            if (needsRecoveryFlush)
            {
                await WriteCacheToDiskCoreAsync(cancellationToken).ConfigureAwait(false);
            }

            _isLoaded = true;
        }
        finally
        {
            _lock.Release();
        }
    }

    private bool ValidateOrUpgradeSchema()
    {
        if (!_cache.TryGetValue(SchemaVersionKey, out var versionElement))
        {
            // Upgrade legacy pre-Phase-1 settings without schemaVersion seamlessly
            _cache[SchemaVersionKey] = JsonSerializer.SerializeToElement(CurrentSchemaVersion);
            return true;
        }

        if (versionElement.ValueKind != JsonValueKind.Number || !versionElement.TryGetInt32(out var version) || version <= 0)
        {
            return false;
        }

        if (version > CurrentSchemaVersion)
        {
            _logger.LogWarning("settings.json schemaVersion {Version} is newer than supported {Current}.", version, CurrentSchemaVersion);
        }

        return true;
    }

    private void ResetToDefaults()
    {
        _cache.Clear();
        _cache[SchemaVersionKey] = JsonSerializer.SerializeToElement(CurrentSchemaVersion);
    }

    private void BackupCorruptSettings(string reason)
    {
        try
        {
            if (!File.Exists(_settingsFilePath))
            {
                return;
            }

            var directory = Path.GetDirectoryName(_settingsFilePath) ?? string.Empty;
            var timestamp = DateTime.UtcNow.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);
            var backupPath = Path.Combine(directory, $"settings.corrupt.{timestamp}.json");
            File.Copy(_settingsFilePath, backupPath, overwrite: true);

            _logger.LogWarning(
                "IO_SETTINGS_RECOVERED: Backed up corrupt settings.json to {BackupPath} (Reason: {Reason}).",
                backupPath,
                reason);
        }
        catch (IOException ex)
        {
            _logger.LogWarning(ex, "Failed to back up corrupt settings.json.");
        }
    }

    private async Task FlushToFileAsync(CancellationToken cancellationToken)
    {
        await _lock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await WriteCacheToDiskCoreAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task WriteCacheToDiskCoreAsync(CancellationToken cancellationToken)
    {
        var directory = Path.GetDirectoryName(_settingsFilePath);
        if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var snapshot = new Dictionary<string, JsonElement>(_cache, StringComparer.OrdinalIgnoreCase);
        var tempFilePath = _settingsFilePath + ".tmp";

        await using (var stream = new FileStream(
            tempFilePath,
            FileMode.Create,
            FileAccess.Write,
            FileShare.None,
            bufferSize: 4096,
            useAsync: true))
        {
            await JsonSerializer.SerializeAsync(stream, snapshot, SerializerOptions, cancellationToken).ConfigureAwait(false);
            await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
        }

        File.Move(tempFilePath, _settingsFilePath, overwrite: true);
    }

    public void Dispose()
    {
        _lock.Dispose();
    }
}
