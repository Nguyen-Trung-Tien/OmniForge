using System.Text.RegularExpressions;
using OmniForge.Core.Common;

namespace OmniForge.Services.Security;

/// <summary>
/// OS-level filesystem security guardrails for path canonicalization, traversal & symlink escape prevention,
/// write-permission/disk-space pre-checks, sharing-violation detection, and ReDoS-safe regex execution.
/// </summary>
public sealed class FileSystemGuard
{
    public static readonly TimeSpan DefaultRegexTimeout = TimeSpan.FromMilliseconds(250);

    private const int HResultSharingViolation = unchecked((int)0x80070020);
    private const int HResultLockViolation = unchecked((int)0x80070021);

    /// <summary>
    /// Validates and canonicalizes <paramref name="inputPath"/> against <paramref name="allowedRootDirectory"/>,
    /// rejecting <c>..</c> escapes, null bytes, reserved Windows device names, and symlink/reparse-point escapes.
    /// </summary>
    public static Result<string> ValidatePath(string? inputPath, string? allowedRootDirectory = null, bool rejectReparsePoints = true)
    {
        var coreCheck = SecurityGuard.ValidateSafePath(inputPath, allowedRootDirectory);
        if (coreCheck.IsFailure)
        {
            return coreCheck;
        }

        var fullPath = coreCheck.Value;
        if (rejectReparsePoints && ContainsReparsePointInChain(fullPath, allowedRootDirectory))
        {
            return Result.Failure<string>(
                ErrorCodes.OS_PERM_TRAVERSAL_BLOCKED,
                new Dictionary<string, string> { ["reason"] = "reparse_point", ["path"] = fullPath });
        }

        return Result.Success(fullPath);
    }

    /// <summary>
    /// Verifies that the target directory exists (or can be created) and is writable by the current user.
    /// </summary>
    public static async Task<Result> EnsureWritableDirectoryAsync(string directoryPath, CancellationToken cancellationToken = default)
    {
        var pathCheck = ValidatePath(directoryPath);
        if (pathCheck.IsFailure)
        {
            return Result.Failure(pathCheck.Error);
        }

        var fullDir = pathCheck.Value;
        try
        {
            await Task.Run(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                Directory.CreateDirectory(fullDir);

                var probeFile = Path.Combine(fullDir, $".omniforge_write_probe_{Guid.NewGuid():N}.tmp");
                using (var fs = new FileStream(probeFile, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose))
                {
                    fs.WriteByte(0);
                }
            }, cancellationToken).ConfigureAwait(false);

            return Result.Success();
        }
        catch (OperationCanceledException)
        {
            return Result.Failure(ErrorCodes.INTERNAL_CANCELLED);
        }
        catch (UnauthorizedAccessException)
        {
            return Result.Failure(ErrorCodes.OS_PERM_DENIED, new Dictionary<string, string> { ["path"] = fullDir });
        }
        catch (PathTooLongException)
        {
            return Result.Failure(ErrorCodes.IO_PATH_TOO_LONG, new Dictionary<string, string> { ["path"] = fullDir });
        }
        catch (IOException ex)
        {
            return Result.Failure(MapIoErrorCode(ex), new Dictionary<string, string> { ["path"] = fullDir });
        }
    }

    /// <summary>
    /// Checks that the volume hosting <paramref name="targetPath"/> has at least <paramref name="requiredBytes"/> available.
    /// </summary>
    public static Result CheckAvailableDiskSpace(string targetPath, long requiredBytes)
    {
        if (requiredBytes <= 0)
        {
            return Result.Success();
        }

        var pathCheck = ValidatePath(targetPath, rejectReparsePoints: false);
        if (pathCheck.IsFailure)
        {
            return Result.Failure(pathCheck.Error);
        }

        try
        {
            var root = Path.GetPathRoot(pathCheck.Value);
            if (string.IsNullOrWhiteSpace(root))
            {
                return Result.Failure(ErrorCodes.IO_DIR_NOT_FOUND);
            }

            var drive = new DriveInfo(root);
            if (!drive.IsReady)
            {
                return Result.Failure(ErrorCodes.IO_DIR_NOT_FOUND, new Dictionary<string, string> { ["root"] = root });
            }

            if (drive.AvailableFreeSpace < requiredBytes)
            {
                return Result.Failure(
                    ErrorCodes.UPDATE_DISK_SPACE_LOW,
                    new Dictionary<string, string>
                    {
                        ["availableBytes"] = drive.AvailableFreeSpace.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        ["requiredBytes"] = requiredBytes.ToString(System.Globalization.CultureInfo.InvariantCulture)
                    });
            }

            return Result.Success();
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException)
        {
            return Result.Failure(ErrorCodes.IO_DIR_NOT_FOUND);
        }
    }

    /// <summary>
    /// Executes a regex replacement/match with a strict 250ms ReDoS timeout, mapping timeout or syntax errors to canonical codes.
    /// </summary>
    public static Result<string> SafeRegexReplace(string input, string pattern, string replacement, RegexOptions options = RegexOptions.None)
    {
        if (input is null || string.IsNullOrEmpty(pattern))
        {
            return Result.Failure<string>(ErrorCodes.VALIDATION_EMPTY_INPUT);
        }

        try
        {
            var regex = new Regex(pattern, options, DefaultRegexTimeout);
            return Result.Success(regex.Replace(input, replacement ?? string.Empty));
        }
        catch (RegexMatchTimeoutException)
        {
            return Result.Failure<string>(ErrorCodes.REGEX_TIMEOUT);
        }
        catch (ArgumentException)
        {
            return Result.Failure<string>(ErrorCodes.REGEX_INVALID_PATTERN);
        }
    }

    /// <summary>
    /// Maps an <see cref="IOException"/> to <see cref="ErrorCodes.IO_FILE_LOCKED"/> for sharing/lock violations.
    /// </summary>
    public static string MapIoErrorCode(IOException exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        return exception.HResult is HResultSharingViolation or HResultLockViolation
            ? ErrorCodes.IO_FILE_LOCKED
            : ErrorCodes.INTERNAL_UNEXPECTED;
    }

    private static bool ContainsReparsePointInChain(string fullPath, string? allowedRootDirectory)
    {
        var stopAt = string.IsNullOrWhiteSpace(allowedRootDirectory)
            ? Path.GetPathRoot(fullPath)
            : Path.GetFullPath(allowedRootDirectory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        var current = fullPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        while (!string.IsNullOrEmpty(current))
        {
            if (File.Exists(current) || Directory.Exists(current))
            {
                var attrs = File.GetAttributes(current);
                if ((attrs & FileAttributes.ReparsePoint) != 0)
                {
                    return true;
                }
            }

            if (!string.IsNullOrEmpty(stopAt) &&
                string.Equals(current, stopAt.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), StringComparison.OrdinalIgnoreCase))
            {
                break;
            }

            var parent = Path.GetDirectoryName(current);
            if (string.IsNullOrEmpty(parent) || string.Equals(parent, current, StringComparison.OrdinalIgnoreCase))
            {
                break;
            }

            current = parent;
        }

        return false;
    }
}
