using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OmniForge.App.Modules.Checksum;
using OmniForge.Core.Common;
using OmniForge.Core.Contracts;
using OmniForge.Core.Models;
using OmniForge.Core.Modules.Checksum;

namespace OmniForge.App.Modules.Dashboard;

public sealed partial class DashboardToolItemViewModel : ObservableObject
{
    private readonly ILocalizationService? _loc;
    public IToolModule Module { get; }

    public string DisplayName =>
        _loc?.GetString($"{Module.Id}.Title") is { Length: > 0 } loc && !loc.StartsWith('[') ? loc : Module.DisplayName;

    public string Description =>
        _loc?.GetString($"{Module.Id}.Desc") is { Length: > 0 } loc && !loc.StartsWith('[') ? loc : Module.Description;

    public string Category => Module.Category;
    public string IconGlyph => Module.IconGlyph;
    public string LaunchText => _loc?.GetString(LocalizationKeys.Dashboard_Launch) ?? "Launch";
    public IRelayCommand LaunchCommand { get; }

    public DashboardToolItemViewModel(IToolModule module, Action<IToolModule> onLaunch, ILocalizationService? loc = null)
    {
        Module = module ?? throw new ArgumentNullException(nameof(module));
        _loc = loc;
        LaunchCommand = new RelayCommand(() => onLaunch(module));
    }
}

public sealed partial class DashboardHistoryItemViewModel : ObservableObject
{
    public string Id { get; }
    public string ModuleId { get; }
    public string Status { get; }
    public int ItemsProcessed { get; }
    public string DurationText { get; }
    public string CreatedText { get; }
    public string? ErrorCode { get; }
    public bool IsSuccess => string.IsNullOrEmpty(ErrorCode) && string.Equals(Status, "Succeeded", StringComparison.OrdinalIgnoreCase);
    public IRelayCommand OpenCommand { get; }

    public DashboardHistoryItemViewModel(TaskHistoryRecord record, Action<string> onOpen)
    {
        Id = record.Id;
        ModuleId = record.ModuleId;
        Status = record.Status;
        ItemsProcessed = record.ItemsProcessed;
        DurationText = $"{record.DurationMs} ms";
        CreatedText = record.CreatedUtc.ToLocalTime().ToString("HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture);
        ErrorCode = record.ErrorCode;
        OpenCommand = new RelayCommand(() => onOpen(record.ModuleId));
    }
}

public partial class DashboardViewModel : ToolViewModelBase, IDisposable
{
    private readonly IToolRegistryService _toolRegistry;
    private readonly ILocalizationService _localizationService;
    private readonly IDispatcherService _dispatcherService;
    private readonly ITaskHistoryRepository? _taskHistoryRepository;
    private readonly IBackgroundTaskRunner? _backgroundTaskRunner;
    private readonly IChecksumService? _checksumService;
    private readonly IFileSystemService? _fileSystemService;
    private readonly IFilePickerService? _filePickerService;
    private readonly IClipboardService? _clipboardService;
    private readonly INotificationService? _notificationService;
    private readonly INavigationService? _navigationService;
    private readonly IWorkspaceHandoffService? _handoffService;

    private CancellationTokenSource? _quickHashCts;
    private string? _lastQuickHashFilePath;
    private bool _disposed;

