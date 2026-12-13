using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OmniForge.App.Controls.Shared;
using OmniForge.Core.Common;
using OmniForge.Core.Contracts;
using OmniForge.Core.Models;
using OmniForge.Modules.BatchOps;

namespace OmniForge.App.Modules.BatchRename;

public sealed record SerializableRenameRule(
    RenameRuleType Type,
    bool IsEnabled,
    string? Prefix = null,
    string? Suffix = null,
    string? SearchPattern = null,
    string? Replacement = null,
    bool MatchCase = false,
    bool UseRegex = false,
    int SelectedCaseIndex = 0,
    int StartNumber = 1,
    int Step = 1,
    string? PaddingFormat = "001",
    int SelectedPositionIndex = 0,
    string? Separator = "_");

public sealed partial class BatchRenameViewModel : ToolViewModelBase, IDirtyStateAware, IDisposable
{
    private const string ModuleKey = "batchrename";

    private readonly IBatchRenameService _renameService;
    private readonly IFileSystemService _fileSystemService;
    private readonly IFilePickerService? _filePickerService;
    private readonly IClipboardService? _clipboardService;
    private readonly IDispatcherService? _dispatcherService;
    private readonly IWorkspaceHandoffService? _handoffService;
    private readonly IUndoJournalRepository? _undoJournalRepository;
    private readonly IToolPresetRepository? _presetRepository;
    private readonly ITaskHistoryRepository? _taskHistoryRepository;
    private readonly IBackgroundTaskRunner? _backgroundTaskRunner;
    private readonly IDialogService? _dialogService;
    private readonly ILocalizationService? _localizationService;
    private readonly INotificationService? _notificationService;

    private readonly List<FileMetadata> _loadedFiles = [];
    private List<RenamePreviewItem> _allPreviewItems = [];
    private CancellationTokenSource? _debounceCts;
    private RenameExecutionJournal? _lastJournal;
    private string? _activeSqlJournalId;
    private int _activeSqlJournalCount;
    private bool _hasUnsavedChanges;
    private bool _disposed;

    public ObservableCollection<RuleItemViewModel> Rules { get; } = [];
    public BulkObservableCollection<RenamePreviewItem> PreviewItems { get; } = [];
    public ObservableCollection<ToolPresetRecord> Presets { get; } = [];

