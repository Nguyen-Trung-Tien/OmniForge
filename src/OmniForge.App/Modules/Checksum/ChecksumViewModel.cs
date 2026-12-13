using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OmniForge.Core.Common;
using OmniForge.Core.Contracts;
using OmniForge.Core.Models;
using OmniForge.Core.Modules.Checksum;

namespace OmniForge.App.Modules.Checksum;

public sealed class ChecksumResultItem
{
    public string AlgorithmName { get; }
    public string Digest { get; }
    public string FormattedSize { get; }
    public string ElapsedText { get; }
    public IRelayCommand CopyLowerCommand { get; }
    public IRelayCommand CopyUpperCommand { get; }

    public ChecksumResultItem(
        string algorithmName,
        string digest,
        string formattedSize,
        string elapsedText,
        Action<string> copyAction)
    {
        AlgorithmName = algorithmName;
        Digest = digest;
        FormattedSize = formattedSize;
        ElapsedText = elapsedText;
        CopyLowerCommand = new RelayCommand(() => copyAction(digest));
        CopyUpperCommand = new RelayCommand(() => copyAction(digest.ToUpperInvariant()));
    }
}

public sealed partial class ChecksumViewModel : ToolViewModelBase, IDisposable
{
    private const string ModuleKey = "checksum";

    private readonly IChecksumService _checksumService;
    private readonly IFilePickerService? _filePickerService;
    private readonly IClipboardService? _clipboardService;
    private readonly IWorkspaceHandoffService? _handoffService;
    private readonly IBackgroundTaskRunner? _backgroundTaskRunner;
    private readonly ITaskHistoryRepository? _taskHistoryRepository;
    private readonly IFileSystemService? _fileSystemService;
    private readonly IDispatcherService? _dispatcherService;
    private readonly ILocalizationService? _localizationService;
    private readonly INotificationService? _notificationService;