    [ObservableProperty]
    public partial string PageTitle { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string PageSubtitle { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string FilterPlaceholder { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string AvailableUtilitiesTitle { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string AvailableUtilitiesSubtitle { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string RegisteredToolsLabel { get; set; } = string.Empty;

    [ObservableProperty]
    public partial int RegisteredModuleCount { get; set; }

    [ObservableProperty]
    public partial int ActiveJobCount { get; set; }

    [ObservableProperty]
    public partial string WorkingSetText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string OsVersionText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string FilterQuery { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string SelectedCategory { get; set; } = "All";

    [ObservableProperty]
    public partial bool IsFilteredToolsEmpty { get; set; }

    [ObservableProperty]
    public partial bool IsLoadingHistory { get; set; }

    [ObservableProperty]
    public partial bool IsHistoryEmpty { get; set; }

    [ObservableProperty]
    public partial bool HasHistoryItems { get; set; }

    [ObservableProperty]
    public partial string? ErrorCode { get; set; }

    [ObservableProperty]
    public partial string? CorrelationId { get; set; }

    [ObservableProperty]
    public partial bool IsQuickHashing { get; set; }

    [ObservableProperty]
    public partial double QuickHashProgress { get; set; }

    [ObservableProperty]
    public partial string QuickHashStatusText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string QuickHashFileName { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasQuickHashResult))]
    public partial string QuickHashResult { get; set; } = string.Empty;

    public bool HasQuickHashResult => !string.IsNullOrEmpty(QuickHashResult);

    public ObservableCollection<DashboardToolItemViewModel> AvailableTools { get; } = [];

    public ObservableCollection<DashboardHistoryItemViewModel> RecentTasks { get; } = [];

    public IReadOnlyList<IToolModule> Modules => _toolRegistry.Modules;

    public DashboardViewModel(
        IToolRegistryService toolRegistry,
        ILocalizationService localizationService,
        IDispatcherService dispatcherService,
        INavigationService? navigationService = null,
        IWorkspaceHandoffService? handoffService = null,
        ITaskHistoryRepository? taskHistoryRepository = null,
        IBackgroundTaskRunner? backgroundTaskRunner = null,
        IChecksumService? checksumService = null,
        IFileSystemService? fileSystemService = null,
        IFilePickerService? filePickerService = null,
        IClipboardService? clipboardService = null,
        INotificationService? notificationService = null)
    {
        _toolRegistry = toolRegistry ?? throw new ArgumentNullException(nameof(toolRegistry));
        _localizationService = localizationService ?? throw new ArgumentNullException(nameof(localizationService));
        _dispatcherService = dispatcherService ?? throw new ArgumentNullException(nameof(dispatcherService));
        _navigationService = navigationService;
        _handoffService = handoffService;
        _taskHistoryRepository = taskHistoryRepository;
        _backgroundTaskRunner = backgroundTaskRunner;
        _checksumService = checksumService;
        _fileSystemService = fileSystemService;
        _filePickerService = filePickerService;
        _clipboardService = clipboardService;
        _notificationService = notificationService;

        UpdateLocalizedStrings();
        RefreshTelemetry();
        PopulateAvailableTools();

        _toolRegistry.ModulesChanged += OnModulesChanged;
        _localizationService.LanguageChanged += OnLanguageChanged;
        if (_backgroundTaskRunner is not null)
        {
            _backgroundTaskRunner.ActiveJobCountChanged += OnActiveJobCountChanged;
        }

        _ = LoadHistoryAsync();
    }

    private void OnModulesChanged(object? sender, EventArgs e)
    {
        _dispatcherService.TryEnqueue(() =>
        {
            RegisteredModuleCount = _toolRegistry.Modules.Count;
            OnPropertyChanged(nameof(Modules));
            PopulateAvailableTools();
        });
    }

    private void OnLanguageChanged(object? sender, AppLanguage e)
    {
        _dispatcherService.TryEnqueue(() =>
        {
            UpdateLocalizedStrings();
            PopulateAvailableTools();
        });
    }

    private void OnActiveJobCountChanged(object? sender, int count)
    {
        _dispatcherService.TryEnqueue(() => ActiveJobCount = count);
    }

    private void UpdateLocalizedStrings()
    {
        PageTitle = _localizationService.GetString(LocalizationKeys.Dashboard_Title);
        PageSubtitle = _localizationService.GetString(LocalizationKeys.Dashboard_Subtitle);
        AvailableUtilitiesTitle = _localizationService.GetString(LocalizationKeys.Dashboard_Available_Title);
        AvailableUtilitiesSubtitle = _localizationService.GetString(LocalizationKeys.Dashboard_Available_Subtitle);
        RegisteredToolsLabel = _localizationService.GetString(LocalizationKeys.Dashboard_RegisteredTools);
        FilterPlaceholder = _localizationService.GetString(LocalizationKeys.Common_SearchPlaceholder);
    }

    private void RefreshTelemetry()
    {
        RegisteredModuleCount = _toolRegistry.Modules.Count;
        ActiveJobCount = _backgroundTaskRunner?.ActiveJobCount ?? 0;
        WorkingSetText = ByteSizeFormatter.FormatBytes(Environment.WorkingSet);
        OsVersionText = Environment.OSVersion.VersionString;
    }

    partial void OnFilterQueryChanged(string value) => PopulateAvailableTools();

    partial void OnSelectedCategoryChanged(string value) => PopulateAvailableTools();

    [RelayCommand]
    private void FilterByCategory(string? category)
    {
        SelectedCategory = category ?? "All";
    }

    [RelayCommand]
    private void ClearFilter()
    {
        FilterQuery = string.Empty;
        SelectedCategory = "All";
    }

    private void PopulateAvailableTools()
    {
        AvailableTools.Clear();
        var query = FilterQuery?.Trim() ?? string.Empty;
        var categoryFilter = SelectedCategory?.Trim() ?? "All";

        foreach (var module in _toolRegistry.Modules.Where(m => m.IsEnabled && !m.Id.EndsWith("dashboard", StringComparison.OrdinalIgnoreCase)))
        {
            var itemVm = new DashboardToolItemViewModel(module, LaunchModule, _localizationService);

            bool matchesCategory = string.Equals(categoryFilter, "All", StringComparison.OrdinalIgnoreCase) ||
                                   string.Equals(itemVm.Category, categoryFilter, StringComparison.OrdinalIgnoreCase) ||
                                   (categoryFilter == "Files" && itemVm.Category == ToolCategory.FileSystem) ||
                                   (categoryFilter == "Dev" && (itemVm.Category == ToolCategory.Developer || itemVm.Category == ToolCategory.TextAndData || itemVm.Category == ToolCategory.Security)) ||
                                   (categoryFilter == "Extras" && itemVm.Category == ToolCategory.Extras);

            if (!matchesCategory) continue;

            if (string.IsNullOrEmpty(query) ||
                itemVm.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                itemVm.Description.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                itemVm.Category.Contains(query, StringComparison.OrdinalIgnoreCase))
            {
                AvailableTools.Add(itemVm);
            }
        }

        IsFilteredToolsEmpty = AvailableTools.Count == 0;
    }

    [RelayCommand]
    public async Task RefreshDashboardAsync()
    {
        RefreshTelemetry();
        PopulateAvailableTools();
        await LoadHistoryAsync();
    }

    [RelayCommand]
    private async Task LoadHistoryAsync()
    {
        if (_taskHistoryRepository is null)
        {
            IsLoadingHistory = false;
            IsHistoryEmpty = true;
            HasHistoryItems = false;
            return;
        }

        IsLoadingHistory = true;
        ErrorCode = null;
        CorrelationId = null;
        ClearError();

        var result = await _taskHistoryRepository.QueryAsync(limit: 8);
        _dispatcherService.TryEnqueue(() =>
        {
            IsLoadingHistory = false;
            RecentTasks.Clear();

            if (result.IsFailure)
            {
                ErrorCode = result.Error.Code;
                ErrorMessage = _localizationService.GetString(ErrorCodes.GetResourceKey(result.Error.Code));
                CorrelationId = CorrelationContext.CurrentId;
                IsHistoryEmpty = false;
                HasHistoryItems = false;
                return;
            }

            foreach (var record in result.Value)
            {
                RecentTasks.Add(new DashboardHistoryItemViewModel(record, LaunchById));
            }

            IsHistoryEmpty = RecentTasks.Count == 0;
            HasHistoryItems = RecentTasks.Count > 0;
        });
    }

    [RelayCommand]
    private void LaunchModule(IToolModule? module)
    {
        if (module is not null && _navigationService is not null)
        {
            _navigationService.NavigateTo(module.ViewType);
        }
    }

    [RelayCommand]
    private void LaunchById(string? idFragment)
    {
        if (string.IsNullOrWhiteSpace(idFragment)) return;
        var normalized = idFragment.Split('.')[0];
        var module = _toolRegistry.Modules.FirstOrDefault(m =>
            m.IsEnabled &&
            (m.Id.Equals(idFragment, StringComparison.OrdinalIgnoreCase) ||
             m.Id.Contains(normalized, StringComparison.OrdinalIgnoreCase)));
        LaunchModule(module);
    }

    [RelayCommand]
    private async Task PickQuickHashFileAsync()
    {
        if (_filePickerService is null) return;
        var pickResult = await _filePickerService.PickSingleFileAsync(["*"]);
        if (pickResult.IsSuccess && !string.IsNullOrWhiteSpace(pickResult.Value))
        {
            await ComputeQuickHashAsync(pickResult.Value);
        }
    }

    [RelayCommand]
    private void CancelQuickHash()
    {
        _quickHashCts?.Cancel();
    }

    [RelayCommand]
    private void CopyQuickHash()
    {
        if (string.IsNullOrEmpty(QuickHashResult) || _clipboardService is null) return;
        _clipboardService.CopyText(QuickHashResult);
        _notificationService?.ShowToast(
            _localizationService.GetString(LocalizationKeys.Dashboard_QuickHash_CopyHash),
            QuickHashFileName,
            DialogSeverity.Success);
    }

    [RelayCommand]
    private void OpenInChecksum()
    {
        if (!string.IsNullOrWhiteSpace(_lastQuickHashFilePath))
        {
            _handoffService?.SetPendingFiles([_lastQuickHashFilePath]);
        }
        LaunchById("checksum");
    }

    public async Task HandleDroppedPathsAsync(IReadOnlyList<string> paths)
    {
        if (paths is null || paths.Count == 0) return;

        if (paths.Count == 1)
        {
            var dirRes = _fileSystemService is not null
                ? await _fileSystemService.DirectoryExistsAsync(paths[0])
                : Result.Success(false);
            bool isDir = dirRes.IsSuccess && dirRes.Value;

            if (isDir)
            {
                _handoffService?.SetPendingFolder(paths[0]);
                LaunchById("filetools");
                return;
            }

            await ComputeQuickHashAsync(paths[0]);
            return;
        }

        _handoffService?.SetPendingFiles(paths);
        LaunchById("batchrename");
    }

    private async Task ComputeQuickHashAsync(string filePath)
    {
        if (_checksumService is null)
        {
            _handoffService?.SetPendingFiles([filePath]);
            LaunchById("checksum");
            return;
        }

        _quickHashCts?.Cancel();
        _quickHashCts?.Dispose();
        _quickHashCts = new CancellationTokenSource();
        var token = _quickHashCts.Token;

        _lastQuickHashFilePath = filePath;
        QuickHashFileName = Path.GetFileName(filePath);
        QuickHashResult = string.Empty;
        QuickHashProgress = 0;
        QuickHashStatusText = QuickHashFileName;
        IsQuickHashing = true;
        ErrorCode = null;
        CorrelationId = null;
        ClearError();

        var sw = Stopwatch.StartNew();
        var progress = (IProgress<double>)new Progress<double>(pct =>
        {
            _dispatcherService.TryEnqueue(() => QuickHashProgress = pct);
        });

        Result<FileHashResult> hashResult;
        if (_backgroundTaskRunner is not null)
        {
            hashResult = await _backgroundTaskRunner.RunAsync(
                "dashboard.quickhash",
                async (taskProgress, ct) =>
                {
                    var bridged = new Progress<double>(p =>
                    {
                        progress.Report(p);
                        taskProgress.Report(new TaskProgressReport(string.Empty, "dashboard.quickhash", p, 0, 100, QuickHashFileName));
                    });
                    return await _checksumService.ComputeFileHashAsync(filePath, SupportedHashAlgorithm.Sha256, bridged, ct);
                },
                cancellationToken: token);
        }
        else
        {
            hashResult = await _checksumService.ComputeFileHashAsync(filePath, SupportedHashAlgorithm.Sha256, progress, token);
        }

        sw.Stop();

        if (_taskHistoryRepository is not null && !token.IsCancellationRequested)
        {
            await _taskHistoryRepository.RecordAsync(new TaskHistoryRecord(
                Guid.NewGuid().ToString("N"),
                "dashboard.quickhash",
                CorrelationContext.CurrentId,
                hashResult.IsSuccess ? "Succeeded" : "Failed",
                hashResult.IsSuccess ? 1 : 0,
                sw.ElapsedMilliseconds,
                hashResult.IsFailure ? hashResult.Error.Code : null,
                DateTimeOffset.UtcNow));
        }

        _dispatcherService.TryEnqueue(() =>
        {
            IsQuickHashing = false;
            if (hashResult.IsSuccess)
            {
                QuickHashResult = hashResult.Value.HexDigest;
                QuickHashProgress = 100;
            }
            else if (hashResult.Error.Code != ErrorCodes.INTERNAL_CANCELLED)
            {
                ErrorCode = hashResult.Error.Code;
                ErrorMessage = _localizationService.GetString(ErrorCodes.GetResourceKey(hashResult.Error.Code));
                CorrelationId = CorrelationContext.CurrentId;
            }
        });

        await LoadHistoryAsync();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _toolRegistry.ModulesChanged -= OnModulesChanged;
        _localizationService.LanguageChanged -= OnLanguageChanged;
        if (_backgroundTaskRunner is not null)
        {
            _backgroundTaskRunner.ActiveJobCountChanged -= OnActiveJobCountChanged;
        }

        _quickHashCts?.Cancel();
        _quickHashCts?.Dispose();
        GC.SuppressFinalize(this);
    }
}
