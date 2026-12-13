using OmniForge.Core.Common;

namespace OmniForge.Core.Contracts;

/// <summary>
/// Port for persisting and retrieving sensitive secrets using OS-native encryption (Windows DPAPI).
/// Secrets must never be stored in plaintext in JSON, SQLite, or logs.
/// </summary>
public interface ISecretStore
{
    Task<Result> SetSecretAsync(string key, string value, CancellationToken cancellationToken = default);

    Task<Result<string?>> GetSecretAsync(string key, CancellationToken cancellationToken = default);

    Task<Result> DeleteSecretAsync(string key, CancellationToken cancellationToken = default);
}
