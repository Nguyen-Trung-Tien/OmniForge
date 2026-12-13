using OmniForge.Core.Common;
using OmniForge.Services.Security;

namespace OmniForge.Tests.Services;

public sealed class DpapiSecretStoreTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _vaultPath;

    public DpapiSecretStoreTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "OmniForge_DpapiTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
        _vaultPath = Path.Combine(_tempDir, "secrets.dat");
    }

    [Fact]
    public async Task SetGetDeleteSecret_ShouldRoundTripAndNeverStorePlaintext()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        using var store = new DpapiSecretStore(vaultFilePath: _vaultPath);
        const string key = "GitHub.PersonalToken";
        const string secretValue = "ghp_SuperSecretPhase2TokenValue_1234567890";

        var setResult = await store.SetSecretAsync(key, secretValue);
        Assert.True(setResult.IsSuccess);
        Assert.True(File.Exists(_vaultPath));

        var rawVaultText = await File.ReadAllTextAsync(_vaultPath);
        Assert.DoesNotContain(secretValue, rawVaultText, StringComparison.Ordinal);

        var getResult = await store.GetSecretAsync(key);
        Assert.True(getResult.IsSuccess);
        Assert.Equal(secretValue, getResult.Value);

        var deleteResult = await store.DeleteSecretAsync(key);
        Assert.True(deleteResult.IsSuccess);

        var afterDelete = await store.GetSecretAsync(key);
        Assert.True(afterDelete.IsSuccess);
        Assert.Null(afterDelete.Value);
    }

    [Fact]
    public async Task SetSecretAsync_EmptyKey_ShouldReturnValidationEmptyInput()
    {
        using var store = new DpapiSecretStore(vaultFilePath: _vaultPath);
        var result = await store.SetSecretAsync("   ", "value");

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorCodes.VALIDATION_EMPTY_INPUT, result.Error.Code);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempDir))
            {
                Directory.Delete(_tempDir, recursive: true);
            }
        }
        catch
        {
            // Ignore temp cleanup
        }
    }
}
