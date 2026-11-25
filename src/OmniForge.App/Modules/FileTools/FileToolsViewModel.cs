using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OmniForge.Core.Common;
using OmniForge.Core.Contracts;
using OmniForge.Core.Models;
using OmniForge.Core.Modules.FileAnalysis;

namespace OmniForge.App.Modules.FileTools;

public sealed record FileItemDisplayModel(
    string FileName,
    string Extension,
    long SizeBytes,
    string FormattedSize,
    string ModifiedText,
    string FullPath);

public partial class DuplicateFileEntryViewModel : ObservableObject
{
    public string GroupHashShort { get; }
    public string FileName { get; }
    public string FullPath { get; }
    public string FormattedSize { get; }
    public string ModifiedText { get; }
    public long SizeBytes { get; }
    public bool IsOldestOriginal { get; }

    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    public DuplicateFileEntryViewModel(
        string groupHashShort,
        FileMetadata meta,
        string formattedSize,
        bool isOldestOriginal)
    {
        GroupHashShort = groupHashShort;
        FileName = meta.FileName;
        FullPath = meta.FullPath;
        SizeBytes = meta.SizeBytes;
        FormattedSize = formattedSize;
        ModifiedText = meta.ModifiedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture);
        IsOldestOriginal = isOldestOriginal;
        IsSelected = !isOldestOriginal;
    }
}