    private bool _disposed;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsTextMode))]
    [NotifyPropertyChangedFor(nameof(CanCompute))]
    public partial bool IsFileMode { get; set; } = true;

    public bool IsTextMode => !IsFileMode;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanCompute))]
    public partial string InputText { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanCompute))]
    public partial string TargetFilePath { get; set; } = string.Empty;

    [ObservableProperty]
    public partial SupportedHashAlgorithm SelectedAlgorithm { get; set; } = SupportedHashAlgorithm.Sha256;

    [ObservableProperty]
    public partial bool IncludeMd5 { get; set; }

    [ObservableProperty]
    public partial bool IncludeSha1 { get; set; }

    [ObservableProperty]
    public partial bool IncludeSha256 { get; set; } = true;

    [ObservableProperty]
    public partial bool IncludeSha384 { get; set; }

    [ObservableProperty]
    public partial bool IncludeSha512 { get; set; } = true;

    public IReadOnlyList<SupportedHashAlgorithm> AvailableAlgorithms { get; } =
    [
        SupportedHashAlgorithm.Md5,
        SupportedHashAlgorithm.Sha1,
        SupportedHashAlgorithm.Sha256,
        SupportedHashAlgorithm.Sha384,
        SupportedHashAlgorithm.Sha512
    ];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasComputedHash))]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    public partial string ComputedHash { get; set; } = string.Empty;

    public bool HasComputedHash => !string.IsNullOrEmpty(ComputedHash) || HashResults.Count > 0;
    public bool IsEmpty => !HasComputedHash;

    [ObservableProperty]
    public partial string FormattedFileSize { get; set; } = "—";

    [ObservableProperty]
    public partial string ExpectedHash { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasComparison))]
    [NotifyPropertyChangedFor(nameof(IsHashMismatch))]
    public partial string ComparisonStatusText { get; set; } = string.Empty;

    public bool HasComparison => !string.IsNullOrEmpty(ComparisonStatusText);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsHashMismatch))]
    public partial bool IsHashMatch { get; set; }

    public bool IsHashMismatch => HasComparison && !IsHashMatch;

    [ObservableProperty]
    public partial string? ErrorCode { get; set; }

    [ObservableProperty]
    public partial string? CorrelationId { get; set; }

    public ObservableCollection<ChecksumResultItem> HashResults { get; } = [];
    public ObservableCollection<TaskHistoryRecord> RecentHistory { get; } = [];

    public bool CanCompute => IsFileMode
        ? (!string.IsNullOrWhiteSpace(TargetFilePath) && IsNotBusy)
        : (!string.IsNullOrEmpty(InputText) && IsNotBusy);

    public ChecksumViewModel(
        IChecksumService checksumService,
        IFilePickerService? filePickerService = null,
        IClipboardService? clipboardService = null,
        IWorkspaceHandoffService? handoffService = null,
        IBackgroundTaskRunner? backgroundTaskRunner = null,
        ITaskHistoryRepository? taskHistoryRepository = null,
        IFileSystemService? fileSystemService = null,
        IDispatcherService? dispatcherService = null,
        ILocalizationService? localizationService = null,
        INotificationService? notificationService = null)
    {
        _checksumService = checksumService ?? throw new ArgumentNullException(nameof(checksumService));
        _filePickerService = filePickerService;
        _clipboardService = clipboardService;
        _handoffService = handoffService;
        _backgroundTaskRunner = backgroundTaskRunner;
        _taskHistoryRepository = taskHistoryRepository;
        _fileSystemService = fileSystemService;
        _dispatcherService = dispatcherService;
        _localizationService = localizationService;
        _notificationService = notificationService;

        _ = LoadHistoryAsync();
    }

    private string Loc(string key, string fallback)
    {
        var val = _localizationService?.GetString(key);
        return string.IsNullOrEmpty(val) || val.StartsWith('[') ? fallback : val;
    }

    private async Task LoadHistoryAsync()
    {
        if (_taskHistoryRepository is null) return;
        var res = await _taskHistoryRepository.QueryAsync(ModuleKey, limit: 8);
        if (res.IsSuccess)
        {
            Enqueue(() =>
            {
                RecentHistory.Clear();
                foreach (var item in res.Value) RecentHistory.Add(item);
            });
        }
    }

    public async Task ConsumePendingHandoffAsync()
    {
        if (_handoffService is null) return;
        var pending = _handoffService.ConsumePendingFiles();
        if (pending.Count == 0) return;

        bool exists = _fileSystemService is not null
            ? (await _fileSystemService.FileExistsAsync(pending[0])) is { IsSuccess: true, Value: true }
            : await Task.Run(() => File.Exists(pending[0]));

        if (exists)
        {
            IsFileMode = true;
            TargetFilePath = pending[0];
            await ComputeHashAsync(CancellationToken.None);
        }
    }

    [RelayCommand]
    private async Task BrowseFileAsync(CancellationToken cancellationToken)
    {
        if (_filePickerService is null) return;

        var result = await _filePickerService.PickSingleFileAsync(cancellationToken: cancellationToken);
        if (result.IsSuccess && !string.IsNullOrWhiteSpace(result.Value))
        {
            TargetFilePath = result.Value;
            await ComputeHashAsync(cancellationToken);
        }
    }

    private List<SupportedHashAlgorithm> GetSelectedAlgorithms()
    {
        var list = new List<SupportedHashAlgorithm>();
        if (IncludeMd5) list.Add(SupportedHashAlgorithm.Md5);
        if (IncludeSha1) list.Add(SupportedHashAlgorithm.Sha1);
        if (IncludeSha256) list.Add(SupportedHashAlgorithm.Sha256);
        if (IncludeSha384) list.Add(SupportedHashAlgorithm.Sha384);
        if (IncludeSha512) list.Add(SupportedHashAlgorithm.Sha512);
        if (!list.Contains(SelectedAlgorithm))
        {
            list.Insert(0, SelectedAlgorithm);
        }
        return list;
    }

    [RelayCommand]
    private async Task ComputeHashAsync(CancellationToken cancellationToken)
    {
        ErrorCode = null;
        CorrelationId = null;
        ClearError();
        ComparisonStatusText = string.Empty;

        var algos = GetSelectedAlgorithms();

        if (IsTextMode)
        {
            if (string.IsNullOrEmpty(InputText))
            {
                ErrorCode = ErrorCodes.VALIDATION_EMPTY_INPUT;
                ErrorMessage = Loc(ErrorCodes.GetResourceKey(ErrorCodes.VALIDATION_EMPTY_INPUT), "Please enter text to hash.");
                CorrelationId = CorrelationContext.CurrentId;
                return;
            }

            string text = InputText;
            var results = await RunSafeAsync(
                ct => Task.Run(() =>
                {
                    var items = new List<FileHashResult>();
                    foreach (var algo in algos)
                    {
                        ct.ThrowIfCancellationRequested();
                        var r = _checksumService.ComputeTextHash(text, algo);
                        if (r.IsFailure) return Result.Failure<List<FileHashResult>>(r.Error);
                        items.Add(r.Value);
                    }
                    return Result.Success(items);
                }, ct),
                busyStatus: $"Hashing text ({algos.Count} algorithms)...",
                successStatus: "Text hash computed.",
                cancellationToken: cancellationToken);

            if (results is not null)
            {
                PopulateHashResults(results);
            }
            return;
        }

        if (string.IsNullOrWhiteSpace(TargetFilePath))
        {
            ErrorCode = ErrorCodes.VALIDATION_EMPTY_INPUT;
            ErrorMessage = Loc(ErrorCodes.GetResourceKey(ErrorCodes.VALIDATION_EMPTY_INPUT), "Please select or enter a valid file path.");
            CorrelationId = CorrelationContext.CurrentId;
            return;
        }

        var pathValidation = SecurityGuard.ValidateSafePath(TargetFilePath);
        if (pathValidation.IsFailure)
        {
            ErrorCode = pathValidation.Error.Code;
            ErrorMessage = Loc(ErrorCodes.GetResourceKey(pathValidation.Error.Code), pathValidation.Error.Message);
            CorrelationId = CorrelationContext.CurrentId;
            return;
        }

        var sw = Stopwatch.StartNew();
        Result<List<FileHashResult>>? batchResult = null;

        if (_backgroundTaskRunner is not null)
        {
            IsBusy = true;
            IsIndeterminate = false;
            batchResult = await _backgroundTaskRunner.RunAsync(
                ModuleKey,
                async (taskProgress, ct) =>
                {
                    var list = new List<FileHashResult>();
                    for (int i = 0; i < algos.Count; i++)
                    {
                        ct.ThrowIfCancellationRequested();
                        var algo = algos[i];
                        int idx = i;
                        var progress = new Progress<double>(p =>
                        {
                            double overall = ((idx + (p / 100.0)) / algos.Count) * 100.0;
                            ReportProgress(overall, $"{algo} ({p:F0}%)");
                            taskProgress.Report(new TaskProgressReport(string.Empty, ModuleKey, overall, idx, algos.Count, algo.ToString()));
                        });
                        var r = await _checksumService.ComputeFileHashAsync(pathValidation.Value, algo, progress, ct);
                        if (r.IsFailure) return Result.Failure<List<FileHashResult>>(r.Error);
                        list.Add(r.Value);
                    }
                    return Result.Success(list);
                },
                cancellationToken: cancellationToken);
            IsBusy = false;
        }
        else
        {
            var unwrapped = await RunSafeAsync(
                async ct =>
                {
                    var list = new List<FileHashResult>();
                    for (int i = 0; i < algos.Count; i++)
                    {
                        var algo = algos[i];
                        var progress = new Progress<double>(p => ReportProgress((int)p, $"{algo} ({p:F0}%)"));
                        var r = await _checksumService.ComputeFileHashAsync(pathValidation.Value, algo, progress, ct);
                        if (r.IsFailure) return Result.Failure<List<FileHashResult>>(r.Error);
                        list.Add(r.Value);
                    }
                    return Result.Success(list);
                },
                busyStatus: "Hashing file...",
                successStatus: "Hash computation completed.",
                cancellationToken: cancellationToken);

            if (unwrapped is not null)
            {
                batchResult = Result.Success(unwrapped);
            }
        }

        sw.Stop();

        if (_taskHistoryRepository is not null)
        {
            await _taskHistoryRepository.RecordAsync(new TaskHistoryRecord(
                Guid.NewGuid().ToString("N"),
                ModuleKey,
                CorrelationContext.CurrentId,
                batchResult is { IsSuccess: true } ? "Succeeded" : "Failed",
                batchResult is { IsSuccess: true } ? batchResult.Value.Count : 0,
                sw.ElapsedMilliseconds,
                batchResult is { IsFailure: true } ? batchResult.Error.Code : null,
                DateTimeOffset.UtcNow), cancellationToken);
            await LoadHistoryAsync();
        }

        if (batchResult is { IsFailure: true })
        {
            if (batchResult.Error.Code != ErrorCodes.INTERNAL_CANCELLED)
            {
                ErrorCode = batchResult.Error.Code;
                ErrorMessage = Loc(ErrorCodes.GetResourceKey(batchResult.Error.Code), batchResult.Error.Code);
                CorrelationId = CorrelationContext.CurrentId;
            }
            return;
        }

        if (batchResult is { IsSuccess: true })
        {
            PopulateHashResults(batchResult.Value);
        }
    }

    private void PopulateHashResults(List<FileHashResult> results)
    {
        HashResults.Clear();
        foreach (var r in results)
        {
            HashResults.Add(new ChecksumResultItem(
                r.Algorithm,
                r.HexDigest,
                ByteSizeFormatter.FormatBytes(r.BytesProcessed),
                $"{r.Duration.TotalMilliseconds:F0} ms",
                CopyDigestText));
        }

        var primary = results.FirstOrDefault(r => string.Equals(r.Algorithm, "SHA256", StringComparison.OrdinalIgnoreCase))
                      ?? (results.Count > 0 ? results[0] : null);

        if (primary is not null)
        {
            ComputedHash = primary.HexDigest;
            FormattedFileSize = ByteSizeFormatter.FormatBytes(primary.BytesProcessed);
        }

        OnPropertyChanged(nameof(HasComputedHash));
        OnPropertyChanged(nameof(IsEmpty));

        if (!string.IsNullOrWhiteSpace(ExpectedHash))
        {
            VerifyHashComparison();
        }
    }

    private void CopyDigestText(string text)
    {
        if (_clipboardService is null || string.IsNullOrEmpty(text)) return;
        _clipboardService.CopyText(text);
        _notificationService?.ShowToast("Copied", text[..Math.Min(16, text.Length)] + "...", DialogSeverity.Success);
    }

    [RelayCommand]
    private async Task ExportSha256Async(CancellationToken cancellationToken)
    {
        var sha256 = HashResults.FirstOrDefault(r => string.Equals(r.AlgorithmName, "SHA256", StringComparison.OrdinalIgnoreCase))?.Digest
                     ?? ComputedHash;
        if (string.IsNullOrWhiteSpace(sha256) || string.IsNullOrWhiteSpace(TargetFilePath)) return;

        string exportPath = TargetFilePath + ".sha256";
        string line = $"{sha256}  {Path.GetFileName(TargetFilePath)}{Environment.NewLine}";

        if (_fileSystemService is not null)
        {
            var res = await _fileSystemService.WriteAllTextAsync(exportPath, line, cancellationToken);
            if (res.IsFailure)
            {
                ErrorCode = res.Error.Code;
                ErrorMessage = Loc(ErrorCodes.GetResourceKey(res.Error.Code), res.Error.Message);
                CorrelationId = CorrelationContext.CurrentId;
                return;
            }
        }
        else
        {
            await File.WriteAllTextAsync(exportPath, line, cancellationToken);
        }

        _notificationService?.ShowToast(Loc(LocalizationKeys.Checksum_ExportSha256, "Exported .sha256"), Path.GetFileName(exportPath), DialogSeverity.Success);
    }

    [RelayCommand]
    private void VerifyHashComparison()
    {
        if (string.IsNullOrWhiteSpace(ComputedHash))
        {
            ComparisonStatusText = "Please compute the file hash first.";
            IsHashMatch = false;
            return;
        }

        if (string.IsNullOrWhiteSpace(ExpectedHash))
        {
            ComparisonStatusText = "Please enter an expected hash to compare.";
            IsHashMatch = false;
            return;
        }

        var comparison = _checksumService.CompareHashes(ComputedHash, ExpectedHash);
        IsHashMatch = comparison.IsMatch;
        ComparisonStatusText = comparison.Details;
    }

    [RelayCommand]
    private void CopyComputedHash() => CopyDigestText(ComputedHash);

    [RelayCommand]
    private void CopyUpperHash() => CopyDigestText(ComputedHash.ToUpperInvariant());

    [RelayCommand]
    private void CopyDetailedReport()
    {
        if (_clipboardService is null || string.IsNullOrEmpty(ComputedHash)) return;
        string fileName = Path.GetFileName(TargetFilePath);
        string report = $"File: {fileName}\nAlgorithm: {SelectedAlgorithm}\nHash: {ComputedHash}\nSize: {FormattedFileSize}";
        _clipboardService.CopyText(report);
    }

    [RelayCommand]
    private async Task PasteExpectedHashAsync()
    {
        if (_clipboardService is null) return;
        var res = await _clipboardService.GetTextAsync();
        if (res.IsSuccess && !string.IsNullOrWhiteSpace(res.Value))
        {
            ExpectedHash = res.Value.Trim();
            if (!string.IsNullOrWhiteSpace(ComputedHash))
            {
                VerifyHashComparison();
            }
        }
    }

    [RelayCommand]
    private void ClearAll()
    {
        TargetFilePath = string.Empty;
        ComputedHash = string.Empty;
        ExpectedHash = string.Empty;
        ComparisonStatusText = string.Empty;
        FormattedFileSize = "—";
        IsHashMatch = false;
        HashResults.Clear();
        ErrorCode = null;
        CorrelationId = null;
        ClearError();
        OnPropertyChanged(nameof(HasComputedHash));
        OnPropertyChanged(nameof(IsEmpty));
    }

    partial void OnTargetFilePathChanged(string value) => OnPropertyChanged(nameof(CanCompute));

    partial void OnSelectedAlgorithmChanged(SupportedHashAlgorithm value)
    {
        if (!string.IsNullOrWhiteSpace(TargetFilePath) && IsNotBusy)
        {
            _ = ComputeHashIfExistsAsync(TargetFilePath);
        }
    }

    private async Task ComputeHashIfExistsAsync(string path)
    {
        bool exists = _fileSystemService is not null
            ? (await _fileSystemService.FileExistsAsync(path)) is { IsSuccess: true, Value: true }
            : await Task.Run(() => File.Exists(path));

        if (exists)
        {
            await ComputeHashAsync(CancellationToken.None);
        }
    }

    partial void OnExpectedHashChanged(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            ComparisonStatusText = string.Empty;
            IsHashMatch = false;
            return;
        }

        if (!string.IsNullOrWhiteSpace(ComputedHash))
        {
            VerifyHashComparison();
        }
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

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        CancelCurrentOperationCommand.Execute(null);
        GC.SuppressFinalize(this);
    }
}
