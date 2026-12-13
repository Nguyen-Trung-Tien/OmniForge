using System.Collections.ObjectModel;
using OmniForge.App.Modules.BatchRename;
using OmniForge.App.Modules.Checksum;
using OmniForge.App.Modules.LogsDiagnostics;
using OmniForge.App.Modules.LuckyWheel;
using OmniForge.App.Modules.TextInspector;
using OmniForge.App.ViewModels;
using OmniForge.Core.Common;
using OmniForge.Core.Contracts;
using OmniForge.Core.Models;
using OmniForge.Modules.BatchOps;
using OmniForge.Core.Modules.Checksum;
using OmniForge.Core.Modules.LuckyWheel;
using OmniForge.Core.Modules.TextInspector;

namespace OmniForge.App.Tests.ViewModels;

public sealed class ViewModelStatesAndDirtyGuardTests
{
    [Fact]
    public void BatchRenameViewModel_ShouldStartEmpty_AndTrackDirtyStateOnRuleChanges()
    {
        var vm = new BatchRenameViewModel(new StubBatchRenameService(), new StubFileSystemService());

        Assert.True(vm.IsEmpty);
        Assert.False(vm.HasFiles);
        Assert.False(vm.IsBusy);
        Assert.False(vm.HasError);
        Assert.False(vm.HasUnsavedChanges);

        vm.AddRuleCommand.Execute("Replace");

        Assert.True(vm.HasRules);
        Assert.True(vm.HasUnsavedChanges);

        vm.Dispose();
    }

    [Fact]
    public async Task ChecksumViewModel_TextMode_ShouldComputeDigest_AndSurfaceErrorOnFailure()
    {
        var service = new StubChecksumService();
        using var vm = new ChecksumViewModel(service);

        Assert.True(vm.IsEmpty);
        vm.IsFileMode = false;
        vm.InputText = "hello omniforge";
        Assert.True(vm.CanCompute);

        await vm.ComputeHashCommand.ExecuteAsync(null);

        Assert.False(vm.IsEmpty);
        Assert.True(vm.HasComputedHash);
        Assert.False(vm.HasError);
        Assert.NotEmpty(vm.HashResults);

        // Failure case maps Error state
        service.ShouldFail = true;
        await vm.ComputeHashCommand.ExecuteAsync(null);

        Assert.True(vm.HasError);
        Assert.False(string.IsNullOrWhiteSpace(vm.ErrorMessage));
    }

    [Fact]
    public void TextInspectorViewModel_ShouldTrackDirtyState_AndStats()
    {
        using var vm = new TextInspectorViewModel(new StubTextInspectorService());

        Assert.False(vm.HasInput);
        Assert.False(vm.HasUnsavedChanges);

        vm.InputText = "{\"a\": 1}";

        Assert.True(vm.HasInput);
        Assert.True(vm.HasUnsavedChanges);
        Assert.Contains("8 chars", vm.InputStatsText, StringComparison.Ordinal);
    }

    [Fact]
    public void LuckyWheelViewModel_ShouldTrackDirtyState_AndExposeEmptyOrReadyState()
    {
        using var vm = new LuckyWheelViewModel(
            new StubLuckyWheelService(),
            new StubClipboardService(),
            new StubFilePickerService());

        Assert.False(vm.HasUnsavedChanges);
        vm.NewItemText = "Candidate A";
        vm.AddNewItemCommand.Execute(null);

        Assert.True(vm.HasUnsavedChanges);
        Assert.Contains(vm.Items, i => i.Text == "Candidate A");
    }