public partial class FileToolsViewModel(
    IFileSystemService fileSystemService,
    IFilePickerService? filePickerService = null,
    IClipboardService? clipboardService = null,
    IWorkspaceHandoffService? handoffService = null,
    INavigationService? navigationService = null,
    IToolRegistryService? toolRegistry = null) : ToolViewModelBase
{
    private readonly IFileSystemService _fileSystemService = fileSystemService ?? throw new ArgumentNullException(nameof(fileSystemService));
    private readonly List<FileItemDisplayModel> _allScannedItems = [];
    private readonly List<FileMetadata> _allScannedMetadata = [];

    [ObservableProperty]
    public partial string TargetDirectory { get; set; } = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

    [ObservableProperty]
    public partial string SearchFilter { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IncludeSubfolders { get; set; } = true;

    [ObservableProperty]
    public partial string FormattedDirectorySize { get; set; } = "—";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFiles))]
    public partial bool IsEmpty { get; set; } = true;

    public bool HasFiles => !IsEmpty;

    [ObservableProperty]
    public partial int TotalScannedCount { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsExplorerTab))]
    [NotifyPropertyChangedFor(nameof(IsSpaceTab))]
    [NotifyPropertyChangedFor(nameof(IsDuplicatesTab))]
    public partial int SelectedTabIndex { get; set; }

    public bool IsExplorerTab => SelectedTabIndex == 0;
    public bool IsSpaceTab => SelectedTabIndex == 1;
    public bool IsDuplicatesTab => SelectedTabIndex == 2;

    [ObservableProperty]
    public partial int SortModeIndex { get; set; } // 0 = Size Desc, 1 = Name Asc, 2 = Date Desc

    [ObservableProperty]
    public partial string DuplicateSummaryText { get; set; } = "Click 'Scan Duplicates' to detect identical files via SHA-256.";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoDuplicates))]
    public partial bool HasDuplicates { get; set; }

    public bool HasNoDuplicates => !HasDuplicates;

    public BulkObservableCollection<string> DiscoveredFiles { get; } = [];
    public BulkObservableCollection<FileItemDisplayModel> DiscoveredFileItems { get; } = [];
    public BulkObservableCollection<FolderUsageItem> TopFolders { get; } = [];
    public BulkObservableCollection<ExtensionUsageItem> ExtensionBreakdown { get; } = [];
    public BulkObservableCollection<DuplicateFileEntryViewModel> DuplicateEntries { get; } = [];

    public async Task ConsumePendingHandoffAsync()
    {
        if (handoffService is null) return;
        var pendingFolder = handoffService.ConsumePendingFolder();
        if (!string.IsNullOrWhiteSpace(pendingFolder) && Directory.Exists(pendingFolder))
        {
            TargetDirectory = pendingFolder;
            await ScanDirectoryAsync(CancellationToken.None);
        }
    }

    partial void OnSearchFilterChanged(string value) => ApplyFilter();

    partial void OnSortModeIndexChanged(int value) => ApplyFilter();

    private void ApplyFilter()
    {
        var query = SearchFilter?.Trim() ?? string.Empty;
        IEnumerable<FileItemDisplayModel> filtered = string.IsNullOrEmpty(query)
            ? _allScannedItems
            : _allScannedItems.Where(i =>
                i.FileName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                i.Extension.Contains(query, StringComparison.OrdinalIgnoreCase));

        filtered = SortModeIndex switch
        {
            1 => filtered.OrderBy(i => i.FileName, StringComparer.OrdinalIgnoreCase),
            2 => filtered.OrderByDescending(i => i.ModifiedText, StringComparer.Ordinal),
            _ => filtered.OrderByDescending(i => i.SizeBytes)
        };

        var list = filtered.ToList();
        DiscoveredFileItems.ReplaceAll(list);
        DiscoveredFiles.ReplaceAll(list.Select(f => f.FileName));
        IsEmpty = list.Count == 0;
    }

    [RelayCommand]
    private async Task BrowseFolderAsync(CancellationToken cancellationToken)
    {
        if (filePickerService is null) return;

        var picked = await filePickerService.PickFolderAsync(cancellationToken);
        if (picked.IsSuccess && !string.IsNullOrWhiteSpace(picked.Value))
        {
            TargetDirectory = picked.Value;
            await ScanDirectoryAsync(cancellationToken);
        }
    }

    [RelayCommand]
    private void CopyTargetPath()
    {
        if (clipboardService is null || string.IsNullOrWhiteSpace(TargetDirectory)) return;

        var res = clipboardService.CopyText(TargetDirectory);
        StatusMessage = res.IsSuccess ? "Copied directory path to clipboard." : res.Error.Message;
    }

    [RelayCommand]
    public void CopyFilePath(FileItemDisplayModel? item)
    {
        if (clipboardService is null || item is null) return;

        var res = clipboardService.CopyText(item.FullPath);
        StatusMessage = res.IsSuccess ? $"Copied '{item.FileName}' path to clipboard." : res.Error.Message;
    }

    [RelayCommand]
    public void RevealFileInExplorer(FileItemDisplayModel? item)
    {
        if (item is null || !File.Exists(item.FullPath))
        {
            ErrorMessage = "Selected file no longer exists on disk.";
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"/select,\"{item.FullPath}\"",
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Unable to reveal file in Explorer: {ex.Message}";
        }
    }

    [RelayCommand]
    private void OpenInExplorer()
    {
        if (string.IsNullOrWhiteSpace(TargetDirectory) || !Directory.Exists(TargetDirectory))
        {
            ErrorMessage = "Target directory does not exist.";
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = TargetDirectory,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Unable to open Explorer: {ex.Message}";
        }
    }

    [RelayCommand]
    private void SendToBatchRename()
    {
        if (handoffService is null || navigationService is null || toolRegistry is null) return;
        var paths = DiscoveredFileItems.Select(f => f.FullPath).ToList();
        if (paths.Count == 0)
        {
            ErrorMessage = "Scan a folder first before sending files to Batch Rename.";
            return;
        }

        handoffService.SetPendingFiles(paths);
        var renameModule = toolRegistry.Modules.FirstOrDefault(m => m.Id.Contains("batchrename", StringComparison.OrdinalIgnoreCase));
        if (renameModule is not null)
        {
            navigationService.NavigateTo(renameModule.ViewType);
        }
    }

    [RelayCommand]
    public void SendFileToChecksum(FileItemDisplayModel? item)
    {
        if (item is null || handoffService is null || navigationService is null || toolRegistry is null) return;

        handoffService.SetPendingFiles([item.FullPath]);
        var checksumModule = toolRegistry.Modules.FirstOrDefault(m => m.Id.Contains("checksum", StringComparison.OrdinalIgnoreCase));
        if (checksumModule is not null)
        {
            navigationService.NavigateTo(checksumModule.ViewType);
        }
    }

    [RelayCommand]
    private async Task ScanDirectoryAsync(CancellationToken cancellationToken)
    {
        var pathCheck = SecurityGuard.ValidateSafePath(TargetDirectory);
        if (pathCheck.IsFailure)
        {
            ErrorMessage = pathCheck.Error.Message;
            return;
        }

        var exists = await RunSafeAsync(
            ct => _fileSystemService.DirectoryExistsAsync(pathCheck.Value, ct),
            busyStatus: $"Validating directory: {pathCheck.Value}...",
            cancellationToken: cancellationToken);

        if (!exists)
        {
            if (!HasError)
            {
                ErrorMessage = $"Directory '{TargetDirectory}' does not exist.";
                StatusMessage = "Scan aborted.";
            }
            return;
        }

        long startTimestamp = Stopwatch.GetTimestamp();
        var linkedToken = BeginCancellableScope(cancellationToken);

        try
        {
            IsBusy = true;
            IsIndeterminate = true;
            ProgressPercent = 0;
            ClearError();
            SuccessMessage = null;
            StatusMessage = $"Scanning directory: {pathCheck.Value}...";

            var searchOption = IncludeSubfolders ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
            string targetPath = pathCheck.Value;
            IProgress<(int Count, string FileName)> progress = new Progress<(int Count, string FileName)>(p =>
            {
                ReportProgress(Math.Min(99.0, p.Count / 20.0), $"Scanning ({p.Count} files found): {p.FileName}");
            });

            var (displayItems, metaItems, analysis) = await Task.Run(async () =>
            {
                var scanned = new List<FileItemDisplayModel>(capacity: 256);
                var metas = new List<FileMetadata>(capacity: 256);
                long lastReportTick = Stopwatch.GetTimestamp();
                long reportInterval = Stopwatch.Frequency / 20;

                await foreach (var file in _fileSystemService.EnumerateFilesAsync(targetPath, "*.*", searchOption, linkedToken).ConfigureAwait(false))
                {
                    linkedToken.ThrowIfCancellationRequested();

                    var meta = FileMetadata.FromPath(file);
                    metas.Add(meta);
                    scanned.Add(new FileItemDisplayModel(
                        FileName: meta.FileName,
                        Extension: string.IsNullOrEmpty(meta.Extension) ? "FILE" : meta.Extension.ToUpperInvariant(),
                        SizeBytes: meta.SizeBytes,
                        FormattedSize: ByteSizeFormatter.FormatBytes(meta.SizeBytes),
                        ModifiedText: meta.ModifiedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture),
                        FullPath: meta.FullPath));

                    long now = Stopwatch.GetTimestamp();
                    if (now - lastReportTick >= reportInterval)
                    {
                        lastReportTick = now;
                        progress.Report((scanned.Count, meta.FileName));
                    }

                    if (scanned.Count >= 5000) break;
                }

                var diskResult = DiskAnalyzerEngine.Analyze(metas, targetPath);
                return (scanned, metas, diskResult);
            }, linkedToken);

            _allScannedItems.Clear();
            _allScannedItems.AddRange(displayItems);
            _allScannedMetadata.Clear();
            _allScannedMetadata.AddRange(metaItems);

            TotalScannedCount = _allScannedItems.Count;
            FormattedDirectorySize = ByteSizeFormatter.FormatBytes(analysis.TotalBytes);
            TopFolders.ReplaceAll(analysis.TopFolders);
            ExtensionBreakdown.ReplaceAll(analysis.ByExtension);
            DuplicateEntries.ReplaceAll([]);
            HasDuplicates = false;
            DuplicateSummaryText = "Click 'Scan Duplicates' to detect identical files via SHA-256.";

            ApplyFilter();
            var elapsed = Stopwatch.GetElapsedTime(startTimestamp);
            LastDurationText = ByteSizeFormatter.FormatDuration(elapsed);
            string summary = $"Scan completed in {LastDurationText}. Found {TotalScannedCount} files ({FormattedDirectorySize}).";
            StatusMessage = summary;
            SuccessMessage = summary;
        }
        catch (OperationCanceledException)
        {
            var elapsed = Stopwatch.GetElapsedTime(startTimestamp);
            LastDurationText = ByteSizeFormatter.FormatDuration(elapsed);
            StatusMessage = $"File scan cancelled by user ({LastDurationText}).";
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Error during file scan: {ex.Message}";
            StatusMessage = "Scan failed.";
        }
        finally
        {
            EndCancellableScope();
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task FindDuplicatesAsync(CancellationToken cancellationToken)
    {
        if (_allScannedMetadata.Count == 0)
        {
            await ScanDirectoryAsync(cancellationToken);
            if (_allScannedMetadata.Count == 0) return;
        }

        var progress = new Progress<double>(p => ReportProgress((int)p, $"Scanning duplicates... ({p:F0}%)"));
        var snapshot = _allScannedMetadata.ToList();

        var result = await RunSafeAsync(
            ct => DuplicateFinderEngine.FindDuplicatesAsync(snapshot, progress, ct),
            busyStatus: "Analyzing file sizes and SHA-256 digests...",
            cancellationToken: cancellationToken);

        if (result is null) return;

        var entries = new List<DuplicateFileEntryViewModel>();
        foreach (var group in result.Groups)
        {
            string shortHash = group.Hash.Length > 10 ? group.Hash[..10] : group.Hash;
            for (int i = 0; i < group.Files.Count; i++)
            {
                entries.Add(new DuplicateFileEntryViewModel(
                    groupHashShort: shortHash,
                    meta: group.Files[i],
                    formattedSize: group.FormattedSize,
                    isOldestOriginal: i == 0));
            }
        }

        DuplicateEntries.ReplaceAll(entries);
        HasDuplicates = entries.Count > 0;
        DuplicateSummaryText = result.DuplicateGroupCount > 0
            ? $"{result.DuplicateGroupCount} duplicate groups ({result.DuplicateFileCount} files) · {result.FormattedReclaimableBytes} reclaimable"
            : "No duplicate files detected in scanned directory.";
        StatusMessage = DuplicateSummaryText;
    }

    [RelayCommand]
    private void DeleteSelectedDuplicates()
    {
        var selected = DuplicateEntries.Where(e => e.IsSelected).ToList();
        if (selected.Count == 0)
        {
            ErrorMessage = "No duplicate files are selected for deletion.";
            return;
        }

        long bytesToFree = selected.Sum(s => s.SizeBytes);
        RequestConfirmation(
            title: "Delete Selected Duplicate Files",
            message: $"Permanently delete {selected.Count} selected duplicate file(s) ({ByteSizeFormatter.FormatBytes(bytesToFree)})? Original oldest copies remain unchecked.",
            onConfirmedAction: async ct =>
            {
                int deletedCount = 0;
                await Task.Run(() =>
                {
                    foreach (var entry in selected)
                    {
                        ct.ThrowIfCancellationRequested();
                        if (File.Exists(entry.FullPath))
                        {
                            File.Delete(entry.FullPath);
                            deletedCount++;
                        }
                    }
                }, ct);

                var deletedPaths = new HashSet<string>(selected.Select(s => s.FullPath), StringComparer.OrdinalIgnoreCase);
                _allScannedMetadata.RemoveAll(m => deletedPaths.Contains(m.FullPath));
                _allScannedItems.RemoveAll(i => deletedPaths.Contains(i.FullPath));
                ApplyFilter();

                var remaining = DuplicateEntries.Where(e => !deletedPaths.Contains(e.FullPath)).ToList();
                DuplicateEntries.ReplaceAll(remaining);
                HasDuplicates = remaining.Count > 0;
                SuccessMessage = $"Deleted {deletedCount} duplicate file(s), freeing {ByteSizeFormatter.FormatBytes(bytesToFree)}.";
                StatusMessage = SuccessMessage;
            });
    }
}
