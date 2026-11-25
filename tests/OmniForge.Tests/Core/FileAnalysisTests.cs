using OmniForge.Core.Models;
using OmniForge.Core.Modules.FileAnalysis;

namespace OmniForge.Tests.Core;

public sealed class FileAnalysisTests : IDisposable
{
    private readonly string _tempDir;

    public FileAnalysisTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"OmniForge_FileAnalysis_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    [Fact]
    public async Task DuplicateFinder_ShouldDetectIdenticalFiles_AndIgnoreSameSizeDifferentContent()
    {
        string subDir = Path.Combine(_tempDir, "Sub");
        Directory.CreateDirectory(subDir);

        string dup1 = Path.Combine(_tempDir, "a.txt");
        string dup2 = Path.Combine(subDir, "a_copy.txt");
        string sameSizeDiff = Path.Combine(_tempDir, "b.txt");
        string zero1 = Path.Combine(_tempDir, "empty1.txt");
        string zero2 = Path.Combine(_tempDir, "empty2.txt");

        await File.WriteAllTextAsync(dup1, "OmniForge-Duplicate-Payload-12345");
        await File.WriteAllTextAsync(dup2, "OmniForge-Duplicate-Payload-12345");
        await File.WriteAllTextAsync(sameSizeDiff, "OmniForge-Different-Payload-12345");
        await File.WriteAllBytesAsync(zero1, []);
        await File.WriteAllBytesAsync(zero2, []);

        var files = new[]
        {
            FileMetadata.FromPath(dup1),
            FileMetadata.FromPath(dup2),
            FileMetadata.FromPath(sameSizeDiff),
            FileMetadata.FromPath(zero1),
            FileMetadata.FromPath(zero2)
        };

        var result = await DuplicateFinderEngine.FindDuplicatesAsync(files);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value.DuplicateGroupCount);
        Assert.Equal(2, result.Value.DuplicateFileCount);
        Assert.Equal(files[0].SizeBytes, result.Value.TotalReclaimableBytes);
    }

    [Fact]
    public async Task DiskAnalyzer_ShouldGroupByTopFolderAndExtension()
    {
        string folderA = Path.Combine(_tempDir, "Logs");
        Directory.CreateDirectory(folderA);

        string f1 = Path.Combine(folderA, "app.log");
        string f2 = Path.Combine(_tempDir, "readme.md");

        await File.WriteAllBytesAsync(f1, new byte[1024]);
        await File.WriteAllBytesAsync(f2, new byte[256]);

        var files = new[]
        {
            FileMetadata.FromPath(f1),
            FileMetadata.FromPath(f2)
        };

        var analysis = DiskAnalyzerEngine.Analyze(files, _tempDir);

        Assert.Equal(1280, analysis.TotalBytes);
        Assert.Equal(2, analysis.TotalFiles);
        Assert.Equal("Logs", analysis.TopFolders[0].FolderName);
        Assert.Equal(".LOG", analysis.ByExtension[0].Extension);
    }
}
