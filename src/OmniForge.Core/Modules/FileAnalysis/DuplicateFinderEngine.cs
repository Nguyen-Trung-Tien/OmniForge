using System.Buffers;
using System.Security.Cryptography;
using OmniForge.Core.Common;
using OmniForge.Core.Models;
using OmniForge.Core.Modules.Checksum;

namespace OmniForge.Core.Modules.FileAnalysis;

public sealed record DuplicateGroup(
    string Hash,
    long FileSizeBytes,
    string FormattedSize,
    long ReclaimableBytes,
    string FormattedReclaimableSize,
    IReadOnlyList<FileMetadata> Files);

public sealed record DuplicateScanResult(
    int TotalFilesScanned,
    int DuplicateGroupCount,
    int DuplicateFileCount,
    long TotalReclaimableBytes,
    string FormattedReclaimableBytes,
    IReadOnlyList<DuplicateGroup> Groups);

/// <summary>
/// High-speed 3-phase duplicate file detection engine:
/// 1. Group by exact file size (> 0 bytes)
/// 2. Partial head+tail (4KB + 4KB) SHA-256 fingerprint
/// 3. Full streaming SHA-256 verification via StreamHashEngine
/// </summary>
public static class DuplicateFinderEngine
{
    private const int PartialChunkSize = 4096;

    public static async Task<Result<DuplicateScanResult>> FindDuplicatesAsync(
        IReadOnlyList<FileMetadata> files,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(files);

        try
        {
            // Phase 1: Group by non-zero file size
            var sizeGroups = files
                .Where(f => f.SizeBytes > 0)
                .GroupBy(f => f.SizeBytes)
                .Where(g => g.Count() > 1)
                .ToList();

            if (sizeGroups.Count == 0)
            {
                return Result.Success(new DuplicateScanResult(
                    files.Count, 0, 0, 0, ByteSizeFormatter.FormatBytes(0), []));
            }

            // Phase 2: Partial hash (first 4KB + last 4KB)
            var sizeCandidates = sizeGroups.SelectMany(g => g).ToList();
            var partialMatches = new Dictionary<(long Size, string PartialHash), List<FileMetadata>>();

            for (int i = 0; i < sizeCandidates.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var file = sizeCandidates[i];
                string? partial = await ComputePartialHashAsync(file.FullPath, file.SizeBytes, cancellationToken).ConfigureAwait(false);
                if (partial is not null)
                {
                    var key = (file.SizeBytes, partial);
                    if (!partialMatches.TryGetValue(key, out var list))
                    {
                        list = [];
                        partialMatches[key] = list;
                    }
                    list.Add(file);
                }

                progress?.Report((double)(i + 1) / sizeCandidates.Count * 50.0);
            }

            // Phase 3: Full SHA-256 hash on partial-hash collisions
            var fullCandidates = partialMatches.Values.Where(v => v.Count > 1).SelectMany(v => v).ToList();
            var fullMatches = new Dictionary<string, List<FileMetadata>>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < fullCandidates.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var file = fullCandidates[i];
                var hashResult = await StreamHashEngine.ComputeFileHashAsync(
                    file.FullPath, SupportedHashAlgorithm.Sha256, null, cancellationToken).ConfigureAwait(false);

                if (hashResult.IsSuccess)
                {
                    string hash = hashResult.Value.HexDigest;
                    if (!fullMatches.TryGetValue(hash, out var list))
                    {
                        list = [];
                        fullMatches[hash] = list;
                    }
                    list.Add(file);
                }

                progress?.Report(50.0 + (double)(i + 1) / Math.Max(1, fullCandidates.Count) * 50.0);
            }

            var groups = fullMatches
                .Where(kv => kv.Value.Count > 1)
                .Select(kv =>
                {
                    var orderedFiles = kv.Value.OrderBy(f => f.ModifiedAt).ToList();
                    long size = orderedFiles[0].SizeBytes;
                    long reclaimable = size * (orderedFiles.Count - 1);
                    return new DuplicateGroup(
                        Hash: kv.Key,
                        FileSizeBytes: size,
                        FormattedSize: ByteSizeFormatter.FormatBytes(size),
                        ReclaimableBytes: reclaimable,
                        FormattedReclaimableSize: ByteSizeFormatter.FormatBytes(reclaimable),
                        Files: orderedFiles);
                })
                .OrderByDescending(g => g.ReclaimableBytes)
                .ToList();

            long totalReclaimable = groups.Sum(g => g.ReclaimableBytes);
            int totalDupFiles = groups.Sum(g => g.Files.Count);

            return Result.Success(new DuplicateScanResult(
                TotalFilesScanned: files.Count,
                DuplicateGroupCount: groups.Count,
                DuplicateFileCount: totalDupFiles,
                TotalReclaimableBytes: totalReclaimable,
                FormattedReclaimableBytes: ByteSizeFormatter.FormatBytes(totalReclaimable),
                Groups: groups));
        }
        catch (OperationCanceledException)
        {
            return Result.Failure<DuplicateScanResult>(ErrorCodes.INTERNAL_CANCELLED);
        }
        catch (Exception ex)
        {
            return Result.Failure<DuplicateScanResult>(ErrorCodes.INTERNAL_UNEXPECTED, new Dictionary<string, string> { ["exceptionType"] = ex.GetType().Name });
        }
    }

    private static async Task<string?> ComputePartialHashAsync(string filePath, long fileSize, CancellationToken cancellationToken)
    {
        byte[] buffer = ArrayPool<byte>.Shared.Rent(PartialChunkSize);
        try
        {
            var options = new FileStreamOptions
            {
                Mode = FileMode.Open,
                Access = FileAccess.Read,
                Share = FileShare.Read,
                Options = FileOptions.Asynchronous | FileOptions.RandomAccess
            };

            await using var stream = new FileStream(filePath, options);
            using var hasher = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);

            int headRead = await stream.ReadAsync(buffer.AsMemory(0, PartialChunkSize), cancellationToken).ConfigureAwait(false);
            if (headRead > 0)
            {
                hasher.AppendData(buffer.AsSpan(0, headRead));
            }

            if (fileSize > PartialChunkSize)
            {
                long tailOffset = Math.Max(PartialChunkSize, fileSize - PartialChunkSize);
                stream.Seek(tailOffset, SeekOrigin.Begin);
                int tailRead = await stream.ReadAsync(buffer.AsMemory(0, PartialChunkSize), cancellationToken).ConfigureAwait(false);
                if (tailRead > 0)
                {
                    hasher.AppendData(buffer.AsSpan(0, tailRead));
                }
            }

            Span<byte> digest = stackalloc byte[hasher.HashLengthInBytes];
            hasher.GetHashAndReset(digest);
            return Convert.ToHexStringLower(digest);
        }
        catch
        {
            return null;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }
}