    [ObservableProperty]
    public partial ToolPresetRecord? SelectedPreset { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanRun))]
    public partial int TotalFilesCount { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanRun))]
    public partial int ChangedFilesCount { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasConflicts))]
    [NotifyPropertyChangedFor(nameof(CanRun))]
    public partial int ConflictCount { get; set; }

    public bool HasConflicts => ConflictCount > 0;

    [ObservableProperty]
    public partial bool IsEmpty { get; set; } = true;

    [ObservableProperty]
    public partial bool HasFiles { get; set; }

    [ObservableProperty]
    public partial bool IsFilteredEmpty { get; set; }

    [ObservableProperty]
    public partial string PreviewFilterQuery { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool ShowOnlyChanged { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanUndo))]
    public partial string UndoStatusText { get; set; } = "Undo";

    [ObservableProperty]
    public partial bool IncludeSubfolders { get; set; }

    [ObservableProperty]
    public partial string? ErrorCode { get; set; }

    [ObservableProperty]
    public partial string? CorrelationId { get; set; }

    public bool HasRules => Rules.Count > 0;
    public bool HasNoRules => Rules.Count == 0;
    public bool CanRun => ChangedFilesCount > 0 && !HasConflicts && IsNotBusy;
    public bool CanUndo => ((_lastJournal is not null && _lastJournal.CompletedOperations.Count > 0) || !string.IsNullOrEmpty(_activeSqlJournalId)) && IsNotBusy;
    public bool HasUnsavedChanges => _hasUnsavedChanges;

    public BatchRenameViewModel(
        IBatchRenameService renameService,
        IFileSystemService fileSystemService,
        IFilePickerService? filePickerService = null,
        IClipboardService? clipboardService = null,
        IDispatcherService? dispatcherService = null,
        IWorkspaceHandoffService? handoffService = null,
        IUndoJournalRepository? undoJournalRepository = null,
        IToolPresetRepository? presetRepository = null,
        ITaskHistoryRepository? taskHistoryRepository = null,
        IBackgroundTaskRunner? backgroundTaskRunner = null,
        IDialogService? dialogService = null,
        ILocalizationService? localizationService = null,
        INotificationService? notificationService = null)
    {
        _renameService = renameService ?? throw new ArgumentNullException(nameof(renameService));
        _fileSystemService = fileSystemService ?? throw new ArgumentNullException(nameof(fileSystemService));
        _filePickerService = filePickerService;
        _clipboardService = clipboardService;
        _dispatcherService = dispatcherService;
        _handoffService = handoffService;
        _undoJournalRepository = undoJournalRepository;
        _presetRepository = presetRepository;
        _taskHistoryRepository = taskHistoryRepository;
        _backgroundTaskRunner = backgroundTaskRunner;
        _dialogService = dialogService;
        _localizationService = localizationService;
        _notificationService = notificationService;

        UndoStatusText = Loc(LocalizationKeys.BatchRename_Undo, "Undo");

        Rules.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(HasRules));
            OnPropertyChanged(nameof(HasNoRules));
        };
        Rules.Add(CreateRule(RenameRuleType.PrefixSuffix));

        _ = LoadInitialDataAsync();
    }

    private string Loc(string key, string fallback)
    {
        var val = _localizationService?.GetString(key);
        return string.IsNullOrEmpty(val) || val.StartsWith('[') ? fallback : val;
    }

    private async Task LoadInitialDataAsync()
    {
        if (_presetRepository is not null)
        {
            var presetsResult = await _presetRepository.ListByModuleAsync(ModuleKey);
            if (presetsResult.IsSuccess)
            {
                Enqueue(() =>
                {
                    Presets.Clear();
                    foreach (var p in presetsResult.Value) Presets.Add(p);
                });
            }
        }

        if (_undoJournalRepository is not null)
        {
            var recentResult = await _undoJournalRepository.ListRecentAsync(ModuleKey, limit: 1);
            if (recentResult.IsSuccess && recentResult.Value.Count > 0)
            {
                var latest = recentResult.Value[0];
                if (string.Equals(latest.Status, "Applied", StringComparison.OrdinalIgnoreCase))
                {
                    var detailResult = await _undoJournalRepository.GetJournalWithEntriesAsync(latest.Id);
                    if (detailResult.IsSuccess && detailResult.Value is { } pair && pair.Entries.Count > 0)
                    {
                        Enqueue(() =>
                        {
                            _activeSqlJournalId = pair.Journal.Id;
                            _activeSqlJournalCount = pair.Entries.Count;
                            UndoStatusText = $"{Loc(LocalizationKeys.BatchRename_Undo, "Undo")} ({_activeSqlJournalCount})";
                            OnPropertyChanged(nameof(CanUndo));
                        });
                    }
                }
            }
        }
    }

    public async Task ConsumePendingHandoffAsync()
    {
        if (_handoffService is null) return;
        var pending = _handoffService.ConsumePendingFiles();
        if (pending.Count > 0)
        {
            await ImportPathsAsync(pending);
        }
    }

    private RuleItemViewModel CreateRule(RenameRuleType type)
    {
        return new RuleItemViewModel(
            type,
            onRuleChanged: () =>
            {
                _hasUnsavedChanges = true;
                TriggerDebouncePreview();
            },
            onRemove: RemoveRule,
            onMoveUp: MoveRuleUp,
            onMoveDown: MoveRuleDown);
    }

    partial void OnPreviewFilterQueryChanged(string value) => ApplyPreviewFilter();
    partial void OnShowOnlyChangedChanged(bool value) => ApplyPreviewFilter();

    partial void OnSelectedPresetChanged(ToolPresetRecord? value)
    {
        if (value is null) return;
        try
        {
            var serialized = JsonSerializer.Deserialize<List<SerializableRenameRule>>(value.PayloadJson);
            if (serialized is null) return;

            Rules.Clear();
            foreach (var item in serialized)
            {
                var vm = CreateRule(item.Type);
                vm.IsActive = item.IsEnabled;
                vm.Prefix = item.Prefix ?? string.Empty;
                vm.Suffix = item.Suffix ?? string.Empty;
                vm.SearchPattern = item.SearchPattern ?? string.Empty;
                vm.Replacement = item.Replacement ?? string.Empty;
                vm.MatchCase = item.MatchCase;
                vm.UseRegex = item.UseRegex;
                vm.SelectedCaseIndex = item.SelectedCaseIndex;
                vm.StartNumber = item.StartNumber;
                vm.Step = item.Step;
                vm.PaddingFormat = item.PaddingFormat ?? "001";
                vm.SelectedPositionIndex = item.SelectedPositionIndex;
                vm.Separator = item.Separator ?? "_";
                Rules.Add(vm);
            }

            _hasUnsavedChanges = false;
            TriggerDebouncePreview();
        }
        catch (Exception ex)
        {
            SetStructuredError(ErrorCodes.VALIDATION_INVALID_JSON_XML, ex.Message);
        }
    }

    [RelayCommand]
    private void ClearPreviewFilter()
    {
        PreviewFilterQuery = string.Empty;
        ShowOnlyChanged = false;
    }

    [RelayCommand]
    public async Task SavePresetAsync()
    {
        if (_presetRepository is null) return;

        string name = SelectedPreset?.Name ?? string.Empty;
        if (string.IsNullOrWhiteSpace(name) && _dialogService is not null)
        {
            var prompted = await _dialogService.ShowInputPromptAsync(
                Loc(LocalizationKeys.BatchRename_SavePreset, "Save Preset"),
                Loc(LocalizationKeys.BatchRename_PresetNamePrompt, "Enter a name for this rename rule preset:"),
                initialValue: $"Preset {Presets.Count + 1}");
            if (string.IsNullOrWhiteSpace(prompted)) return;
            name = prompted.Trim();
        }
        else if (string.IsNullOrWhiteSpace(name))
        {
            name = $"Preset {Presets.Count + 1}";
        }

        var payload = Rules.Select(r => new SerializableRenameRule(
            r.RuleType,
            r.IsActive,
            r.Prefix,
            r.Suffix,
            r.SearchPattern,
            r.Replacement,
            r.MatchCase,
            r.UseRegex,
            r.SelectedCaseIndex,
            r.StartNumber,
            r.Step,
            r.PaddingFormat,
            r.SelectedPositionIndex,
            r.Separator)).ToList();

        var json = JsonSerializer.Serialize(payload);
        Result<ToolPresetRecord> result;

        if (SelectedPreset is not null && string.Equals(SelectedPreset.Name, name, StringComparison.OrdinalIgnoreCase))
        {
            var updated = SelectedPreset with { PayloadJson = json, UpdatedUtc = DateTimeOffset.UtcNow };
            result = await _presetRepository.UpdateWithOptimisticLockAsync(updated);
        }
        else
        {
            var created = new ToolPresetRecord(Guid.NewGuid().ToString("N"), ModuleKey, name, json, false, DateTimeOffset.UtcNow);
            result = await _presetRepository.CreateAsync(created);
        }

        if (result.IsFailure)
        {
            SetStructuredError(result.Error.Code);
            return;
        }

        _hasUnsavedChanges = false;
        await LoadPresetsOnlyAsync();
        SelectedPreset = Presets.FirstOrDefault(p => p.Id == result.Value.Id);
        _notificationService?.ShowToast(Loc(LocalizationKeys.BatchRename_SavePreset, "Preset Saved"), name, DialogSeverity.Success);
    }

    [RelayCommand]
    private async Task DeletePresetAsync()
    {
        if (_presetRepository is null || SelectedPreset is null) return;

        if (_dialogService is not null)
        {
            var confirm = new ConfirmDialogService(_dialogService);
            bool ok = await confirm.ConfirmDangerAsync(
                Loc(LocalizationKeys.BatchRename_DeletePreset, "Delete Preset"),
                SelectedPreset.Name,
                Loc(LocalizationKeys.Common_Confirm, "Delete"),
                Loc(LocalizationKeys.Common_Cancel, "Cancel"));
            if (!ok) return;
        }

        var result = await _presetRepository.DeleteAsync(SelectedPreset.Id);
        if (result.IsFailure)
        {
            SetStructuredError(result.Error.Code);
            return;
        }

        SelectedPreset = null;
        await LoadPresetsOnlyAsync();
    }

    private async Task LoadPresetsOnlyAsync()
    {
        if (_presetRepository is null) return;
        var res = await _presetRepository.ListByModuleAsync(ModuleKey);
        if (res.IsSuccess)
        {
            Enqueue(() =>
            {
                Presets.Clear();
                foreach (var p in res.Value) Presets.Add(p);
            });
        }
    }

    public void TriggerDebouncePreview()
    {
        _debounceCts?.Cancel();
        _debounceCts?.Dispose();
        _debounceCts = new CancellationTokenSource();
        var token = _debounceCts.Token;

        var filesSnapshot = _loadedFiles.ToList();
        var rulesSnapshot = Rules.Select(r => r.ToRule()).ToList();

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(200, token).ConfigureAwait(false);
                await RecomputePreviewAsync(filesSnapshot, rulesSnapshot, token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                Enqueue(() => SetStructuredError(ErrorCodes.INTERNAL_UNEXPECTED, ex.Message));
            }
        }, token);
    }

    private Task RecomputePreviewAsync(
        List<FileMetadata> filesSnapshot,
        List<IRenameRule> activeRules,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (filesSnapshot.Count == 0)
        {
            _allPreviewItems = [];
            UpdatePreviewUi([], 0, 0, 0, isEmpty: true, hasFiles: false, regexError: null);
            return Task.CompletedTask;
        }

        var previewResult = _renameService.BuildPreview(filesSnapshot, activeRules);

        if (previewResult.IsSuccess)
        {
            var items = previewResult.Value;
            _allPreviewItems = items.ToList();

            var regexError = items
                .Select(i => i.ValidationError)
                .FirstOrDefault(e => e == ErrorCodes.REGEX_TIMEOUT || e == ErrorCodes.REGEX_INVALID_PATTERN);

            UpdatePreviewUi(
                items,
                total: items.Count,
                changed: items.Count(i => i.HasChange),
                conflicts: items.Count(i => i.HasConflict),
                isEmpty: items.Count == 0,
                hasFiles: items.Count > 0,
                regexError: regexError);
        }

        return Task.CompletedTask;
    }

    private void UpdatePreviewUi(
        IReadOnlyList<RenamePreviewItem> items,
        int total,
        int changed,
        int conflicts,
        bool isEmpty,
        bool hasFiles,
        string? regexError)
    {
        Enqueue(() =>
        {
            TotalFilesCount = total;
            ChangedFilesCount = changed;
            ConflictCount = conflicts;
            IsEmpty = isEmpty;
            HasFiles = hasFiles;

            if (regexError is not null)
            {
                SetStructuredError(regexError);
            }
            else if (ErrorCode is ErrorCodes.REGEX_TIMEOUT or ErrorCodes.REGEX_INVALID_PATTERN)
            {
                ErrorCode = null;
                CorrelationId = null;
                ClearError();
            }

            ApplyPreviewFilter();
            OnPropertyChanged(nameof(CanRun));
            OnPropertyChanged(nameof(HasConflicts));
        });
    }

    private void ApplyPreviewFilter()
    {
        if (_allPreviewItems.Count == 0)
        {
            PreviewItems.ReplaceAll([]);
            IsFilteredEmpty = false;
            return;
        }

        var query = PreviewFilterQuery?.Trim() ?? string.Empty;
        IEnumerable<RenamePreviewItem> filtered = _allPreviewItems;

        if (ShowOnlyChanged)
        {
            filtered = filtered.Where(i => i.HasChange || i.HasConflict);
        }

        if (!string.IsNullOrEmpty(query))
        {
            filtered = filtered.Where(i =>
                i.OriginalFileName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                i.ProposedFileName.Contains(query, StringComparison.OrdinalIgnoreCase));
        }

        var list = filtered.ToList();
        PreviewItems.ReplaceAll(list);
        IsFilteredEmpty = HasFiles && list.Count == 0;
    }

    [RelayCommand]
    private async Task AddFilesAsync(CancellationToken cancellationToken)
    {
        if (_filePickerService is null) return;
        var picked = await _filePickerService.PickMultipleFilesAsync(cancellationToken: cancellationToken);
        if (picked.IsSuccess && picked.Value.Count > 0)
        {
            await ImportPathsAsync(picked.Value, cancellationToken);
        }
    }

    [RelayCommand]
    private async Task AddFolderAsync(CancellationToken cancellationToken)
    {
        if (_filePickerService is null) return;
        var picked = await _filePickerService.PickFolderAsync(cancellationToken);
        if (picked.IsSuccess && !string.IsNullOrWhiteSpace(picked.Value))
        {
            await ImportPathsAsync([picked.Value], cancellationToken);
        }
    }

    [RelayCommand]
    private async Task ClearFilesAsync()
    {
        if (_loadedFiles.Count == 0) return;

        if (_dialogService is not null)
        {
            var confirm = new ConfirmDialogService(_dialogService);
            bool ok = await confirm.ConfirmDangerAsync(
                Loc(LocalizationKeys.BatchRename_ClearList, "Clear List"),
                string.Format(CultureInfo.InvariantCulture, Loc(LocalizationKeys.BatchRename_ConfirmClearMsg, "Remove all {0} staged file(s)?"), _loadedFiles.Count),
                Loc(LocalizationKeys.BatchRename_ClearList, "Clear"),
                Loc(LocalizationKeys.Common_Cancel, "Cancel"));
            if (!ok) return;
        }

        _loadedFiles.Clear();
        _allPreviewItems = [];
        PreviewItems.ReplaceAll([]);
        TotalFilesCount = 0;
        ChangedFilesCount = 0;
        ConflictCount = 0;
        IsEmpty = true;
        HasFiles = false;
        IsFilteredEmpty = false;
        ClearError();
        ErrorCode = null;
        CorrelationId = null;
        OnPropertyChanged(nameof(CanRun));
    }

    [RelayCommand]
    public void RemoveFile(RenamePreviewItem? item)
    {
        if (item is null) return;
        int removed = _loadedFiles.RemoveAll(f =>
            string.Equals(f.FullPath, item.SourceFullPath, StringComparison.OrdinalIgnoreCase));

        if (removed > 0)
        {
            TriggerDebouncePreview();
        }
    }

    [RelayCommand]
    public void CopyFilePath(RenamePreviewItem? item)
    {
        if (item is null || _clipboardService is null) return;
        _clipboardService.CopyText(item.SourceFullPath);
    }

    [RelayCommand]
    public async Task OpenFileLocationAsync(RenamePreviewItem? item)
    {
        if (item is null) return;
        var folder = Path.GetDirectoryName(item.SourceFullPath);
        if (string.IsNullOrEmpty(folder)) return;

        var exists = await _fileSystemService.DirectoryExistsAsync(folder);
        if (exists.IsSuccess && exists.Value)
        {
            try
            {
                Process.Start(new ProcessStartInfo { FileName = folder, UseShellExecute = true });
            }
            catch
            {
            }
        }
    }

    public async Task ImportPathsAsync(IEnumerable<string> paths, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(paths);
        var pathList = paths.Where(p => !string.IsNullOrWhiteSpace(p)).ToList();
        if (pathList.Count == 0) return;

        var existingPaths = new HashSet<string>(_loadedFiles.Select(f => f.FullPath), StringComparer.OrdinalIgnoreCase);
        var searchOption = IncludeSubfolders ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
        var newlyFound = new List<FileMetadata>();

        foreach (var path in pathList)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var dirRes = await _fileSystemService.DirectoryExistsAsync(path, cancellationToken);
            if (dirRes.IsSuccess && dirRes.Value)
            {
                await foreach (var file in _fileSystemService.EnumerateFilesAsync(path, "*.*", searchOption, cancellationToken).ConfigureAwait(false))
                {
                    if (existingPaths.Add(file))
                    {
                        newlyFound.Add(FileMetadata.FromPath(file));
                    }
                }
            }
            else
            {
                var fileRes = await _fileSystemService.FileExistsAsync(path, cancellationToken);
                if (fileRes.IsSuccess && fileRes.Value && existingPaths.Add(path))
                {
                    newlyFound.Add(FileMetadata.FromPath(path));
                }
            }
        }

        _loadedFiles.AddRange(newlyFound);
        TriggerDebouncePreview();
    }

    [RelayCommand]
    private void AddRule(string? typeName)
    {
        var ruleType = typeName switch
        {
            "Replace" => RenameRuleType.Replace,
            "ChangeCase" => RenameRuleType.ChangeCase,
            "Numbering" => RenameRuleType.Numbering,
            _ => RenameRuleType.PrefixSuffix
        };

        Rules.Add(CreateRule(ruleType));
        _hasUnsavedChanges = true;
        TriggerDebouncePreview();
    }

    [RelayCommand]
    private void RemoveRule(RuleItemViewModel rule)
    {
        if (rule is not null && Rules.Remove(rule))
        {
            _hasUnsavedChanges = true;
            TriggerDebouncePreview();
        }
    }

    [RelayCommand]
    private void ClearRules()
    {
        Rules.Clear();
        _hasUnsavedChanges = true;
        TriggerDebouncePreview();
    }

    [RelayCommand]
    private void MoveRuleUp(RuleItemViewModel rule)
    {
        int index = Rules.IndexOf(rule);
        if (index > 0)
        {
            Rules.Move(index, index - 1);
            _hasUnsavedChanges = true;
            TriggerDebouncePreview();
        }
    }

    [RelayCommand]
    private void MoveRuleDown(RuleItemViewModel rule)
    {
        int index = Rules.IndexOf(rule);
        if (index >= 0 && index < Rules.Count - 1)
        {
            Rules.Move(index, index + 1);
            _hasUnsavedChanges = true;
            TriggerDebouncePreview();
        }
    }

    [RelayCommand]
    private async Task RunRenameAsync()
    {
        if (!CanRun) return;

        if (_dialogService is not null)
        {
            var confirm = new ConfirmDialogService(_dialogService);
            string title = Loc(LocalizationKeys.BatchRename_ConfirmRenameTitle, "Confirm Batch Rename");
            string msg = string.Format(
                CultureInfo.InvariantCulture,
                Loc(LocalizationKeys.BatchRename_ConfirmRenameMsg, "Rename {0} of {1} staged file(s)?"),
                ChangedFilesCount,
                TotalFilesCount);

            bool confirmed = ChangedFilesCount > 50
                ? await confirm.ConfirmDangerAsync(title, msg, Loc(LocalizationKeys.BatchRename_RunRename, "Rename"), Loc(LocalizationKeys.Common_Cancel, "Cancel"))
                : await confirm.ConfirmAsync(title, msg, Loc(LocalizationKeys.BatchRename_RunRename, "Rename"), Loc(LocalizationKeys.Common_Cancel, "Cancel"));

            if (!confirmed) return;
        }

        await ExecuteRenameConfirmedAsync(CancellationToken.None);
    }

    private async Task ExecuteRenameConfirmedAsync(CancellationToken cancellationToken)
    {
        var snapshot = _allPreviewItems.ToList();
        var sw = Stopwatch.StartNew();
        ErrorCode = null;
        CorrelationId = null;

        Result<RenameExecutionJournal>? execResult = null;

        if (_backgroundTaskRunner is not null)
        {
            IsBusy = true;
            IsIndeterminate = false;
            execResult = await _backgroundTaskRunner.RunAsync(
                ModuleKey,
                async (taskProgress, ct) =>
                {
                    var progress = new Progress<BatchProgressReport>(p =>
                    {
                        ReportProgress(p.Percentage, $"{p.ProcessedItems}/{p.TotalItems}: {p.CurrentItemName}");
                        taskProgress.Report(new TaskProgressReport(string.Empty, ModuleKey, p.Percentage, p.ProcessedItems, p.TotalItems, p.CurrentItemName));
                    });
                    return await _renameService.ExecuteBatchAsync(snapshot, progress, ct);
                },
                cancellationToken: cancellationToken);
            IsBusy = false;
        }
        else
        {
            var progress = new Progress<BatchProgressReport>(p =>
                ReportProgress(p.Percentage, $"{p.ProcessedItems}/{p.TotalItems}: {p.CurrentItemName}"));

            var unwrapped = await RunSafeAsync(
                ct => _renameService.ExecuteBatchAsync(snapshot, progress, ct),
                busyStatus: $"{ChangedFilesCount}...",
                successStatus: $"{ChangedFilesCount}",
                cancellationToken: cancellationToken);

            if (unwrapped is not null)
            {
                execResult = Result.Success(unwrapped);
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
                execResult is { IsSuccess: true } ? execResult.Value.CompletedOperations.Count : 0,
                sw.ElapsedMilliseconds,
                execResult is { IsFailure: true } ? execResult.Error.Code : null,
                DateTimeOffset.UtcNow), cancellationToken);
        }

        if (execResult is { IsFailure: true })
        {
            SetStructuredError(execResult.Error.Code);
            return;
        }

        if (execResult is { IsSuccess: true })
        {
            var journal = execResult.Value;
            _lastJournal = journal;

            if (_undoJournalRepository is not null && journal.CompletedOperations.Count > 0)
            {
                var journalId = journal.BatchId.ToString("N");
                var sqlJournal = new UndoJournalRecord(
                    journalId,
                    ModuleKey,
                    $"Renamed {journal.CompletedOperations.Count} file(s)",
                    "Applied",
                    journal.ExecutedAtUtc);

                var entries = journal.CompletedOperations
                    .Select((op, idx) => new UndoEntryRecord(0, journalId, idx, "Rename", op.OriginalPath, op.RenamedPath, "Applied"))
                    .ToList();

                await _undoJournalRepository.CreateJournalWithEntriesAsync(sqlJournal, entries, cancellationToken);
                _activeSqlJournalId = journalId;
                _activeSqlJournalCount = entries.Count;
            }

            UndoStatusText = $"{Loc(LocalizationKeys.BatchRename_Undo, "Undo")} ({journal.CompletedOperations.Count})";
            OnPropertyChanged(nameof(CanUndo));

            var completedLookup = journal.CompletedOperations.ToDictionary(
                op => op.OriginalPath,
                op => op.RenamedPath,
                StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < _loadedFiles.Count; i++)
            {
                if (completedLookup.TryGetValue(_loadedFiles[i].FullPath, out var newPath))
                {
                    _loadedFiles[i] = FileMetadata.FromPath(newPath);
                }
            }

            _hasUnsavedChanges = false;
            TriggerDebouncePreview();
            _notificationService?.ShowToast(Loc(LocalizationKeys.BatchRename_Title, "Batch Rename"), $"{journal.CompletedOperations.Count}", DialogSeverity.Success);
        }
    }

    [RelayCommand]
    private async Task UndoRenameAsync()
    {
        if (!CanUndo) return;

        int count = _lastJournal?.CompletedOperations.Count ?? _activeSqlJournalCount;
        if (_dialogService is not null)
        {
            var confirm = new ConfirmDialogService(_dialogService);
            bool ok = await confirm.ConfirmDangerAsync(
                Loc(LocalizationKeys.BatchRename_ConfirmUndoTitle, "Confirm Undo Rename"),
                string.Format(CultureInfo.InvariantCulture, Loc(LocalizationKeys.BatchRename_ConfirmUndoMsg, "Restore {0} renamed file(s)?"), count),
                Loc(LocalizationKeys.BatchRename_Undo, "Undo"),
                Loc(LocalizationKeys.Common_Cancel, "Cancel"));
            if (!ok) return;
        }

        await ExecuteUndoConfirmedAsync(CancellationToken.None);
    }

    private async Task ExecuteUndoConfirmedAsync(CancellationToken cancellationToken)
    {
        RenameExecutionJournal? journal = _lastJournal;
        IReadOnlyList<UndoEntryRecord>? sqlEntries = null;

        if (journal is null && !string.IsNullOrEmpty(_activeSqlJournalId) && _undoJournalRepository is not null)
        {
            var loaded = await _undoJournalRepository.GetJournalWithEntriesAsync(_activeSqlJournalId, cancellationToken);
            if (loaded.IsSuccess && loaded.Value is { } pair)
            {
                sqlEntries = pair.Entries;
                var ops = pair.Entries.Select(e => (e.SourcePath, e.TargetPath)).ToList();
                journal = new RenameExecutionJournal(Guid.NewGuid(), pair.Journal.CreatedUtc, ops);
            }
        }

        if (journal is null) return;

        var result = await RunSafeAsync(
            ct => _renameService.UndoBatchAsync(journal, ct),
            busyStatus: $"{journal.CompletedOperations.Count}...",
            successStatus: $"{journal.CompletedOperations.Count}",
            cancellationToken: cancellationToken);

        if (result > 0)
        {
            if (_undoJournalRepository is not null && !string.IsNullOrEmpty(_activeSqlJournalId))
            {
                var detail = sqlEntries ?? (await _undoJournalRepository.GetJournalWithEntriesAsync(_activeSqlJournalId, cancellationToken)).Value?.Entries;
                if (detail is not null)
                {
                    var statuses = detail.ToDictionary(e => e.Id, _ => "RolledBack");
                    await _undoJournalRepository.UpdateJournalAndEntriesStatusAsync(_activeSqlJournalId, "RolledBack", DateTimeOffset.UtcNow, statuses, cancellationToken);
                }
            }

            var undoLookup = journal.CompletedOperations.ToDictionary(
                op => op.RenamedPath,
                op => op.OriginalPath,
                StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < _loadedFiles.Count; i++)
            {
                if (undoLookup.TryGetValue(_loadedFiles[i].FullPath, out var origPath))
                {
                    _loadedFiles[i] = FileMetadata.FromPath(origPath);
                }
            }

            _lastJournal = null;
            _activeSqlJournalId = null;
            _activeSqlJournalCount = 0;
            UndoStatusText = Loc(LocalizationKeys.BatchRename_Undo, "Undo");
            OnPropertyChanged(nameof(CanUndo));
            TriggerDebouncePreview();
        }
    }

    private void SetStructuredError(string code, string? details = null)
    {
        ErrorCode = code;
        var localized = Loc(ErrorCodes.GetResourceKey(code), code);
        ErrorMessage = string.IsNullOrWhiteSpace(details) ? localized : $"{localized} ({details})";
        CorrelationId = CorrelationContext.CurrentId;
    }

    private void Enqueue(Action action)
    {
        if (_dispatcherService is not null)
        {
            _dispatcherService.TryEnqueue(action);
        }
        else
        {
            action();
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

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _debounceCts?.Cancel();
        _debounceCts?.Dispose();
        GC.SuppressFinalize(this);
    }
}
