using Microsoft.UI.Xaml.Controls;
using OmniForge.App.Services;
using OmniForge.App.ViewModels;
using OmniForge.Core.Common;
using OmniForge.Core.Contracts;
using OmniForge.Core.Models;

namespace OmniForge.App.Tests.Services;

public sealed class NotificationAndUpdateUxTests
{
    [Fact]
    public void NotificationService_ShouldDeduplicateWithinWindow_AndForwardActionMetadata()
    {
        var dispatcher = new ImmediateDispatcherService();
        var service = new NotificationService(dispatcher);
        var received = new List<ToastNotificationItem>();
        service.ToastRequested += (_, item) => received.Add(item);

        bool callbackInvoked = false;
        service.ShowToast(
            "New version ready",
            "Update available",
            DialogSeverity.Info,
            5000,
            actionLabel: "View Release",
            actionCallback: () => callbackInvoked = true,
            deduplicationKey: "update-available");

        // Rapid duplicate with same deduplicationKey should be suppressed
        service.ShowToast(
            "New version ready",
            "Update available",
            DialogSeverity.Info,
            5000,
            actionLabel: "View Release",
            deduplicationKey: "update-available");

        Assert.Single(received);
        Assert.Equal("View Release", received[0].ActionLabel);

        Guid? dismissedId = null;
        var vm = new ToastItemViewModel(received[0], id => dismissedId = id);
        Assert.True(vm.HasAction);
        vm.ActionCommand.Execute(null);

        Assert.True(callbackInvoked);
        Assert.Equal(received[0].Id, dismissedId);
    }

    [Fact]
    public async Task SettingsViewModel_WhenDownloadFails_ShouldUseCalmNoticeAndPreserveReleasePageUrl()
    {
        var releasePageUrl = "https://github.com/Nguyen-Trung-Tien/OmniForge/releases/tag/v2.0.0";
        var release = new UpdateInfo(
            Version: "2.0.0",
            DisplayName: "OmniForge v2.0.0",
            ReleaseNotes: "Faster hashing",
            DownloadUrl: "https://github.com/Nguyen-Trung-Tien/OmniForge/releases/download/v2.0.0/setup.exe",
            FileSizeBytes: 2048,
            ReleasePageUrl: releasePageUrl);

        var vm = new SettingsViewModel(
            new StubSettingsService(),
            new StubLocalizationService(),
            new ImmediateDispatcherService(),
            new FailingDownloadUpdateService(release));

        await vm.CheckForUpdatesCommand.ExecuteAsync(null);
        Assert.True(vm.IsUpdateAvailable);
        Assert.Equal(releasePageUrl, vm.ManualDownloadUrl);

        await vm.DownloadUpdateCommand.ExecuteAsync(null);

        Assert.True(vm.IsUpdateAvailable);
        Assert.True(vm.HasUpdateError);
        Assert.Equal(InfoBarSeverity.Informational, vm.UpdateNoticeSeverity);
        Assert.Equal(releasePageUrl, vm.ManualDownloadUrl);

        vm.Dispose();
    }

    private sealed class ImmediateDispatcherService : IDispatcherService
    {
        public bool HasThreadAccess => true;
        public bool TryEnqueue(Action action)
        {
            action();
            return true;
        }
        public Task EnqueueAsync(Func<Task> action, CancellationToken cancellationToken = default) => action();
    }

    private sealed class StubSettingsService : ISettingsService
    {
        public event EventHandler<string>? SettingChanged { add { } remove { } }
        public Task<T> GetSettingAsync<T>(string key, T defaultValue, CancellationToken cancellationToken = default) => Task.FromResult(defaultValue);
        public Task SetSettingAsync<T>(string key, T value, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<string> GetThemeAsync(CancellationToken cancellationToken = default) => Task.FromResult("Default");
        public Task SetThemeAsync(string theme, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<string?> GetLastOpenedModuleAsync(CancellationToken cancellationToken = default) => Task.FromResult<string?>(null);
        public Task SetLastOpenedModuleAsync(string moduleId, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<WindowPlacement?> GetWindowPlacementAsync(CancellationToken cancellationToken = default) => Task.FromResult<WindowPlacement?>(null);
        public Task SetWindowPlacementAsync(WindowPlacement placement, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class StubLocalizationService : ILocalizationService
    {
        public AppLanguage CurrentLanguage => AppLanguage.English;
        public string CurrentCultureTag => "en-US";
        public IReadOnlyList<LanguageItem> SupportedLanguages { get; } = [];
        public event EventHandler<AppLanguage>? LanguageChanged { add { } remove { } }
        public Task SetLanguageAsync(AppLanguage language, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public string GetString(string resourceKey) => resourceKey;
        public string GetFormattedString(string resourceKey, params object[] args) => $"{resourceKey}:{string.Join(",", args)}";
    }

    private sealed class FailingDownloadUpdateService(UpdateInfo release) : IUpdateService
    {
        public string CurrentAppVersion => "1.0.0";
        public UpdateState CurrentState { get; private set; } = UpdateState.Idle;
        public event EventHandler<UpdateState>? StateChanged { add { } remove { } }
        public DateTimeOffset? LastCheckedTime => DateTimeOffset.UtcNow;

        public Task<Result<UpdateCheckResult>> CheckForUpdatesAsync(UpdateChannel channel, CancellationToken cancellationToken = default)
        {
            CurrentState = UpdateState.UpdateAvailable;
            return Task.FromResult(Result.Success(new UpdateCheckResult(true, "1.0.0", release, DateTimeOffset.UtcNow)));
        }

        public Task<Result<string>> DownloadUpdateAsync(UpdateInfo updateInfo, IProgress<UpdateProgressInfo>? progress = null, CancellationToken cancellationToken = default)
        {
            CurrentState = UpdateState.Error;
            return Task.FromResult(Result.Failure<string>(ErrorCodes.UPDATE_NETWORK_ERROR));
        }

        public Task<Result> LaunchInstallerAsync(string installerPath, bool forceCancelActiveJobs = false, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success());
        public Task<Result<UpdateChannel>> GetChannelAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(UpdateChannel.Stable));
        public Task<Result> SetChannelAsync(UpdateChannel channel, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success());
        public Task<Result<bool>> GetAutoCheckOnStartupAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(true));
        public Task<Result> SetAutoCheckOnStartupAsync(bool enabled, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success());
    }
}
