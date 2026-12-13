using System.Runtime.CompilerServices;
using OmniForge.Core.Common;
using OmniForge.Core.Contracts;

namespace OmniForge.Services;

/// <summary>
/// Asynchronous implementation of <see cref="IFileSystemService"/> strictly avoiding UI thread blocking
/// and wrapping expected operational exceptions in functional <see cref="Result"/> payloads.
/// </summary>
public sealed class FileSystemService : IFileSystemService
{
    public async Task<Result<string>> ReadAllTextAsync(string filePath, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            return Result.Failure<string>(ErrorCodes.VALIDATION_EMPTY_INPUT);
        }

        try
        {
            var normalizedPath = NormalizeExtendedPath(filePath);
            await using var stream = new FileStream(
                normalizedPath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                bufferSize: 4096,
                useAsync: true);
            using var reader = new StreamReader(stream);
            var text = await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
            return Result.Success(text);
        }
        catch (OperationCanceledException)
        {
            return Result.Failure<string>(ErrorCodes.INTERNAL_CANCELLED);
        }
        catch (FileNotFoundException)
        {
            return Result.Failure<string>(ErrorCodes.IO_FILE_NOT_FOUND, new Dictionary<string, string> { ["path"] = filePath });
        }
        catch (DirectoryNotFoundException)
        {
            return Result.Failure<string>(ErrorCodes.IO_DIR_NOT_FOUND, new Dictionary<string, string> { ["path"] = filePath });
        }
        catch (UnauthorizedAccessException)
        {
            return Result.Failure<string>(ErrorCodes.OS_PERM_DENIED, new Dictionary<string, string> { ["path"] = filePath });
        }
        catch (PathTooLongException)
        {
            return Result.Failure<string>(ErrorCodes.IO_PATH_TOO_LONG, new Dictionary<string, string> { ["path"] = filePath });
        }
        catch (IOException ex)
        {
            return Result.Failure<string>(MapIoErrorCode(ex), new Dictionary<string, string> { ["path"] = filePath });
        }
    }

    public async Task<Result> WriteAllTextAsync(string filePath, string content, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            return Result.Failure(ErrorCodes.VALIDATION_EMPTY_INPUT);
        }

        try
        {
            var normalizedPath = NormalizeExtendedPath(filePath);
            var directory = Path.GetDirectoryName(normalizedPath);
            if (!string.IsNullOrEmpty(directory))
            {
                await Task.Run(() =>
                {
                    if (!Directory.Exists(directory))
                    {
                        Directory.CreateDirectory(directory);
                    }
                }, cancellationToken).ConfigureAwait(false);
            }

            await using var stream = new FileStream(
                normalizedPath,
                FileMode.Create,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 4096,
                useAsync: true);
            await using var writer = new StreamWriter(stream);
            await writer.WriteAsync(content.AsMemory(), cancellationToken).ConfigureAwait(false);
            return Result.Success();
        }
        catch (OperationCanceledException)
        {
            return Result.Failure(ErrorCodes.INTERNAL_CANCELLED);
        }
        catch (UnauthorizedAccessException)
        {
            return Result.Failure(ErrorCodes.OS_PERM_DENIED, new Dictionary<string, string> { ["path"] = filePath });
        }
        catch (PathTooLongException)
        {
            return Result.Failure(ErrorCodes.IO_PATH_TOO_LONG, new Dictionary<string, string> { ["path"] = filePath });
        }
        catch (IOException ex)
        {
            return Result.Failure(MapIoErrorCode(ex), new Dictionary<string, string> { ["path"] = filePath });
        }
    }

    public async Task<Result<bool>> FileExistsAsync(string filePath, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            return Result.Failure<bool>(ErrorCodes.VALIDATION_EMPTY_INPUT);
        }

        try
        {
            var normalizedPath = NormalizeExtendedPath(filePath);
            bool exists = await Task.Run(() => File.Exists(normalizedPath), cancellationToken).ConfigureAwait(false);
            return Result.Success(exists);
        }
        catch (OperationCanceledException)
        {
            return Result.Failure<bool>(ErrorCodes.INTERNAL_CANCELLED);
        }
        catch (IOException ex)
        {
            return Result.Failure<bool>(MapIoErrorCode(ex));
        }
        catch (Exception)
        {
            return Result.Failure<bool>(ErrorCodes.INTERNAL_UNEXPECTED);
        }
    }

    public async Task<Result<bool>> DirectoryExistsAsync(string directoryPath, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(directoryPath))
        {
            return Result.Failure<bool>(ErrorCodes.VALIDATION_EMPTY_INPUT);
        }

        try
        {
            var normalizedPath = NormalizeExtendedPath(directoryPath);
            bool exists = await Task.Run(() => Directory.Exists(normalizedPath), cancellationToken).ConfigureAwait(false);
            return Result.Success(exists);
        }
        catch (OperationCanceledException)
        {
            return Result.Failure<bool>(ErrorCodes.INTERNAL_CANCELLED);
        }
        catch (IOException ex)
        {
            return Result.Failure<bool>(MapIoErrorCode(ex));
        }
        catch (Exception)
        {
            return Result.Failure<bool>(ErrorCodes.INTERNAL_UNEXPECTED);
        }
    }

    public async IAsyncEnumerable<string> EnumerateFilesAsync(
        string directoryPath,
        string searchPattern = "*.*",
        SearchOption searchOption = SearchOption.TopDirectoryOnly,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directoryPath);

        var normalizedPath = NormalizeExtendedPath(directoryPath);
        var existsResult = await DirectoryExistsAsync(normalizedPath, cancellationToken).ConfigureAwait(false);
        if (!existsResult.IsSuccess || !existsResult.Value)
        {
            yield break;
        }

        var options = new EnumerationOptions
        {
            IgnoreInaccessible = true,
            RecurseSubdirectories = searchOption == SearchOption.AllDirectories,
            AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.System
        };

        var files = await Task.Run(() => Directory.EnumerateFiles(normalizedPath, searchPattern, options), cancellationToken)
            .ConfigureAwait(false);

        foreach (var file in files)
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return file;
        }
    }

    public async Task<Result<long>> GetDirectorySizeAsync(string directoryPath, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(directoryPath))
        {
            return Result.Failure<long>(ErrorCodes.VALIDATION_EMPTY_INPUT);
        }

        try
        {
            var normalizedPath = NormalizeExtendedPath(directoryPath);
            long totalSize = await Task.Run(() =>
            {
                if (!Directory.Exists(normalizedPath))
                {
                    return -1L;
                }

                var options = new EnumerationOptions
                {
                    IgnoreInaccessible = true,
                    RecurseSubdirectories = true,
                    AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.System
                };

                var dirInfo = new DirectoryInfo(normalizedPath);
                long sum = 0;
                foreach (var fileInfo in dirInfo.EnumerateFiles("*", options))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    try
                    {
                        sum += fileInfo.Length;
                    }
                    catch (IOException)
                    {
                        // Skip transient locked/deleted file during size calculation
                    }
                }

                return sum;
            }, cancellationToken).ConfigureAwait(false);

            if (totalSize < 0)
            {
                return Result.Failure<long>(ErrorCodes.IO_DIR_NOT_FOUND, new Dictionary<string, string> { ["path"] = directoryPath });
            }

            return Result.Success(totalSize);
        }
        catch (OperationCanceledException)
        {
            return Result.Failure<long>(ErrorCodes.INTERNAL_CANCELLED);
        }
        catch (UnauthorizedAccessException)
        {
            return Result.Failure<long>(ErrorCodes.OS_PERM_DENIED, new Dictionary<string, string> { ["path"] = directoryPath });
        }
        catch (PathTooLongException)
        {
            return Result.Failure<long>(ErrorCodes.IO_PATH_TOO_LONG, new Dictionary<string, string> { ["path"] = directoryPath });
        }
        catch (IOException ex)
        {
            return Result.Failure<long>(MapIoErrorCode(ex), new Dictionary<string, string> { ["path"] = directoryPath });
        }
    }

    private static string MapIoErrorCode(IOException ex)
    {
        const int sharingViolation = unchecked((int)0x80070020);
        const int lockViolation = unchecked((int)0x80070021);
        return ex.HResult is sharingViolation or lockViolation
            ? ErrorCodes.IO_FILE_LOCKED
            : ErrorCodes.INTERNAL_UNEXPECTED;
    }

    public static string NormalizeExtendedPath(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var fullPath = Path.GetFullPath(path);
        if (fullPath.Length >= 260 && !fullPath.StartsWith(@"\\?\", StringComparison.Ordinal))
        {
            return @"\\?\" + fullPath;
        }

        return fullPath;
    }
}
