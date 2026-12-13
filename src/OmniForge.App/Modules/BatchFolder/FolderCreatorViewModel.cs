using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Xaml.Controls;
using OmniForge.App.Controls.Dialogs;
using OmniForge.App.Controls.Shared;
using OmniForge.Core.Common;
using OmniForge.Core.Contracts;
using OmniForge.Core.Models;
using OmniForge.Core.Modules.FolderCreator;

namespace OmniForge.App.Modules.BatchFolder;

/// <summary>
/// ViewModel governing the Batch Folder Creator module.
/// Manages input parsing, real-time debounced preview, collision resolution,
/// folder selection, and asynchronous creation with fault isolation.
/// </summary>
public sealed record FolderTemplatePresetPayload(
    string RawInputText,
    FolderInputMode InputMode,
    FolderConflictResolution ConflictResolution,
    int StartSequence);

public partial class FolderCreatorViewModel : ToolViewModelBase, IDirtyStateAware, IDisposable
{
    private const string ModuleKey = "batchfolder";

    private readonly IBatchFolderService _folderService;
    private readonly IFilePickerService _filePickerService;
    private readonly IDispatcherService _dispatcherService;
    private readonly IClipboardService? _clipboardService;
    private readonly IDialogService? _dialogService;
    private readonly INotificationService? _notificationService;
    private readonly IFileSystemService? _fileSystemService;
    private readonly IUndoJournalRepository? _undoJournalRepository;
    private readonly IToolPresetRepository? _presetRepository;
    private readonly ITaskHistoryRepository? _taskHistoryRepository;
    private readonly IBackgroundTaskRunner? _backgroundTaskRunner;
    private readonly ILocalizationService? _localizationService;

    private CancellationTokenSource? _debounceCts;
    private IReadOnlyList<FolderItemNode> _lastPlannedItems = [];
    private int _lastLineCount = 1;
    private string? _activeUndoJournalId;
    private int _activeUndoCount;
    private bool _hasUnsavedChanges;
    private bool _isLoadingPreset;

