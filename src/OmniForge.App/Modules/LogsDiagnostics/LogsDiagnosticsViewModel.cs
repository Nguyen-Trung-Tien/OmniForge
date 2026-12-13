using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OmniForge.Core.Common;
using OmniForge.Core.Contracts;
using OmniForge.Core.Models;

namespace OmniForge.App.Modules.LogsDiagnostics;

public sealed partial class LogEntryViewModel : ObservableObject
{
    public string Timestamp { get; }
    public string Level { get; }
    public string Category { get; }
    public string Message { get; }
    public string CorrelationId { get; }
    public string RawLine { get; }
    public bool HasCorrelationId => !string.IsNullOrWhiteSpace(CorrelationId);
    public IRelayCommand CopyEntryCommand { get; }
    public IRelayCommand CopyCorrelationIdCommand { get; }

    public LogEntryViewModel(LogEntryModel model, Action<string> copyAction)
    {
        Timestamp = model.Timestamp;
        Level = model.Level;
        Category = model.Category;
        Message = model.Message;
        CorrelationId = model.CorrelationId;
        RawLine = model.RawLine;
        CopyEntryCommand = new RelayCommand(() => copyAction(RawLine));
        CopyCorrelationIdCommand = new RelayCommand(() => copyAction(CorrelationId));
    }
}

public sealed partial class LogsDiagnosticsViewModel : ToolViewModelBase, IDisposable
{
    private readonly ILogsDiagnosticsService _logsService;
    private readonly IClipboardService? _clipboardService;
    private readonly IDispatcherService? _dispatcherService;
    private readonly ILocalizationService? _localizationService;
    private readonly IFileSystemService? _fileSystemService;
    private readonly INotificationService? _notificationService;

    private List<LogEntryViewModel> _allEntries = [];
    private CancellationTokenSource? _loadCts;
    private bool _disposed;

    public BulkObservableCollection<LogEntryViewModel> FilteredEntries { get; } = [];

    [ObservableProperty]
    public partial bool IsLoading { get; set; }

    [ObservableProperty]
    public partial bool IsEmpty { get; set; }

    [ObservableProperty]
    public partial bool IsFilteredEmpty { get; set; }

    [ObservableProperty]
    public partial bool HasEntries { get; set; }

    [ObservableProperty]
    public partial string SearchQuery { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string SelectedSeverity { get; set; } = "All";

    [ObservableProperty]
    public partial string? ErrorCode { get; set; }

    [ObservableProperty]
    public partial string? CorrelationId { get; set; }

    public LogsDiagnosticsViewModel(
        ILogsDiagnosticsService logsService,
        IClipboardService? clipboardService = null,
        IDispatcherService? dispatcherService = null,
        ILocalizationService? localizationService = null,
        IFileSystemService? fileSystemService = null,
        INotificationService? notificationService = null)
    {
        _logsService = logsService ?? throw new ArgumentNullException(nameof(logsService));
        _clipboardService = clipboardService;
        _dispatcherService = dispatcherService;
        _localizationService = localizationService;
        _fileSystemService = fileSystemService;
        _notificationService = notificationService;

        _ = LoadLogsAsync();
    }

    partial void OnSearchQueryChanged(string value) => ApplyFilter();
    partial void OnSelectedSeverityChanged(string value) => ApplyFilter();

    [RelayCommand]
    private void SetSeverityFilter(string? severity)
    {
        SelectedSeverity = string.IsNullOrWhiteSpace(severity) ? "All" : severity;
    }

    [RelayCommand]
    private void ClearFilter()
    {
        SearchQuery = string.Empty;
        SelectedSeverity = "All";
    }

    [RelayCommand]
    public async Task LoadLogsAsync()
    {
        _loadCts?.Cancel();
        _loadCts?.Dispose();
        _loadCts = new CancellationTokenSource();
        var token = _loadCts.Token;

        IsLoading = true;
        IsEmpty = false;
        IsFilteredEmpty = false;
        HasEntries = false;
        ErrorCode = null;
        CorrelationId = null;
        ClearError();

        var result = await _logsService.ReadRecentLogsAsync(500, token);
        Enqueue(() =>
        {
            IsLoading = false;
            if (result.IsFailure)
            {
                if (result.Error.Code != ErrorCodes.INTERNAL_CANCELLED)
                {
                    ErrorCode = result.Error.Code;
                    ErrorMessage = _localizationService?.GetString(ErrorCodes.GetResourceKey(result.Error.Code)) ?? result.Error.Code;
                    CorrelationId = CorrelationContext.CurrentId;
                }
                return;
            }

            _allEntries = result.Value.Select(e => new LogEntryViewModel(e, CopyText)).ToList();
            IsEmpty = _allEntries.Count == 0;
            ApplyFilter();
        });
    }

    private void ApplyFilter()
    {
        if (_allEntries.Count == 0)
        {
            FilteredEntries.ReplaceAll([]);
            HasEntries = false;
            IsFilteredEmpty = false;
            return;
        }

        var query = SearchQuery?.Trim() ?? string.Empty;
        var sev = SelectedSeverity?.Trim() ?? "All";

        IEnumerable<LogEntryViewModel> filtered = _allEntries;

        if (!string.Equals(sev, "All", StringComparison.OrdinalIgnoreCase))
        {
            filtered = filtered.Where(e => e.Level.Contains(sev, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrEmpty(query))
        {
            filtered = filtered.Where(e =>
                e.Message.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                e.CorrelationId.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                e.Category.Contains(query, StringComparison.OrdinalIgnoreCase));
        }

        var list = filtered.ToList();
        FilteredEntries.ReplaceAll(list);
        HasEntries = list.Count > 0;
        IsFilteredEmpty = _allEntries.Count > 0 && list.Count == 0;
    }

    [RelayCommand]
    private async Task OpenLogsFolderAsync() => await OpenFolderAsync(_logsService.GetLogsFolderPath());

    [RelayCommand]
    private async Task OpenBackupsFolderAsync() => await OpenFolderAsync(_logsService.GetBackupsFolderPath());

    private async Task OpenFolderAsync(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        bool exists = _fileSystemService is not null
            ? (await _fileSystemService.DirectoryExistsAsync(path)) is { IsSuccess: true, Value: true }
            : await Task.Run(() => Directory.Exists(path));

        if (!exists)
        {
            await Task.Run(() => Directory.CreateDirectory(path));
        }

        try
        {
            Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true });
        }
        catch
        {
        }
    }

    private void CopyText(string text)
    {
        if (_clipboardService is null || string.IsNullOrWhiteSpace(text)) return;
        _clipboardService.CopyText(text);
        _notificationService?.ShowToast("Copied", text[..Math.Min(32, text.Length)], DialogSeverity.Success);
    }

    private void Enqueue(Action action)
    {
        if (_dispatcherService is not null) _dispatcherService.TryEnqueue(action);
        else action();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _loadCts?.Cancel();
        _loadCts?.Dispose();
        GC.SuppressFinalize(this);
    }
}
