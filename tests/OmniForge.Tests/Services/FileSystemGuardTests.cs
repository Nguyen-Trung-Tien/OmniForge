using OmniForge.Core.Common;
using OmniForge.Services;
using OmniForge.Services.Security;

namespace OmniForge.Tests.Services;

public sealed class FileSystemGuardTests : IDisposable
{
    private readonly string _tempRoot;

    public FileSystemGuardTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), "OmniForge_GuardTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempRoot);
    }

    [Fact]
    public void ValidatePath_TraversalAttempt_ShouldReturnTraversalBlocked()
    {
        var evilPath = Path.Combine(_tempRoot, "..", "OutsideRoot", "secret.txt");
        var result = FileSystemGuard.ValidatePath(evilPath, _tempRoot);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorCodes.OS_PERM_TRAVERSAL_BLOCKED, result.Error.Code);
    }

    [Fact]
    public void SafeRegexReplace_CatastrophicBacktracking_ShouldTimeoutWithRegexTimeoutCode()
    {
        // Classic ReDoS pattern with exponential backtracking
        const string evilPattern = @"^(a+)+$";
        var evilInput = new string('a', 35) + "!";

        var result = FileSystemGuard.SafeRegexReplace(evilInput, evilPattern, "x");

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorCodes.REGEX_TIMEOUT, result.Error.Code);
    }

    [Fact]
    public async Task FileSystemService_LockedFile_ShouldMapToIoFileLocked()
    {
        var lockedPath = Path.Combine(_tempRoot, "locked.txt");
        await File.WriteAllTextAsync(lockedPath, "locked content");

        var fs = new FileSystemService();

        // Hold an exclusive lock on the file
        await using var lockStream = new FileStream(lockedPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        var readResult = await fs.ReadAllTextAsync(lockedPath);

        Assert.True(readResult.IsFailure);
        Assert.Equal(ErrorCodes.IO_FILE_LOCKED, readResult.Error.Code);
    }

    [Fact]
    public void CheckAvailableDiskSpace_ExcessiveRequirement_ShouldReturnDiskSpaceLow()
    {
        var result = FileSystemGuard.CheckAvailableDiskSpace(_tempRoot, long.MaxValue);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorCodes.UPDATE_DISK_SPACE_LOW, result.Error.Code);
    }

    [Fact]
    public async Task EnsureWritableDirectoryAsync_ValidDirectory_ShouldSucceed()
    {
        var targetDir = Path.Combine(_tempRoot, "writable_sub");
        var result = await FileSystemGuard.EnsureWritableDirectoryAsync(targetDir);

        Assert.True(result.IsSuccess);
        Assert.True(Directory.Exists(targetDir));
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempRoot))
            {
                Directory.Delete(_tempRoot, recursive: true);
            }
        }
        catch
        {
            // Ignore temp cleanup
        }
    }
}