    [Fact]
    public async Task LogsDiagnosticsViewModel_ShouldTransitionThrough5UiStates()
    {
        var logsService = new StubLogsDiagnosticsService();
        using var vm = new LogsDiagnosticsViewModel(logsService);

        // Wait for initial load
        await Task.Delay(50);
        Assert.True(vm.IsEmpty);
        Assert.False(vm.HasEntries);
        Assert.False(vm.IsFilteredEmpty);

        // Populate entries
        logsService.Entries =
        [
            new LogEntryModel("2026-12-13T10:00:00Z", "INF", "Core", "Started", "corr-1", "{}"),
            new LogEntryModel("2026-12-13T10:01:00Z", "ERR", "Storage", "Failed", "corr-2", "{}")
        ];
        await vm.LoadLogsAsync();

        Assert.False(vm.IsEmpty);
        Assert.True(vm.HasEntries);
        Assert.Equal(2, vm.FilteredEntries.Count);

        // Filtered empty state
        vm.SearchQuery = "nonexistent-token-xyz";
        Assert.True(vm.IsFilteredEmpty);
        Assert.False(vm.HasEntries);

        // Clear filter restores entries
        vm.ClearFilterCommand.Execute(null);
        Assert.False(vm.IsFilteredEmpty);
        Assert.True(vm.HasEntries);

        // Error state
        logsService.ShouldFail = true;
        await vm.LoadLogsAsync();
        Assert.True(vm.HasError);
        Assert.Equal(ErrorCodes.IO_FILE_NOT_FOUND, vm.ErrorCode);
        Assert.False(string.IsNullOrWhiteSpace(vm.CorrelationId));
    }

    [Fact]
    public void SettingsViewModel_ShouldInitializeFromUpdateService_AndExposeUpdateStates()
    {
        using var vm = new SettingsViewModel(
            new StubSettingsService(),
            new StubLocalizationService(),
            new StubDispatcherService(),
            new StubUpdateService("1.0.0"));

        Assert.Equal("1.0.0", vm.AppVersion);
        Assert.Equal(UpdateState.Idle, vm.CurrentUpdateState);
        Assert.True(vm.CanCheckUpdates);
        Assert.False(vm.HasStatusNotice);
    }

    #region Lightweight Deterministic Stubs

    private sealed class StubBatchRenameService : IBatchRenameService
    {
        public Result<IReadOnlyList<RenamePreviewItem>> BuildPreview(IReadOnlyList<FileMetadata> files, IReadOnlyList<IRenameRule> rules)
            => Result.Success<IReadOnlyList<RenamePreviewItem>>([]);

        public Task<Result<RenameExecutionJournal>> ExecuteBatchAsync(IReadOnlyList<RenamePreviewItem> items, IProgress<BatchProgressReport>? progress = null, CancellationToken cancellationToken = default)
            => Task.FromResult(Result.Success(new RenameExecutionJournal(Guid.NewGuid(), DateTimeOffset.UtcNow, [])));

        public Task<Result<int>> UndoBatchAsync(RenameExecutionJournal journal, CancellationToken cancellationToken = default)
            => Task.FromResult(Result.Success(0));
    }

    private sealed class StubFileSystemService : IFileSystemService
    {
        public Task<Result<string>> ReadAllTextAsync(string filePath, CancellationToken cancellationToken = default)
            => Task.FromResult(Result.Success(string.Empty));

        public Task<Result> WriteAllTextAsync(string filePath, string content, CancellationToken cancellationToken = default)
            => Task.FromResult(Result.Success());

        public Task<Result<bool>> FileExistsAsync(string filePath, CancellationToken cancellationToken = default)
            => Task.FromResult(Result.Success(false));

        public Task<Result<bool>> DirectoryExistsAsync(string directoryPath, CancellationToken cancellationToken = default)
            => Task.FromResult(Result.Success(false));

        public async IAsyncEnumerable<string> EnumerateFilesAsync(
            string directoryPath,
            string searchPattern = "*.*",
            SearchOption searchOption = SearchOption.TopDirectoryOnly,
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.CompletedTask;
            yield break;
        }

        public Task<Result<long>> GetDirectorySizeAsync(string directoryPath, CancellationToken cancellationToken = default)
            => Task.FromResult(Result.Success(0L));
    }

    private sealed class StubChecksumService : IChecksumService
    {
        public bool ShouldFail { get; set; }

        public Task<Result<FileHashResult>> ComputeFileHashAsync(string filePath, SupportedHashAlgorithm algorithm, IProgress<double>? progress = null, CancellationToken cancellationToken = default)
        {
            if (ShouldFail)
            {
                return Task.FromResult(Result.Failure<FileHashResult>(ErrorCodes.IO_FILE_NOT_FOUND, "Missing file"));
            }
            return Task.FromResult(Result.Success(new FileHashResult(algorithm.ToString(), "deadbeef", 12, TimeSpan.FromMilliseconds(1))));
        }

