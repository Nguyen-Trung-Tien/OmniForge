using System.Buffers;
using System.Diagnostics;
using System.Security.Cryptography;
using OmniForge.Core.Common;

namespace OmniForge.Core.Modules.Checksum;

/// <summary>
/// High-performance, zero-allocation asynchronous streaming hash engine.
/// Utilizes IncrementalHash and ArrayPool&lt;byte&gt;.Shared to avoid LOH allocations.
/// </summary>
public static class StreamHashEngine
{
    private const int DefaultBufferSize = 64 * 1024; // 64 KB sequential read buffer

    public static HashAlgorithmName ToHashAlgorithmName(SupportedHashAlgorithm algorithm) => algorithm switch
    {
        SupportedHashAlgorithm.Md5 => HashAlgorithmName.MD5,
        SupportedHashAlgorithm.Sha1 => HashAlgorithmName.SHA1,
        SupportedHashAlgorithm.Sha256 => HashAlgorithmName.SHA256,
        SupportedHashAlgorithm.Sha384 => HashAlgorithmName.SHA384,
        SupportedHashAlgorithm.Sha512 => HashAlgorithmName.SHA512,
        _ => HashAlgorithmName.SHA256
    };

    /// <summary>
    /// Computes hash for an open stream asynchronously using rented buffers.
    /// </summary>
    public static async Task<Result<FileHashResult>> ComputeStreamHashAsync(
        Stream stream,
        SupportedHashAlgorithm algorithm,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);

        var hashAlgorithm = ToHashAlgorithmName(algorithm);
        byte[] buffer = ArrayPool<byte>.Shared.Rent(DefaultBufferSize);
        var sw = Stopwatch.StartNew();

        try
        {
            long totalLength = 0;
            try
            {
                if (stream.CanSeek)
                {
                    totalLength = stream.Length;
                }
            }
            catch
            {
                // Stream might not support seeking or length
            }

            long totalRead = 0;
            long lastReportTimestamp = Stopwatch.GetTimestamp();
            long reportIntervalTicks = Stopwatch.Frequency / 20; // ~50 ms (20 FPS)
            using var hasher = IncrementalHash.CreateHash(hashAlgorithm);
            int bytesRead;

            while ((bytesRead = await stream.ReadAsync(buffer.AsMemory(0, DefaultBufferSize), cancellationToken).ConfigureAwait(false)) > 0)
            {
                hasher.AppendData(buffer.AsSpan(0, bytesRead));
                totalRead += bytesRead;

                if (progress is not null && totalLength > 0)
                {
                    long now = Stopwatch.GetTimestamp();
                    if (now - lastReportTimestamp >= reportIntervalTicks || totalRead >= totalLength)
                    {
                        lastReportTimestamp = now;
                        progress.Report((double)totalRead / totalLength * 100.0);
                    }
                }
            }

            Span<byte> hashBytes = stackalloc byte[hasher.HashLengthInBytes];
            hasher.GetHashAndReset(hashBytes);
            string hex = Convert.ToHexStringLower(hashBytes);

            return Result.Success(new FileHashResult(hashAlgorithm.Name ?? "SHA256", hex, totalRead, sw.Elapsed));
        }
        catch (OperationCanceledException)
        {
            return Result.Failure<FileHashResult>(ErrorCodes.INTERNAL_CANCELLED);
        }
        catch (Exception ex)
        {
            return Result.Failure<FileHashResult>(ErrorCodes.INTERNAL_UNEXPECTED, new Dictionary<string, string> { ["exceptionType"] = ex.GetType().Name });
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    /// <summary>
    /// Computes file checksum asynchronously from the filesystem.
    /// </summary>
    public static async Task<Result<FileHashResult>> ComputeFileHashAsync(
        string filePath,
        SupportedHashAlgorithm algorithm,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            return Result.Failure<FileHashResult>(ErrorCodes.VALIDATION_EMPTY_INPUT);

        try
        {
            var options = new FileStreamOptions
            {
                Mode = FileMode.Open,
                Access = FileAccess.Read,
                Share = FileShare.Read,
                Options = FileOptions.Asynchronous | FileOptions.SequentialScan,
                BufferSize = DefaultBufferSize
            };

            await using var stream = new FileStream(filePath, options);
            return await ComputeStreamHashAsync(stream, algorithm, progress, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return Result.Failure<FileHashResult>(ErrorCodes.INTERNAL_CANCELLED);
        }
        catch (FileNotFoundException)
        {
            return Result.Failure<FileHashResult>(ErrorCodes.IO_FILE_NOT_FOUND, new Dictionary<string, string> { ["path"] = filePath });
        }
        catch (UnauthorizedAccessException)
        {
            return Result.Failure<FileHashResult>(ErrorCodes.OS_PERM_DENIED, new Dictionary<string, string> { ["path"] = filePath });
        }
        catch (IOException ex)
        {
            var code = ex.HResult is unchecked((int)0x80070020) or unchecked((int)0x80070021)
                ? ErrorCodes.IO_FILE_LOCKED
                : ErrorCodes.INTERNAL_UNEXPECTED;
            return Result.Failure<FileHashResult>(code, new Dictionary<string, string> { ["path"] = filePath });
        }
        catch (Exception ex)
        {
            return Result.Failure<FileHashResult>(ErrorCodes.INTERNAL_UNEXPECTED, new Dictionary<string, string> { ["exceptionType"] = ex.GetType().Name });
        }
    }

    /// <summary>
    /// Verifies if a computed hash matches an expected hash string.
    /// </summary>
    public static ChecksumComparisonResult CompareHashes(string computedHash, string expectedHash)
    {
        if (string.IsNullOrWhiteSpace(computedHash))
            return new ChecksumComparisonResult(false, computedHash, expectedHash, "Computed hash is empty.");

        if (string.IsNullOrWhiteSpace(expectedHash))
            return new ChecksumComparisonResult(false, computedHash, expectedHash, "Expected hash is empty.");

        string normComputed = computedHash.Trim();
        string normExpected = expectedHash.Trim();

        bool isMatch = string.Equals(normComputed, normExpected, StringComparison.OrdinalIgnoreCase);

        return new ChecksumComparisonResult(
            isMatch,
            normComputed,
            normExpected,
            isMatch ? "Checksum matches perfectly!" : "Checksum mismatch. The digests do not match.");
    }

    /// <summary>
    /// Computes cryptographic digest for a UTF-8 text string synchronously without heap buffer churn.
    /// </summary>
    public static Result<FileHashResult> ComputeTextHash(string text, SupportedHashAlgorithm algorithm)
    {
        if (text is null)
            return Result.Failure<FileHashResult>(ErrorCodes.VALIDATION_EMPTY_INPUT);

        var sw = Stopwatch.StartNew();
        var hashAlgorithm = ToHashAlgorithmName(algorithm);

        try
        {
            byte[] utf8Bytes = System.Text.Encoding.UTF8.GetBytes(text);
            using var hasher = IncrementalHash.CreateHash(hashAlgorithm);
            hasher.AppendData(utf8Bytes);
            Span<byte> hashBytes = stackalloc byte[hasher.HashLengthInBytes];
            hasher.GetHashAndReset(hashBytes);
            string hex = Convert.ToHexStringLower(hashBytes);

            return Result.Success(new FileHashResult(hashAlgorithm.Name ?? "SHA256", hex, utf8Bytes.Length, sw.Elapsed));
        }
        catch (Exception ex)
        {
            return Result.Failure<FileHashResult>(ErrorCodes.INTERNAL_UNEXPECTED, new Dictionary<string, string> { ["exceptionType"] = ex.GetType().Name });
        }
    }
}

