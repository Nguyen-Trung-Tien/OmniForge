using OmniForge.Core.Common;
using OmniForge.Core.Models;

namespace OmniForge.Core.Modules.FileAnalysis;

public sealed record ExtensionUsageItem(
    string Extension,
    int FileCount,
    long TotalBytes,
    string FormattedSize,
    double Percentage);

public sealed record FolderUsageItem(
    string FolderName,
    string FullPath,
    int FileCount,
    long TotalBytes,
    string FormattedSize,
    double Percentage);

public sealed record DiskAnalysisResult(
    long TotalBytes,
    int TotalFiles,
    IReadOnlyList<ExtensionUsageItem> ByExtension,
    IReadOnlyList<FolderUsageItem> TopFolders);

/// <summary>
/// Pure-domain disk space breakdown engine grouping scanned files by extension and top-level directory.
/// </summary>
public static class DiskAnalyzerEngine
{
    public static DiskAnalysisResult Analyze(IReadOnlyList<FileMetadata> files, string rootDirectory)
    {
        ArgumentNullException.ThrowIfNull(files);

        long totalBytes = files.Sum(f => f.SizeBytes);
        double safeTotal = totalBytes > 0 ? totalBytes : 1.0;

        var byExtension = files
            .GroupBy(f => string.IsNullOrEmpty(f.Extension) ? "(No Ext)" : f.Extension.ToUpperInvariant(), StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                long groupBytes = g.Sum(x => x.SizeBytes);
                return new ExtensionUsageItem(
                    Extension: g.Key,
                    FileCount: g.Count(),
                    TotalBytes: groupBytes,
                    FormattedSize: ByteSizeFormatter.FormatBytes(groupBytes),
                    Percentage: Math.Round(groupBytes / safeTotal * 100.0, 1));
            })
            .OrderByDescending(x => x.TotalBytes)
            .Take(25)
            .ToList();

        string normalizedRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(rootDirectory));

        var byFolder = files
            .GroupBy(f => ResolveTopFolder(f.FullPath, normalizedRoot), StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                long groupBytes = g.Sum(x => x.SizeBytes);
                string displayName = string.Equals(g.Key, normalizedRoot, StringComparison.OrdinalIgnoreCase)
                    ? "(Root Folder)"
                    : Path.GetFileName(g.Key);

                return new FolderUsageItem(
                    FolderName: string.IsNullOrEmpty(displayName) ? g.Key : displayName,
                    FullPath: g.Key,
                    FileCount: g.Count(),
                    TotalBytes: groupBytes,
                    FormattedSize: ByteSizeFormatter.FormatBytes(groupBytes),
                    Percentage: Math.Round(groupBytes / safeTotal * 100.0, 1));
            })
            .OrderByDescending(x => x.TotalBytes)
            .Take(25)
            .ToList();

        return new DiskAnalysisResult(totalBytes, files.Count, byExtension, byFolder);
    }

    private static string ResolveTopFolder(string filePath, string normalizedRoot)
    {
        string? dir = Path.GetDirectoryName(filePath);
        if (string.IsNullOrEmpty(dir)) return normalizedRoot;

        string normalizedDir = Path.TrimEndingDirectorySeparator(dir);
        if (string.Equals(normalizedDir, normalizedRoot, StringComparison.OrdinalIgnoreCase))
        {
            return normalizedRoot;
        }

        if (normalizedDir.StartsWith(normalizedRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            string relative = normalizedDir[(normalizedRoot.Length + 1)..];
            int sepIdx = relative.IndexOf(Path.DirectorySeparatorChar);
            string topSegment = sepIdx >= 0 ? relative[..sepIdx] : relative;
            return Path.Combine(normalizedRoot, topSegment);
        }

        return normalizedDir;
    }
}