        public Task<Result<FileHashResult>> ComputeStreamHashAsync(Stream stream, SupportedHashAlgorithm algorithm, IProgress<double>? progress = null, CancellationToken cancellationToken = default)
            => Task.FromResult(Result.Success(new FileHashResult(algorithm.ToString(), "deadbeef", 0, TimeSpan.FromMilliseconds(1))));

        public Result<FileHashResult> ComputeTextHash(string text, SupportedHashAlgorithm algorithm)
        {
            if (ShouldFail)
            {
                return Result.Failure<FileHashResult>(ErrorCodes.IO_FILE_NOT_FOUND, "Missing");
            }

            return Result.Success(new FileHashResult(algorithm.ToString(), "abcdef0123456789", text.Length, TimeSpan.FromMilliseconds(1)));
        }

        public ChecksumComparisonResult CompareHashes(string computedHash, string expectedHash)
            => new(string.Equals(computedHash, expectedHash, StringComparison.OrdinalIgnoreCase), computedHash, expectedHash, string.Empty);
    }

    private sealed class StubTextInspectorService : ITextInspectorService
    {
        public Task<Result<string>> FormatJsonAsync(string input, bool indented = true, CancellationToken cancellationToken = default) => Task.FromResult(Result.Success(input));
        public Task<Result<string>> FormatXmlAsync(string input, CancellationToken cancellationToken = default) => Task.FromResult(Result.Success(input));
        public Result<string> EncodeBase64(string plainText) => Result.Success(plainText);
        public Result<string> DecodeBase64(string base64Text) => Result.Success(base64Text);
        public Result<string> EncodeUrl(string plainText) => Result.Success(plainText);
        public Result<string> DecodeUrl(string urlEncodedText) => Result.Success(urlEncodedText);
        public Result<string> EncodeHex(string plainText) => Result.Success(plainText);
        public Result<string> DecodeHex(string hexText) => Result.Success(hexText);
        public Result<JwtInspectionResult> InspectJwt(string jwtToken) => Result.Success(new JwtInspectionResult("{}", "{}", "sig"));
        public IReadOnlyList<DiffLine> ComputeLineDiff(string leftText, string rightText) => [];
    }

    private sealed class StubLuckyWheelService : ILuckyWheelService
    {
        public IReadOnlyList<string> PaletteColors => ["#0067C0", "#4CC2FF"];
        public IReadOnlyList<WheelItem> GetPreset(string presetName) => [];
        public IReadOnlyList<string> GetAvailablePresets() => [];
        public Result<IReadOnlyList<WheelItem>> ParseItemsFromText(string rawText) => Result.Success<IReadOnlyList<WheelItem>>([]);
        public Task<Result<IReadOnlyList<WheelItem>>> ParseItemsFromExcelStreamAsync(Stream stream, CancellationToken cancellationToken = default)
            => Task.FromResult(Result.Success<IReadOnlyList<WheelItem>>([]));
        public Task<Result<IReadOnlyList<WheelItem>>> ImportFromFileAsync(string filePath, CancellationToken cancellationToken = default)
            => Task.FromResult(Result.Success<IReadOnlyList<WheelItem>>([]));
        public IReadOnlyList<WheelItem> ShuffleItems(IEnumerable<WheelItem> items) => items.ToList();
        public string ExportItemsToCsv(IEnumerable<WheelItem> items) => string.Empty;
    }

    private sealed class StubClipboardService : IClipboardService
    {
        public Result CopyText(string text) => Result.Success();
        public Task<Result<string>> GetTextAsync(CancellationToken cancellationToken = default) => Task.FromResult(Result.Success(string.Empty));
    }

    private sealed class StubFilePickerService : IFilePickerService
    {
        public Task<Result<string>> PickSingleFileAsync(IReadOnlyList<string>? fileTypeFilter = null, CancellationToken cancellationToken = default)
            => Task.FromResult(Result.Failure<string>(ErrorCodes.INTERNAL_CANCELLED, "Cancelled"));
        public Task<Result<IReadOnlyList<string>>> PickMultipleFilesAsync(IReadOnlyList<string>? fileTypeFilter = null, CancellationToken cancellationToken = default)
            => Task.FromResult(Result.Failure<IReadOnlyList<string>>(ErrorCodes.INTERNAL_CANCELLED, "Cancelled"));
        public Task<Result<string>> PickFolderAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(Result.Failure<string>(ErrorCodes.INTERNAL_CANCELLED, "Cancelled"));
    }

