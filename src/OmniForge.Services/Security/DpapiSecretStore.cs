using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using OmniForge.Core.Common;
using OmniForge.Core.Contracts;

namespace OmniForge.Services.Security;

/// <summary>
/// Windows DPAPI-backed <see cref="ISecretStore"/> using <see cref="ProtectedData"/>
/// with <see cref="DataProtectionScope.CurrentUser"/>. Persists only encrypted Base64 blobs.
/// </summary>
public sealed class DpapiSecretStore : ISecretStore, IDisposable
{
    private static readonly byte[] ApplicationEntropy = "OmniForge.DPAPI.Vault.v1"u8.ToArray();
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private readonly string _vaultFilePath;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly ILogger<DpapiSecretStore> _logger;

    public DpapiSecretStore(ILogger<DpapiSecretStore>? logger = null, string? vaultFilePath = null)
    {
        _logger = logger ?? NullLogger<DpapiSecretStore>.Instance;
        _vaultFilePath = string.IsNullOrWhiteSpace(vaultFilePath)
            ? GetDefaultVaultPath()
            : vaultFilePath;
    }

    public static string GetDefaultVaultPath() =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "OmniForge",
            "Secrets",
            "secrets.dat");

    public async Task<Result> SetSecretAsync(string key, string value, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(key) || value is null)
        {
            return Result.Failure(ErrorCodes.VALIDATION_EMPTY_INPUT);
        }

        if (!OperatingSystem.IsWindows())
        {
            return Result.Failure(ErrorCodes.CRYPTO_DPAPI_FAILED);
        }

        await _lock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var plainBytes = Encoding.UTF8.GetBytes(value);
            var protectedBytes = ProtectedData.Protect(plainBytes, ApplicationEntropy, DataProtectionScope.CurrentUser);
            var encodedBlob = Convert.ToBase64String(protectedBytes);

            var map = await LoadMapUnsafeAsync(cancellationToken).ConfigureAwait(false);
            map[key] = encodedBlob;
            await SaveMapUnsafeAsync(map, cancellationToken).ConfigureAwait(false);

            return Result.Success();
        }
        catch (OperationCanceledException)
        {
            return Result.Failure(ErrorCodes.INTERNAL_CANCELLED);
        }
        catch (CryptographicException ex)
        {
            _logger.LogError(ex, "DPAPI Protect failed for key '{SecretKey}'.", key);
            return Result.Failure(ErrorCodes.CRYPTO_DPAPI_FAILED);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogError(ex, "Failed to persist DPAPI secret vault.");
            return Result.Failure(ex is UnauthorizedAccessException ? ErrorCodes.OS_PERM_DENIED : ErrorCodes.INTERNAL_UNEXPECTED);
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task<Result<string?>> GetSecretAsync(string key, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return Result.Failure<string?>(ErrorCodes.VALIDATION_EMPTY_INPUT);
        }

        if (!OperatingSystem.IsWindows())
        {
            return Result.Failure<string?>(ErrorCodes.CRYPTO_DPAPI_FAILED);
        }

        await _lock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var map = await LoadMapUnsafeAsync(cancellationToken).ConfigureAwait(false);
            if (!map.TryGetValue(key, out var encodedBlob) || string.IsNullOrWhiteSpace(encodedBlob))
            {
                return Result.SuccessNullable<string?>(null);
            }

            var protectedBytes = Convert.FromBase64String(encodedBlob);
            var plainBytes = ProtectedData.Unprotect(protectedBytes, ApplicationEntropy, DataProtectionScope.CurrentUser);
            return Result.Success<string?>(Encoding.UTF8.GetString(plainBytes));
        }
        catch (OperationCanceledException)
        {
            return Result.Failure<string?>(ErrorCodes.INTERNAL_CANCELLED);
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException)
        {
            _logger.LogError(ex, "DPAPI Unprotect failed for key '{SecretKey}'.", key);
            return Result.Failure<string?>(ErrorCodes.CRYPTO_DPAPI_FAILED);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogError(ex, "Failed to read DPAPI secret vault.");
            return Result.Failure<string?>(ex is UnauthorizedAccessException ? ErrorCodes.OS_PERM_DENIED : ErrorCodes.INTERNAL_UNEXPECTED);
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task<Result> DeleteSecretAsync(string key, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return Result.Failure(ErrorCodes.VALIDATION_EMPTY_INPUT);
        }

        await _lock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var map = await LoadMapUnsafeAsync(cancellationToken).ConfigureAwait(false);
            if (map.Remove(key))
            {
                await SaveMapUnsafeAsync(map, cancellationToken).ConfigureAwait(false);
            }

            return Result.Success();
        }
        catch (OperationCanceledException)
        {
            return Result.Failure(ErrorCodes.INTERNAL_CANCELLED);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogError(ex, "Failed to update DPAPI secret vault on delete.");
            return Result.Failure(ex is UnauthorizedAccessException ? ErrorCodes.OS_PERM_DENIED : ErrorCodes.INTERNAL_UNEXPECTED);
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task<Dictionary<string, string>> LoadMapUnsafeAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(_vaultFilePath))
        {
            return new Dictionary<string, string>(StringComparer.Ordinal);
        }

        await using var stream = new FileStream(_vaultFilePath, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, useAsync: true);
        var loaded = await JsonSerializer.DeserializeAsync<Dictionary<string, string>>(stream, JsonOptions, cancellationToken).ConfigureAwait(false);
        return loaded is null
            ? new Dictionary<string, string>(StringComparer.Ordinal)
            : new Dictionary<string, string>(loaded, StringComparer.Ordinal);
    }

    private async Task SaveMapUnsafeAsync(Dictionary<string, string> map, CancellationToken cancellationToken)
    {
        var directory = Path.GetDirectoryName(_vaultFilePath);
        if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var tempPath = _vaultFilePath + ".tmp";
        await using (var stream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, 4096, useAsync: true))
        {
            await JsonSerializer.SerializeAsync(stream, map, JsonOptions, cancellationToken).ConfigureAwait(false);
            await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
        }

        File.Move(tempPath, _vaultFilePath, overwrite: true);
    }

    public void Dispose()
    {
        _lock.Dispose();
    }
}
