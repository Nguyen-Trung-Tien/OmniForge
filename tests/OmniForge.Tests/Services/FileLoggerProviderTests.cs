using Microsoft.Extensions.Logging;
using OmniForge.Core.Common;
using OmniForge.Services.Logging;

namespace OmniForge.Tests.Services;

public sealed class FileLoggerProviderTests : IDisposable
{
    private readonly string _tempDir;

    public FileLoggerProviderTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"OmniForge_LogTests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public void Log_ShouldIncludeCorrelationIdRedactSecretsAndPruneOldLogs()
    {
        var expiredLogPath = Path.Combine(_tempDir, "omniforge-20200101.jsonl");
        File.WriteAllText(expiredLogPath, "{}\n");
        File.SetLastWriteTimeUtc(expiredLogPath, DateTime.UtcNow.AddDays(-30));

        var activeLogPath = Path.Combine(_tempDir, $"omniforge-{DateTime.UtcNow:yyyyMMdd}.jsonl");

        using (var provider = new FileLoggerProvider(activeLogPath, retentionDays: 14))
        {
            Assert.False(File.Exists(expiredLogPath));

            var logger = provider.CreateLogger("OmniForge.Tests");
            using (CorrelationContext.BeginScope("corr-test-123"))
            {
                logger.LogInformation("Auth Bearer secretToken123 at C:\\Users\\Alice\\Docs password=myPass");
            }
        }

        Assert.True(File.Exists(activeLogPath));
        var content = File.ReadAllText(activeLogPath);
        Assert.Contains("corr-test-123", content);
        Assert.DoesNotContain("secretToken123", content);
        Assert.DoesNotContain("myPass", content);
        Assert.DoesNotContain("Alice", content);
        Assert.Contains("[REDACTED]", content);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            try
            {
                Directory.Delete(_tempDir, recursive: true);
            }
            catch (IOException)
            {
            }
        }
    }
}
