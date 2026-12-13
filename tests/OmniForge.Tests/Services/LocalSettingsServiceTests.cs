using OmniForge.Services.Settings;

namespace OmniForge.Tests.Services;

public sealed class LocalSettingsServiceTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _settingsPath;

    public LocalSettingsServiceTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"OmniForge_SettingsTests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
        _settingsPath = Path.Combine(_tempDir, "settings.json");
    }

    [Fact]
    public async Task SaveSettingAsync_ShouldPersistSchemaVersion()
    {
        using var service = new LocalSettingsService(_settingsPath);
        await service.SaveSettingAsync("Theme", "Dark");

        var schemaVersion = await service.ReadSettingAsync(LocalSettingsService.SchemaVersionKey, 0);
        var theme = await service.ReadSettingAsync("Theme", "Default");

        Assert.Equal(LocalSettingsService.CurrentSchemaVersion, schemaVersion);
        Assert.Equal("Dark", theme);
    }

    [Fact]
    public async Task ReadSettingAsync_WhenJsonCorrupted_ShouldBackupAndRestoreDefaults()
    {
        await File.WriteAllTextAsync(_settingsPath, "{ this is invalid json ::: ");

        using var service = new LocalSettingsService(_settingsPath);
        var theme = await service.ReadSettingAsync("Theme", "Default");
        var schemaVersion = await service.ReadSettingAsync(LocalSettingsService.SchemaVersionKey, 0);

        Assert.Equal("Default", theme);
        Assert.Equal(LocalSettingsService.CurrentSchemaVersion, schemaVersion);

        var backups = Directory.GetFiles(_tempDir, "settings.corrupt.*.json");
        Assert.Single(backups);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            try
            {
                Directory.Delete(_tempDir, recursive: true);
            }
            catch (IOException)
            {
            }
        }
    }
}
