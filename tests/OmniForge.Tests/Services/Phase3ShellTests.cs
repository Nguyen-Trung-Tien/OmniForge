using OmniForge.Core.Common;
using OmniForge.Core.Models;
using OmniForge.Services;
using OmniForge.Services.Lifecycle;
using OmniForge.Services.Settings;

namespace OmniForge.Tests.Services;

public sealed class Phase3ShellTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _settingsPath;

    public Phase3ShellTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "OmniForgePhase3Tests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
        _settingsPath = Path.Combine(_tempDir, "settings.json");
    }

    [Fact]
    public async Task SettingsService_WindowPlacement_ShouldRoundTrip()
    {
        var localSettings = new LocalSettingsService(_settingsPath);
        var settingsService = new SettingsService(localSettings);

        var expected = new WindowPlacement(120, 80, 1280, 760, IsMaximized: false);
        await settingsService.SetWindowPlacementAsync(expected);

        var actual = await settingsService.GetWindowPlacementAsync();
        Assert.Equal(expected, actual);
    }

    [Fact]
    public async Task BackgroundTaskRunner_ActiveJobCountChanged_ShouldNotifyOnStartAndFinish()
    {
        using var runner = new BackgroundTaskRunner(maxConcurrency: 2);
        var counts = new List<int>();
        runner.ActiveJobCountChanged += (_, count) => counts.Add(count);

        var result = await runner.RunAsync<string>(
            "test.module",
            async (_, ct) =>
            {
                await Task.Delay(20, ct);
                return Result.Success("done");
            });

        Assert.True(result.IsSuccess);
        Assert.Contains(1, counts);
        Assert.Equal(0, counts[^1]);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempDir))
            {
                Directory.Delete(_tempDir, recursive: true);
            }
        }
        catch
        {
            // Ignore cleanup lock
        }
    }
}