    public void Dispose()
    {
        _debounceCts?.Cancel();
        _debounceCts?.Dispose();
        _debounceCts = null;
        GC.SuppressFinalize(this);
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanCreate))]
    public partial string RootDirectory { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool RootDirectoryExists { get; set; }

    public ObservableCollection<ToolPresetRecord> Presets { get; } = [];

    [ObservableProperty]
    public partial ToolPresetRecord? SelectedPreset { get; set; }

    [ObservableProperty]
    public partial string? ErrorCode { get; set; }

    [ObservableProperty]
    public partial string? CorrelationId { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanUndo))]
    public partial string UndoStatusText { get; set; } = "Undo Last";

    public bool CanUndo => !string.IsNullOrEmpty(_activeUndoJournalId) && IsNotBusy;

    public bool HasUnsavedChanges => _hasUnsavedChanges;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanCreate))]
    public partial string RawInputText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string LineNumbersText { get; set; } = "1";

    [ObservableProperty]
    public partial FolderInputMode InputMode { get; set; } = FolderInputMode.TreeHierarchy;

    [ObservableProperty]
    public partial bool IsTreeMode { get; set; } = true;

    [ObservableProperty]
    public partial bool IsFlatMode { get; set; }

    [ObservableProperty]
    public partial FolderConflictResolution ConflictResolution { get; set; } = FolderConflictResolution.SkipExisting;

    [ObservableProperty]
    public partial int ConflictResolutionIndex { get; set; } = 0;

    [ObservableProperty]
    public partial int StartSequence { get; set; } = 1;

    [ObservableProperty]
    public partial int TotalFoldersCount { get; set; }

    [ObservableProperty]
    public partial int NewFoldersCount { get; set; }

    [ObservableProperty]
    public partial int ExistingFoldersCount { get; set; }

    [ObservableProperty]
    public partial int ErrorsCount { get; set; }

    [ObservableProperty]
    public partial string DryRunSummaryText { get; set; } = "Enter folder hierarchy to preview.";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPreviewEmpty))]
    public partial bool HasPreviewItems { get; set; }

    public bool IsPreviewEmpty => !HasPreviewItems;

    [ObservableProperty]
    public partial string ExecutionResultSummary { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool HasExecutionSummary { get; set; }

    [ObservableProperty]
    public partial string QuickAddFolderName { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool QuickAddAsSubfolder { get; set; }

    [ObservableProperty]
    public partial string SeriesPattern { get; set; } = "Lesson_{seq:2}";

    [ObservableProperty]
    public partial int SeriesCount { get; set; } = 10;

    [ObservableProperty]
    public partial bool AppendSeriesToExisting { get; set; } = true;

    [ObservableProperty]
    public partial string SeriesPreviewSampleText { get; set; } = "Preview: Lesson_01, Lesson_02 ... Lesson_10";

    [ObservableProperty]
    public partial string SearchFilterText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string PrefixText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string SuffixText { get; set; } = string.Empty;

    // --- Import Modal States ---
    [ObservableProperty]
    public partial bool IsImportModalOpen { get; set; }

    [ObservableProperty]
    public partial int ImportTabIndex { get; set; }

    [ObservableProperty]
    public partial string ImportFilePath { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ImportFileStatusText { get; set; } = "No file selected. Supports .xlsx, .csv, .tsv, .txt";

    [ObservableProperty]
    public partial string ImportPayloadText { get; set; } = string.Empty;

    public BulkObservableCollection<string> ImportPreviewItems { get; } = [];

    [ObservableProperty]
    public partial bool HasImportPreview { get; set; }

    [ObservableProperty]
    public partial string ImportPreviewSummary { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsImportReplaceMode { get; set; } = true;

    [ObservableProperty]
    public partial bool IsImportAppendMode { get; set; }

    [ObservableProperty]
    public partial bool ImportSanitizeCharacters { get; set; } = true;

    [ObservableProperty]
    public partial string FormattedTreeDiagram { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsTextDiagramView { get; set; }

    [ObservableProperty]
    public partial bool IsVisualTreeView { get; set; } = true;

    [ObservableProperty]
    public partial bool IsDiagramCopied { get; set; }

    public BulkObservableCollection<TreeViewNode> PreviewTreeNodes { get; } = [];

    public bool CanCreate => !string.IsNullOrWhiteSpace(RootDirectory) &&
                             !string.IsNullOrWhiteSpace(RawInputText) &&
                             TotalFoldersCount > 0 &&
                             IsNotBusy;

    public FolderCreatorViewModel(
        IBatchFolderService folderService,
        IFilePickerService filePickerService,
        IDispatcherService dispatcherService,
        IClipboardService? clipboardService = null,
        IDialogService? dialogService = null,
        INotificationService? notificationService = null,
        IFileSystemService? fileSystemService = null,
        IUndoJournalRepository? undoJournalRepository = null,
        IToolPresetRepository? presetRepository = null,
        ITaskHistoryRepository? taskHistoryRepository = null,
        IBackgroundTaskRunner? backgroundTaskRunner = null,
        ILocalizationService? localizationService = null)
    {
        _folderService = folderService ?? throw new ArgumentNullException(nameof(folderService));
        _filePickerService = filePickerService ?? throw new ArgumentNullException(nameof(filePickerService));
        _dispatcherService = dispatcherService ?? throw new ArgumentNullException(nameof(dispatcherService));
        _clipboardService = clipboardService;
        _dialogService = dialogService;
        _notificationService = notificationService;
        _fileSystemService = fileSystemService;
        _undoJournalRepository = undoJournalRepository;
        _presetRepository = presetRepository;
        _taskHistoryRepository = taskHistoryRepository;
        _backgroundTaskRunner = backgroundTaskRunner;
        _localizationService = localizationService;

        UndoStatusText = Loc(LocalizationKeys.BatchFolder_Undo, "Undo Last");

        // Default to a safe user Documents subfolder
        string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        RootDirectory = Path.Combine(docs, "OmniForge_Folders");

        // Load default template for immediate user feedback
        _isLoadingPreset = true;
        LoadTemplate("project");
        _isLoadingPreset = false;
        _hasUnsavedChanges = false;
        UpdateSeriesPreviewSample();

        _ = LoadInitialSqlDataAsync();
    }

    private string Loc(string key, string fallback)
    {
        var val = _localizationService?.GetString(key);
        return string.IsNullOrEmpty(val) || val.StartsWith('[') ? fallback : val;
    }

    private async Task LoadInitialSqlDataAsync()
    {
        if (_presetRepository is not null)
        {
            var res = await _presetRepository.ListByModuleAsync(ModuleKey);
            if (res.IsSuccess)
            {
                _dispatcherService.TryEnqueue(() =>
                {
                    Presets.Clear();
                    foreach (var p in res.Value) Presets.Add(p);
                });
            }
        }

        if (_undoJournalRepository is not null)
        {
            var recent = await _undoJournalRepository.ListRecentAsync(ModuleKey, limit: 1);
            if (recent.IsSuccess && recent.Value.Count > 0 &&
                string.Equals(recent.Value[0].Status, "Applied", StringComparison.OrdinalIgnoreCase))
            {
                var detail = await _undoJournalRepository.GetJournalWithEntriesAsync(recent.Value[0].Id);
                if (detail.IsSuccess && detail.Value is { } pair && pair.Entries.Count > 0)
                {
                    _dispatcherService.TryEnqueue(() =>
                    {
                        _activeUndoJournalId = pair.Journal.Id;
                        _activeUndoCount = pair.Entries.Count;
                        UndoStatusText = $"{Loc(LocalizationKeys.BatchFolder_Undo, "Undo Last")} ({_activeUndoCount})";
                        OnPropertyChanged(nameof(CanUndo));
                    });
                }
            }
        }
    }

    partial void OnSelectedPresetChanged(ToolPresetRecord? value)
    {
        if (value is null) return;
        try
        {
            var payload = JsonSerializer.Deserialize<FolderTemplatePresetPayload>(value.PayloadJson);
            if (payload is null) return;
            _isLoadingPreset = true;
            RawInputText = payload.RawInputText;
            InputMode = payload.InputMode;
            ConflictResolution = payload.ConflictResolution;
            StartSequence = payload.StartSequence;
            _isLoadingPreset = false;
            _hasUnsavedChanges = false;
        }
        catch (Exception ex)
        {
            _isLoadingPreset = false;
            ErrorCode = ErrorCodes.VALIDATION_INVALID_JSON_XML;
            ErrorMessage = ex.Message;
            CorrelationId = CorrelationContext.CurrentId;
        }
    }

    [RelayCommand]
    public async Task SavePresetAsync()
    {
        if (_presetRepository is null) return;

        string name = SelectedPreset?.Name ?? string.Empty;
        if (string.IsNullOrWhiteSpace(name) && _dialogService is not null)
        {
            var prompted = await _dialogService.ShowInputPromptAsync(
                Loc(LocalizationKeys.BatchFolder_SavePreset, "Save Preset"),
                Loc(LocalizationKeys.BatchFolder_PresetNamePrompt, "Enter a name for this folder template preset:"),
                initialValue: $"Template {Presets.Count + 1}");
            if (string.IsNullOrWhiteSpace(prompted)) return;
            name = prompted.Trim();
        }
        else if (string.IsNullOrWhiteSpace(name))
        {
            name = $"Template {Presets.Count + 1}";
        }

        var payload = JsonSerializer.Serialize(new FolderTemplatePresetPayload(RawInputText, InputMode, ConflictResolution, StartSequence));
        Result<ToolPresetRecord> result;
        if (SelectedPreset is not null && string.Equals(SelectedPreset.Name, name, StringComparison.OrdinalIgnoreCase))
        {
            result = await _presetRepository.UpdateWithOptimisticLockAsync(SelectedPreset with { PayloadJson = payload, UpdatedUtc = DateTimeOffset.UtcNow });
        }
        else
        {
            result = await _presetRepository.CreateAsync(new ToolPresetRecord(Guid.NewGuid().ToString("N"), ModuleKey, name, payload, false, DateTimeOffset.UtcNow));
        }

        if (result.IsFailure)
        {
            ErrorCode = result.Error.Code;
            ErrorMessage = Loc(ErrorCodes.GetResourceKey(result.Error.Code), result.Error.Code);
            CorrelationId = CorrelationContext.CurrentId;
            return;
        }

        _hasUnsavedChanges = false;
        var list = await _presetRepository.ListByModuleAsync(ModuleKey);
        if (list.IsSuccess)
        {
            _dispatcherService.TryEnqueue(() =>
            {
                Presets.Clear();
                foreach (var p in list.Value) Presets.Add(p);
                SelectedPreset = Presets.FirstOrDefault(p => p.Id == result.Value.Id);
            });
        }
    }

    [RelayCommand]
    private async Task DeletePresetAsync()
    {
        if (_presetRepository is null || SelectedPreset is null) return;
        if (_dialogService is not null)
        {
            var confirm = new ConfirmDialogService(_dialogService);
            if (!await confirm.ConfirmDangerAsync(Loc(LocalizationKeys.BatchFolder_DeletePreset, "Delete Preset"), SelectedPreset.Name)) return;
        }

        var res = await _presetRepository.DeleteAsync(SelectedPreset.Id);
        if (res.IsSuccess)
        {
            SelectedPreset = null;
            var list = await _presetRepository.ListByModuleAsync(ModuleKey);
            if (list.IsSuccess)
            {
                _dispatcherService.TryEnqueue(() =>
                {
                    Presets.Clear();
                    foreach (var p in list.Value) Presets.Add(p);
                });
            }
        }
    }

    public async Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken = default)
    {
        await SavePresetAsync();
        return !_hasUnsavedChanges;
    }

    public void DiscardUnsavedChanges()
    {
        _hasUnsavedChanges = false;
    }

    partial void OnIsVisualTreeViewChanged(bool value)
    {
        if (value && IsTextDiagramView) IsTextDiagramView = false;
    }

    partial void OnIsTextDiagramViewChanged(bool value)
    {
        if (value && IsVisualTreeView) IsVisualTreeView = false;
    }

    [RelayCommand]
    private async Task CopyTreeDiagramAsync()
    {
        if (string.IsNullOrWhiteSpace(FormattedTreeDiagram)) return;

        if (_clipboardService is not null)
        {
            _clipboardService.CopyText(FormattedTreeDiagram);
        }
        else
        {
            var dataPackage = new Windows.ApplicationModel.DataTransfer.DataPackage();
            dataPackage.SetText(FormattedTreeDiagram);
            Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(dataPackage);
        }

        IsDiagramCopied = true;
        await Task.Delay(2000).ConfigureAwait(true);
        IsDiagramCopied = false;
    }

    partial void OnRootDirectoryChanged(string value)
    {
        _ = RefreshRootDirectoryExistsAsync(value);
        TriggerDebouncedPreview();
    }

    private async Task RefreshRootDirectoryExistsAsync(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            RootDirectoryExists = false;
            return;
        }

        if (_fileSystemService is not null)
        {
            var res = await _fileSystemService.DirectoryExistsAsync(path);
            _dispatcherService.TryEnqueue(() => RootDirectoryExists = res.IsSuccess && res.Value);
        }
        else
        {
            bool exists = await Task.Run(() => Directory.Exists(path)).ConfigureAwait(false);
            _dispatcherService.TryEnqueue(() => RootDirectoryExists = exists);
        }
    }

    partial void OnSearchFilterTextChanged(string value) => TriggerDebouncedPreview();

    partial void OnSeriesPatternChanged(string value) => UpdateSeriesPreviewSample();

    partial void OnSeriesCountChanged(int value) => UpdateSeriesPreviewSample();

    partial void OnIsImportReplaceModeChanged(bool value)
    {
        if (value && IsImportAppendMode) IsImportAppendMode = false;
    }

    partial void OnIsImportAppendModeChanged(bool value)
    {
        if (value && IsImportReplaceMode) IsImportReplaceMode = false;
    }

    private void UpdateSeriesPreviewSample()
    {
        int count = Math.Clamp(SeriesCount, 1, 500);
        string pattern = string.IsNullOrWhiteSpace(SeriesPattern) ? "Folder_{seq:2}" : SeriesPattern.Trim();
        if (!TokenEvaluator.HasSequenceToken(pattern))
        {
            pattern = $"{pattern}_{{seq:2}}";
        }

        if (count <= 3)
        {
            var samples = Enumerable.Range(0, count)
                .Select(i => TokenEvaluator.Evaluate(pattern, StartSequence + i));
            SeriesPreviewSampleText = $"Preview: {string.Join(", ", samples)}";
        }
        else
        {
            string first = TokenEvaluator.Evaluate(pattern, StartSequence);
            string second = TokenEvaluator.Evaluate(pattern, StartSequence + 1);
            string last = TokenEvaluator.Evaluate(pattern, StartSequence + count - 1);
            SeriesPreviewSampleText = $"Preview: {first}, {second} ... {last} ({count} folders)";
        }
    }

    partial void OnRawInputTextChanged(string value)
    {
        if (!_isLoadingPreset)
        {
            _hasUnsavedChanges = true;
        }
        UpdateLineNumbers(value);
        TriggerDebouncedPreview();
    }

    partial void OnInputModeChanged(FolderInputMode value)
    {
        IsTreeMode = value == FolderInputMode.TreeHierarchy;
        IsFlatMode = value == FolderInputMode.Flat;
        TriggerDebouncedPreview();
    }

    partial void OnIsTreeModeChanged(bool value)
    {
        if (value && InputMode != FolderInputMode.TreeHierarchy)
        {
            InputMode = FolderInputMode.TreeHierarchy;
        }
    }

    partial void OnIsFlatModeChanged(bool value)
    {
        if (value && InputMode != FolderInputMode.Flat)
        {
            InputMode = FolderInputMode.Flat;
        }
    }

    partial void OnConflictResolutionChanged(FolderConflictResolution value)
    {
        ConflictResolutionIndex = (int)value;
        TriggerDebouncedPreview();
    }

    partial void OnConflictResolutionIndexChanged(int value)
    {
        var target = value switch
        {
            1 => FolderConflictResolution.Overwrite,
            2 => FolderConflictResolution.AppendSuffix,
            _ => FolderConflictResolution.SkipExisting
        };

        if (ConflictResolution != target)
        {
            ConflictResolution = target;
        }
    }

    partial void OnStartSequenceChanged(int value) => TriggerDebouncedPreview();

    private void UpdateLineNumbers(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            if (_lastLineCount != 1)
            {
                _lastLineCount = 1;
                LineNumbersText = "1";
            }
            return;
        }

        int count = 1;
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] == '\n')
            {
                count++;
            }
        }

        if (count == _lastLineCount)
        {
            return;
        }

        _lastLineCount = count;
        const int maxRenderedLineNumbers = 5000;
        int renderCount = Math.Min(count, maxRenderedLineNumbers);

        var sb = new StringBuilder(renderCount * 5);
        for (int i = 1; i <= renderCount; i++)
        {
            if (i > 1) sb.Append('\n');
            sb.Append(i);
        }

        if (count > maxRenderedLineNumbers)
        {
            sb.Append("\n...");
        }

        LineNumbersText = sb.ToString();
    }

    /// <summary>
    /// Debounces preview recalculation to keep typing fluid and responsive at 60+ FPS.
    /// </summary>
    public void TriggerDebouncedPreview()
    {
        _debounceCts?.Cancel();
        _debounceCts?.Dispose();
        _debounceCts = new CancellationTokenSource();

        var token = _debounceCts.Token;

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(180, token).ConfigureAwait(false);
                await RecomputePreviewAsync(token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // Normal when typing rapidly
            }
            catch (Exception ex)
            {
                _dispatcherService.TryEnqueue(() =>
                {
                    ErrorMessage = $"Preview calculation error: {ex.Message}";
                });
            }
        }, token);
    }

    private async Task RecomputePreviewAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(RawInputText) || string.IsNullOrWhiteSpace(RootDirectory))
        {
            _dispatcherService.TryEnqueue(() =>
            {
                PreviewTreeNodes.Clear();
                FormattedTreeDiagram = string.Empty;
                TotalFoldersCount = 0;
                NewFoldersCount = 0;
                ExistingFoldersCount = 0;
                ErrorsCount = 0;
                HasPreviewItems = false;
                DryRunSummaryText = "Enter folder names and choose target root folder.";
                OnPropertyChanged(nameof(CanCreate));
            });
            return;
        }

        var dryRunResult = _folderService.InspectDryRun(
            RootDirectory,
            RawInputText,
            InputMode,
            ConflictResolution,
            StartSequence);

        if (cancellationToken.IsCancellationRequested)
        {
            return;
        }

        if (dryRunResult.IsFailure)
        {
            _dispatcherService.TryEnqueue(() =>
            {
                PreviewTreeNodes.Clear();
                FormattedTreeDiagram = string.Empty;
                TotalFoldersCount = 0;
                NewFoldersCount = 0;
                ExistingFoldersCount = 0;
                ErrorsCount = 1;
                HasPreviewItems = false;
                DryRunSummaryText = $"Preview Error: {dryRunResult.Error.Message}";
                ErrorMessage = dryRunResult.Error.Message;
                OnPropertyChanged(nameof(CanCreate));
            });
            return;
        }

        var result = dryRunResult.Value;

        var displayedNodes = !string.IsNullOrWhiteSpace(SearchFilterText)
            ? FilterNodes(result.RootNodes, SearchFilterText.Trim())
            : result.RootNodes;

        string rootName = !string.IsNullOrWhiteSpace(RootDirectory)
            ? Path.GetFileName(RootDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
            : "Root";
        if (string.IsNullOrWhiteSpace(rootName)) rootName = "Root";

        const int maxDiagramFolders = 2500;
        string diagram = result.TotalCount <= maxDiagramFolders
            ? FolderParser.GenerateTreeDiagram(rootName, displayedNodes, includeRoot: true, showStatusBadges: true)
            : $"[Tree text diagram omitted for {result.TotalCount:N0} folders to preserve UI responsiveness. Visual Tree and Folder Creation remain active.]";

        // TreeViewNode is a WinUI DependencyObject and MUST be created on the UI thread
        _dispatcherService.TryEnqueue(() =>
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return;
            }

            _lastPlannedItems = result.AllItems;

            var builtNodes = new List<TreeViewNode>(displayedNodes.Count);
            foreach (var rootModel in displayedNodes)
            {
                builtNodes.Add(FolderPreviewNode.FromModel(rootModel));
            }
            PreviewTreeNodes.ReplaceAll(builtNodes);

            FormattedTreeDiagram = diagram;
            TotalFoldersCount = result.TotalCount;
            NewFoldersCount = result.NewCount;
            ExistingFoldersCount = result.ExistingCount;
            ErrorsCount = result.InvalidCount;
            HasPreviewItems = result.TotalCount > 0;
            ErrorMessage = result.ValidationErrors.Count > 0 ? string.Join("; ", result.ValidationErrors) : null;

            DryRunSummaryText = $"Planned: {result.TotalCount} folders ({result.NewCount} new, {result.ExistingCount} existing, {result.SuffixAppendedCount} renamed suffix).";
            OnPropertyChanged(nameof(CanCreate));
        });
    }

    private static List<FolderItemNode> FilterNodes(IReadOnlyList<FolderItemNode> nodes, string filter)
    {
        var matching = new List<FolderItemNode>();
        foreach (var node in nodes)
        {
            var filteredChildren = FilterNodes(node.Children, filter);
            bool selfMatches = node.EvaluatedName.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                               node.RelativePath.Contains(filter, StringComparison.OrdinalIgnoreCase);

            if (selfMatches || filteredChildren.Count > 0)
            {
                var clone = new FolderItemNode
                {
                    RawText = node.RawText,
                    EvaluatedName = node.EvaluatedName,
                    RelativePath = node.RelativePath,
                    FullPath = node.FullPath,
                    IndentLevel = node.IndentLevel,
                    LineNumber = node.LineNumber,
                    Status = node.Status,
                    ErrorMessage = node.ErrorMessage
                };
                foreach (var c in filteredChildren) clone.AddChild(c);
                matching.Add(clone);
            }
        }
        return matching;
    }

    [RelayCommand]
    private async Task BrowseRootFolderAsync(CancellationToken cancellationToken)
    {
        var pickResult = await _filePickerService.PickFolderAsync(cancellationToken);
        if (pickResult.IsSuccess && !string.IsNullOrWhiteSpace(pickResult.Value))
        {
            RootDirectory = pickResult.Value;
        }
    }

    [RelayCommand]
    private async Task OpenRootFolderAsync()
    {
        if (string.IsNullOrWhiteSpace(RootDirectory))
        {
            return;
        }

        try
        {
            await Task.Run(() =>
            {
                if (!Directory.Exists(RootDirectory))
                {
                    Directory.CreateDirectory(RootDirectory);
                }
            });

            Process.Start(new ProcessStartInfo
            {
                FileName = RootDirectory,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Unable to open folder: {ex.Message}";
        }
    }

    [RelayCommand]
    private void InsertToken(string token)
    {
        if (string.IsNullOrEmpty(token))
        {
            return;
        }

        RawInputText = string.IsNullOrEmpty(RawInputText) ? token : $"{RawInputText}{token}";
    }

    [RelayCommand]
    private void LoadTemplate(string templateType)
    {
        RawInputText = FolderParser.GetPresetTemplate(templateType);
        StatusMessage = $"Loaded '{templateType}' folder template.";
    }

    [RelayCommand]
    private void ClearInput()
    {
        if (string.IsNullOrWhiteSpace(RawInputText)) return;

        RequestConfirmation(
            title: "Confirm Clear Folder Structure",
            message: "Are you sure you want to clear all folder rows in the editor?",
            onConfirmedAction: _ =>
            {
                RawInputText = string.Empty;
                HasExecutionSummary = false;
                ExecutionResultSummary = string.Empty;
                SuccessMessage = "Cleared folder editor content.";
                return Task.CompletedTask;
            });
    }

    [RelayCommand]
    private void QuickAddFolder()
    {
        if (string.IsNullOrWhiteSpace(QuickAddFolderName))
        {
            return;
        }

        var newEntries = FolderParser.ParseBulkAddInput(QuickAddFolderName, QuickAddAsSubfolder);
        if (newEntries.Count == 0)
        {
            return;
        }

        string appendedText = string.Join(Environment.NewLine, newEntries);
        RawInputText = string.IsNullOrWhiteSpace(RawInputText)
            ? appendedText
            : $"{RawInputText.TrimEnd('\r', '\n')}{Environment.NewLine}{appendedText}";

        QuickAddFolderName = string.Empty;
        StatusMessage = $"Added {newEntries.Count} folder(s) to list.";
    }

    [RelayCommand]
    private void ApplyPrefixSuffix()
    {
        if (string.IsNullOrWhiteSpace(RawInputText)) return;
        if (string.IsNullOrEmpty(PrefixText) && string.IsNullOrEmpty(SuffixText)) return;

        RawInputText = FolderParser.ApplyPrefixSuffix(RawInputText, PrefixText, SuffixText);
        StatusMessage = $"Applied prefix '{PrefixText}' and suffix '{SuffixText}' to all folder rows.";
        PrefixText = string.Empty;
        SuffixText = string.Empty;
    }

    [RelayCommand]
    private async Task OpenImportModalAsync()
    {
        ImportTabIndex = 0;
        ImportFilePath = string.Empty;
        ImportFileStatusText = "No file selected. Supports .xlsx, .csv, .tsv, .txt";
        ImportPreviewItems.Clear();
        HasImportPreview = false;
        ImportPreviewSummary = string.Empty;
        ImportPayloadText = string.Empty;
        IsImportReplaceMode = true;
        IsImportAppendMode = false;
        ImportSanitizeCharacters = true;

        if (_dialogService is null)
        {
            IsImportModalOpen = true;
            return;
        }

        var loc = OmniForge.App.Helpers.LocalizationManager.Current;
        SmartImportDialogModel? model = null;
        model = new SmartImportDialogModel
        {
            Title = loc?["BatchFolder_ImportModalTitle"] ?? "Smart Import",
            Subtitle = loc?["BatchFolder_ImportModalSubtitle"] ?? "Import folder structure from Excel, CSV, TXT or paste",
            TabFileLabel = loc?["BatchFolder_ImportTabFile"] ?? "From File",
            TabPasteLabel = loc?["BatchFolder_ImportTabPaste"] ?? "Paste Text",
            ChooseFileLabel = loc?["BatchFolder_ImportChooseFile"] ?? "Choose File",
            PasteTipLabel = loc?["BatchFolder_ImportPasteTip"] ?? "Enter one folder path per line",
            PastePlaceholder = "Folder1\nFolder2/SubA\nFolder2/SubB",
            ModeLabel = loc?["BatchFolder_ImportOptionMode"] ?? "Import Mode",
            ReplaceLabel = loc?["BatchFolder_ImportReplace"] ?? "Replace existing",
            AppendLabel = loc?["BatchFolder_ImportAppend"] ?? "Append to existing",
            SanitizeLabel = loc?["BatchFolder_ImportSanitize"] ?? "Sanitize invalid path characters",
            ShowSanitizeOption = true,
            FileStatusText = ImportFileStatusText,
            PickFileAsync = async () =>
            {
                await PickImportFileAsync(CancellationToken.None);
                if (model is not null)
                {
                    model.FileStatusText = ImportFileStatusText;
                    model.HasPreview = HasImportPreview;
                    model.PreviewSummary = ImportPreviewSummary;
                    model.PreviewItems = ImportPreviewItems.ToList();
                }
            }
        };

        var content = new SmartImportDialogContent(model);
        bool confirmed = await _dialogService.ShowCustomModalAsync(
            string.Empty,
            content,
            primaryButtonText: loc?["BatchFolder_ImportConfirm"] ?? "Import",
            closeButtonText: loc?["BatchFolder_ImportCancel"] ?? "Cancel");

        if (confirmed)
        {
            ImportTabIndex = model.TabIndex;
            ImportPayloadText = model.PayloadText;
            IsImportReplaceMode = model.IsReplaceMode;
            IsImportAppendMode = !model.IsReplaceMode;
            ImportSanitizeCharacters = model.SanitizeCharacters;
            await ExecuteImportAsync();
        }
    }

    [RelayCommand]
    private void CloseImportModal()
    {
        IsImportModalOpen = false;
    }

    [RelayCommand]
    private async Task PickImportFileAsync(CancellationToken cancellationToken)
    {
        var pickResult = await _filePickerService.PickSingleFileAsync(
            [".xlsx", ".csv", ".tsv", ".txt"],
            cancellationToken);

        if (pickResult.IsFailure || string.IsNullOrWhiteSpace(pickResult.Value))
        {
            return;
        }

        string path = pickResult.Value;
        ImportFilePath = path;
        ImportFileStatusText = Path.GetFileName(path);

        var parseResult = await _folderService.ImportFolderListFromFileAsync(path, cancellationToken);
        if (parseResult.IsFailure)
        {
            ErrorMessage = parseResult.Error.Message;
            ImportFileStatusText = $"Error reading file: {parseResult.Error.Message}";
            ImportPreviewItems.Clear();
            HasImportPreview = false;
            return;
        }

        ImportPreviewItems.ReplaceAll(parseResult.Value.Take(100));

        HasImportPreview = parseResult.Value.Count > 0;
        ImportPreviewSummary = $"Loaded {parseResult.Value.Count} folder(s) ready to import (showing first {ImportPreviewItems.Count}):";
    }

    [RelayCommand]
    private async Task ExecuteImportAsync()
    {
        IReadOnlyList<string> itemsToImport = [];

        if (ImportTabIndex == 0) // File Tab
        {
            bool fileExists = false;
            if (!string.IsNullOrWhiteSpace(ImportFilePath))
            {
                if (_fileSystemService is not null)
                {
                    var res = await _fileSystemService.FileExistsAsync(ImportFilePath);
                    fileExists = res.IsSuccess && res.Value;
                }
                else
                {
                    fileExists = await Task.Run(() => File.Exists(ImportFilePath));
                }
            }

            if (!fileExists)
            {
                ErrorMessage = "Please select a valid Excel or text file first.";
                return;
            }

            var result = await _folderService.ImportFolderListFromFileAsync(ImportFilePath);
            if (result.IsFailure)
            {
                ErrorMessage = result.Error.Message;
                return;
            }
            itemsToImport = result.Value;
        }
        else // Paste Tab
        {
            if (string.IsNullOrWhiteSpace(ImportPayloadText))
            {
                ErrorMessage = "Please paste or enter folder names first.";
                return;
            }

            var result = _folderService.ParseFolderListFromText(ImportPayloadText, ImportSanitizeCharacters);
            if (result.IsFailure)
            {
                ErrorMessage = result.Error.Message;
                return;
            }
            itemsToImport = result.Value;
        }

        if (itemsToImport.Count == 0)
        {
            ErrorMessage = "No valid folder items to import.";
            return;
        }

        string formattedText = string.Join(Environment.NewLine, itemsToImport);

        if (IsImportReplaceMode || string.IsNullOrWhiteSpace(RawInputText))
        {
            RawInputText = formattedText;
        }
        else
        {
            RawInputText = $"{RawInputText.TrimEnd('\r', '\n')}{Environment.NewLine}{formattedText}";
        }

        IsImportModalOpen = false;
        SuccessMessage = $"Successfully imported {itemsToImport.Count} folder item(s).";
        _notificationService?.ShowToast(SuccessMessage, severity: DialogSeverity.Success);
    }

    [RelayCommand]
    private void GenerateSeries()
    {
        RawInputText = FolderParser.GenerateSeriesText(
            SeriesPattern,
            SeriesCount,
            StartSequence,
            AppendSeriesToExisting,
            RawInputText);

        StatusMessage = $"Generated {Math.Clamp(SeriesCount, 1, 500)} folders using pattern '{SeriesPattern}'.";
    }

    [RelayCommand]
    private void IndentAll()
    {
        RawInputText = FolderParser.AdjustIndentation(RawInputText, 2);
        StatusMessage = "Indented all lines (+2 spaces).";
    }

    [RelayCommand]
    private void OutdentAll()
    {
        RawInputText = FolderParser.AdjustIndentation(RawInputText, -2);
        StatusMessage = "Outdented all lines (-2 spaces).";
    }

    [RelayCommand]
    private void CleanAndSortLines(string? mode)
    {
        bool sort = string.Equals(mode, "sort", StringComparison.OrdinalIgnoreCase);
        RawInputText = FolderParser.NormalizeLines(RawInputText, sort);
        StatusMessage = sort ? "Cleaned and sorted lines alphabetically." : "Removed blank lines and trimmed whitespace.";
    }

    [RelayCommand]
    private void ExpandAllPreview()
    {
        SetExpansionRecursive(PreviewTreeNodes, true);
    }

    [RelayCommand]
    private void CollapseAllPreview()
    {
        SetExpansionRecursive(PreviewTreeNodes, false);
    }

    private static void SetExpansionRecursive(IEnumerable<TreeViewNode> nodes, bool isExpanded)
    {
        foreach (var node in nodes)
        {
            node.IsExpanded = isExpanded;
            if (node.Children.Count > 0)
            {
                SetExpansionRecursive(node.Children, isExpanded);
            }
        }
    }

    [RelayCommand]
    private void RefreshPreview()
    {
        TriggerDebouncedPreview();
    }

    [RelayCommand(CanExecute = nameof(CanCreate))]
    private async Task CreateFoldersAsync()
    {
        if (_lastPlannedItems.Count == 0)
        {
            ErrorCode = ErrorCodes.VALIDATION_EMPTY_INPUT;
            ErrorMessage = Loc(ErrorCodes.GetResourceKey(ErrorCodes.VALIDATION_EMPTY_INPUT), "No folders planned for creation.");
            CorrelationId = CorrelationContext.CurrentId;
            return;
        }

        var pathGuard = _folderService.ValidatePlannedPaths(RootDirectory, _lastPlannedItems);
        if (pathGuard.IsFailure)
        {
            ErrorCode = pathGuard.Error.Code;
            ErrorMessage = Loc(ErrorCodes.GetResourceKey(pathGuard.Error.Code), pathGuard.Error.Code);
            CorrelationId = CorrelationContext.CurrentId;
            return;
        }

        if (_dialogService is not null)
        {
            var confirm = new ConfirmDialogService(_dialogService);
            string title = Loc(LocalizationKeys.BatchFolder_ConfirmCreateTitle, "Confirm Batch Folder Creation");
            string msg = string.Format(
                CultureInfo.InvariantCulture,
                Loc(LocalizationKeys.BatchFolder_ConfirmCreateMsg, "Create {0} folder(s) ({1} new, {2} existing) inside '{3}'?"),
                TotalFoldersCount,
                NewFoldersCount,
                ExistingFoldersCount,
                RootDirectory);

            bool ok = await confirm.ConfirmAsync(
                title,
                msg,
                Loc(LocalizationKeys.BatchFolder_BtnCreate, "Create Folders"),
                Loc(LocalizationKeys.Common_Cancel, "Cancel"));
            if (!ok) return;
        }

        await ExecuteCreateFoldersConfirmedAsync(CancellationToken.None);
    }

    private async Task ExecuteCreateFoldersConfirmedAsync(CancellationToken cancellationToken)
    {
        HasExecutionSummary = false;
        ExecutionResultSummary = string.Empty;
        ErrorCode = null;
        CorrelationId = null;

        var planned = _lastPlannedItems.Where(i => i.Status is FolderItemStatus.PlannedNew or FolderItemStatus.SuffixAppended).Select(i => i.FullPath).ToList();
        var sw = Stopwatch.StartNew();

        Result<FolderExecutionSummary>? execResult = null;
        if (_backgroundTaskRunner is not null)
        {
            IsBusy = true;
            IsIndeterminate = false;
            execResult = await _backgroundTaskRunner.RunAsync(
                ModuleKey,
                async (taskProgress, ct) =>
                {
                    var progress = new Progress<BatchProgressReport>(report =>
                    {
                        ReportProgress(report.Percentage, $"{report.CurrentItemName} ({report.ProcessedItems}/{report.TotalItems})");
                        taskProgress.Report(new TaskProgressReport(string.Empty, ModuleKey, report.Percentage, report.ProcessedItems, report.TotalItems, report.CurrentItemName));
                    });
                    return await _folderService.ExecuteCreationAsync(_lastPlannedItems, progress, ct);
                },
                cancellationToken: cancellationToken);
            IsBusy = false;
        }
        else
        {
            var progress = new Progress<BatchProgressReport>(report =>
            {
                ReportProgress(report.Percentage, $"Processing: {report.CurrentItemName} ({report.ProcessedItems}/{report.TotalItems})");
            });

            var summaryVal = await RunSafeAsync(
                ct => _folderService.ExecuteCreationAsync(_lastPlannedItems, progress, ct),
                busyStatus: "Creating directories asynchronously...",
                successStatus: "Batch folder creation completed.",
                cancellationToken: cancellationToken);
            if (summaryVal is not null)
            {
                execResult = Result.Success(summaryVal);
            }
        }

        sw.Stop();

        if (_taskHistoryRepository is not null)
        {
            await _taskHistoryRepository.RecordAsync(new TaskHistoryRecord(
                Guid.NewGuid().ToString("N"),
                ModuleKey,
                CorrelationContext.CurrentId,
                execResult is { IsSuccess: true } ? "Succeeded" : "Failed",
                execResult is { IsSuccess: true } ? execResult.Value.CreatedCount : 0,
                sw.ElapsedMilliseconds,
                execResult is { IsFailure: true } ? execResult.Error.Code : null,
                DateTimeOffset.UtcNow), cancellationToken);
        }

        if (execResult is { IsFailure: true })
        {
            ErrorCode = execResult.Error.Code;
            ErrorMessage = Loc(ErrorCodes.GetResourceKey(execResult.Error.Code), execResult.Error.Code);
            CorrelationId = CorrelationContext.CurrentId;
            return;
        }

        if (execResult is { IsSuccess: true })
        {
            var summary = execResult.Value;
            HasExecutionSummary = true;
            string elapsedText = ByteSizeFormatter.FormatDuration(summary.Elapsed);
            ExecutionResultSummary = $"Created {summary.CreatedCount}, skipped {summary.SkippedCount}, failed {summary.FailedCount} ({elapsedText}).";
            SuccessMessage = ExecutionResultSummary;

            if (_undoJournalRepository is not null && planned.Count > 0 && summary.CreatedCount > 0)
            {
                string journalId = Guid.NewGuid().ToString("N");
                var journal = new UndoJournalRecord(journalId, ModuleKey, $"Created {summary.CreatedCount} folder(s)", "Applied", DateTimeOffset.UtcNow);
                var entries = planned.Select((p, idx) => new UndoEntryRecord(0, journalId, idx, "CreateDir", RootDirectory, p, "Applied")).ToList();
                await _undoJournalRepository.CreateJournalWithEntriesAsync(journal, entries, cancellationToken);
                _activeUndoJournalId = journalId;
                _activeUndoCount = entries.Count;
                UndoStatusText = $"{Loc(LocalizationKeys.BatchFolder_Undo, "Undo Last")} ({_activeUndoCount})";
                OnPropertyChanged(nameof(CanUndo));
            }

            if (summary.Errors.Count > 0)
            {
                ErrorCode = ErrorCodes.OS_PERM_DENIED;
                ErrorMessage = string.Join("\n", summary.Errors.Take(5));
                CorrelationId = CorrelationContext.CurrentId;
            }

            _hasUnsavedChanges = false;
            TriggerDebouncedPreview();
        }
    }

    [RelayCommand]
    private async Task UndoFoldersAsync()
    {
        if (string.IsNullOrEmpty(_activeUndoJournalId) || _undoJournalRepository is null) return;

        if (_dialogService is not null)
        {
            var confirm = new ConfirmDialogService(_dialogService);
            bool ok = await confirm.ConfirmDangerAsync(
                Loc(LocalizationKeys.BatchFolder_ConfirmUndoTitle, "Confirm Undo Folder Creation"),
                string.Format(CultureInfo.InvariantCulture, Loc(LocalizationKeys.BatchFolder_ConfirmUndoMsg, "Remove {0} newly created empty folder(s)?"), _activeUndoCount),
                Loc(LocalizationKeys.BatchFolder_Undo, "Undo Last"),
                Loc(LocalizationKeys.Common_Cancel, "Cancel"));
            if (!ok) return;
        }

        var loaded = await _undoJournalRepository.GetJournalWithEntriesAsync(_activeUndoJournalId);
        if (loaded.IsFailure || loaded.Value is not { } pair) return;

        var paths = pair.Entries.Select(e => e.TargetPath).ToList();
        var undoRes = await _folderService.UndoCreatedFoldersAsync(paths);
        if (undoRes.IsSuccess)
        {
            var statuses = pair.Entries.ToDictionary(e => e.Id, _ => "RolledBack");
            await _undoJournalRepository.UpdateJournalAndEntriesStatusAsync(_activeUndoJournalId, "RolledBack", DateTimeOffset.UtcNow, statuses);
            _activeUndoJournalId = null;
            _activeUndoCount = 0;
            UndoStatusText = Loc(LocalizationKeys.BatchFolder_Undo, "Undo Last");
            OnPropertyChanged(nameof(CanUndo));
            TriggerDebouncedPreview();
        }
    }
}
