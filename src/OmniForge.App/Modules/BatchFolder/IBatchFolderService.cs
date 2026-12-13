using OmniForge.Core.Common;
using OmniForge.Core.Contracts;
using OmniForge.Core.Models;
using OmniForge.Core.Modules.FolderCreator;
using OmniForge.Services.Security;

namespace OmniForge.App.Modules.BatchFolder;

/// <summary>
/// Service abstraction for batch folder creation and dry-run preview operations.
/// </summary>
public interface IBatchFolderService
{
    /// <summary>
    /// Executes a dry-run inspection to preview the directory tree and detect collisions.
    /// </summary>
    Result<FolderDryRunResult> InspectDryRun(
        string rootDirectory,
        string rawInput,
        FolderInputMode mode = FolderInputMode.TreeHierarchy,
        FolderConflictResolution conflictResolution = FolderConflictResolution.SkipExisting,
        int startSequence = 1,
        DateTime? referenceTime = null);

    /// <summary>
    /// Asynchronously creates directories on disk with error isolation.
    /// </summary>
    Task<Result<FolderExecutionSummary>> ExecuteCreationAsync(
        IReadOnlyList<FolderItemNode> items,
        IProgress<BatchProgressReport>? progress = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Imports a list of folder names or relative paths from an Excel (.xlsx), CSV, TSV, or TXT file asynchronously.
    /// </summary>
    Task<Result<IReadOnlyList<string>>> ImportFolderListFromFileAsync(
        string filePath,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Parses folder names from raw text lines, supporting delimiters and optional sanitization.
    /// </summary>
    Result<IReadOnlyList<string>> ParseFolderListFromText(string rawText, bool sanitize = true);

    /// <summary>
    /// Validates planned paths against <see cref="FileSystemGuard"/> to block path traversal.
    /// </summary>
    Result ValidatePlannedPaths(string rootDirectory, IReadOnlyList<FolderItemNode> items);

    /// <summary>
    /// Safely removes newly created empty directories in reverse order.
    /// </summary>
    Task<Result<int>> UndoCreatedFoldersAsync(
        IReadOnlyList<string> createdFolderPaths,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Default implementation of <see cref="IBatchFolderService"/> delegating to <see cref="FolderCreatorEngine"/>.
/// </summary>
public sealed class BatchFolderService : IBatchFolderService
{
    private readonly IFolderCreatorEngine _engine;

    public BatchFolderService(IFolderCreatorEngine? engine = null)
    {
        _engine = engine ?? new FolderCreatorEngine();
    }

    /// <inheritdoc />
    public Result<FolderDryRunResult> InspectDryRun(
        string rootDirectory,
        string rawInput,
        FolderInputMode mode = FolderInputMode.TreeHierarchy,
        FolderConflictResolution conflictResolution = FolderConflictResolution.SkipExisting,
        int startSequence = 1,
        DateTime? referenceTime = null)
    {
        return _engine.InspectDryRun(rootDirectory, rawInput, mode, conflictResolution, startSequence, referenceTime);
    }

    /// <inheritdoc />
    public Task<Result<FolderExecutionSummary>> ExecuteCreationAsync(
        IReadOnlyList<FolderItemNode> items,
        IProgress<BatchProgressReport>? progress = null,
        CancellationToken cancellationToken = default)
    {
        return _engine.ExecuteCreationAsync(items, progress, cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result<IReadOnlyList<string>>> ImportFolderListFromFileAsync(
        string filePath,
        CancellationToken cancellationToken = default)
    {
        return FolderParser.ImportFromFileAsync(filePath, cancellationToken);
    }

    /// <inheritdoc />
    public Result<IReadOnlyList<string>> ParseFolderListFromText(string rawText, bool sanitize = true)
    {
        return FolderParser.ParseLinesFromText(rawText, sanitize);
    }

    /// <inheritdoc />
    public Result ValidatePlannedPaths(string rootDirectory, IReadOnlyList<FolderItemNode> items)
    {
        if (string.IsNullOrWhiteSpace(rootDirectory))
        {
            return Result.Success();
        }

        var rootCheck = FileSystemGuard.ValidatePath(rootDirectory);
        if (rootCheck.IsFailure)
        {
            return Result.Failure(rootCheck.Error);
        }

        foreach (var item in items)
        {
            var check = FileSystemGuard.ValidatePath(item.FullPath, rootCheck.Value);
            if (check.IsFailure)
            {
                return Result.Failure(check.Error);
            }
        }

        return Result.Success();
    }

    /// <inheritdoc />
    public async Task<Result<int>> UndoCreatedFoldersAsync(
        IReadOnlyList<string> createdFolderPaths,
        CancellationToken cancellationToken = default)
    {
        if (createdFolderPaths is null || createdFolderPaths.Count == 0)
        {
            return Result.Success(0);
        }

        return await Task.Run(() =>
        {
            int removed = 0;
            // Reverse order (deepest child directories first)
            for (int i = createdFolderPaths.Count - 1; i >= 0; i--)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var path = createdFolderPaths[i];
                if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
                {
                    continue;
                }

                try
                {
                    // Only delete if empty so pre-existing user files are never touched
                    if (!Directory.EnumerateFileSystemEntries(path).Any())
                    {
                        Directory.Delete(path, recursive: false);
                        removed++;
                    }
                }
                catch
                {
                    // Best-effort per folder; continue rolling back remaining empty folders
                }
            }

            return Result.Success(removed);
        }, cancellationToken).ConfigureAwait(false);
    }
}