    private sealed class StubLogsDiagnosticsService : ILogsDiagnosticsService
    {
        public IReadOnlyList<LogEntryModel> Entries { get; set; } = [];
        public bool ShouldFail { get; set; }

        public string GetLogsFolderPath() => Path.GetTempPath();
        public string GetBackupsFolderPath() => Path.GetTempPath();

        public Task<Result<IReadOnlyList<LogEntryModel>>> ReadRecentLogsAsync(int maxEntries = 500, CancellationToken cancellationToken = default)
        {
            if (ShouldFail)
            {
                return Task.FromResult(Result.Failure<IReadOnlyList<LogEntryModel>>(ErrorCodes.IO_FILE_NOT_FOUND, "Read error"));
            }
            return Task.FromResult(Result.Success(Entries));
        }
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
        public Task<(int Width, int Height)> GetWindowSizeAsync(int defaultWidth = 1200, int defaultHeight = 800, CancellationToken cancellationToken = default) => Task.FromResult((defaultWidth, defaultHeight));
        public Task SetWindowSizeAsync(int width, int height, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<WindowPlacement?> GetWindowPlacementAsync(CancellationToken cancellationToken = default) => Task.FromResult<WindowPlacement?>(null);
        public Task SetWindowPlacementAsync(WindowPlacement placement, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<IReadOnlyDictionary<string, string>> GetUserTemplatesAsync(string category, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyDictionary<string, string>>(new Dictionary<string, string>());
        public Task SaveUserTemplateAsync(string category, string templateName, string templateContent, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task DeleteUserTemplateAsync(string category, string templateName, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class StubLocalizationService : ILocalizationService
    {
        public AppLanguage CurrentLanguage => AppLanguage.Vietnamese;
        public string CurrentCultureTag => "vi-VN";
        public IReadOnlyList<LanguageItem> SupportedLanguages { get; } =
        [
            new LanguageItem(AppLanguage.Vietnamese, "vi-VN", "Tiếng Việt", "Vietnamese"),
            new LanguageItem(AppLanguage.English, "en-US", "English", "English")
        ];

        public event EventHandler<AppLanguage>? LanguageChanged { add { } remove { } }
        public string GetString(string key) => key;
        public string GetFormattedString(string key, params object[] args) => key;
        public Task SetLanguageAsync(AppLanguage language, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class StubDispatcherService : IDispatcherService
    {
        public bool HasThreadAccess => true;
        public bool TryEnqueue(Action action)
        {
            action();
            return true;
        }
        public Task EnqueueAsync(Func<Task> action, CancellationToken cancellationToken = default) => action();
    }

    private sealed class StubUpdateService(string version) : IUpdateService
    {
        public string CurrentAppVersion { get; } = version;
        public DateTimeOffset? LastCheckedTime => null;
        public UpdateState CurrentState => UpdateState.Idle;
        public event EventHandler<UpdateState>? StateChanged { add { } remove { } }

        public Task<Result<UpdateCheckResult>> CheckForUpdatesAsync(UpdateChannel channel, CancellationToken cancellationToken = default)
            => Task.FromResult(Result.Success(new UpdateCheckResult(false, CurrentAppVersion, null, DateTimeOffset.UtcNow)));

        public Task<Result<string>> DownloadUpdateAsync(UpdateInfo updateInfo, IProgress<UpdateProgressInfo>? progress = null, CancellationToken cancellationToken = default)
            => Task.FromResult(Result.Success(string.Empty));

        public Task<Result> LaunchInstallerAsync(string installerPath, CancellationToken cancellationToken = default)
            => Task.FromResult(Result.Success());

        public Task<Result> LaunchInstallerAsync(string installerPath, bool forceCancelActiveJobs, CancellationToken cancellationToken = default)
            => Task.FromResult(Result.Success());

        public Task<Result<UpdateChannel>> GetChannelAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(Result.Success(UpdateChannel.Stable));

        public Task<Result> SetChannelAsync(UpdateChannel channel, CancellationToken cancellationToken = default)
            => Task.FromResult(Result.Success());

        public Task<Result<bool>> GetAutoCheckOnStartupAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(Result.Success(true));

        public Task<Result> SetAutoCheckOnStartupAsync(bool enabled, CancellationToken cancellationToken = default)
            => Task.FromResult(Result.Success());
    }

    #endregion
}
