using OmniForge.Core.Common;

namespace OmniForge.Tests.Core;

public sealed class ErrorCodesTests
{
    [Fact]
    public void AllErrorCodes_ShouldMapOneToOneToResourceKeys_WithoutHardcodedUiText()
    {
        Assert.NotEmpty(ErrorCodes.All);

        foreach (var code in ErrorCodes.All)
        {
            var appError = AppError.FromCode(code);
            Assert.Equal(code, appError.Code);
            Assert.Equal($"Error_{code}", appError.ResourceKey);
            Assert.False(string.IsNullOrWhiteSpace(appError.CorrelationId));

            var result = Result.Failure<int>(code, new Dictionary<string, string> { ["item"] = "test" });
            Assert.True(result.IsFailure);
            Assert.Equal(code, result.Error.Code);
            Assert.Equal($"Error_{code}", result.Error.ResourceKey);
            Assert.Equal(result.Error.ResourceKey, result.Error.Message);
            Assert.Equal("test", result.Error.Details?["item"]);
        }
    }

    [Fact]
    public void CorrelationContext_BeginScope_ShouldPropagateToAppError()
    {
        using (CorrelationContext.BeginScope("corr-phase2-001"))
        {
            var failure = Result.Failure(ErrorCodes.DB_BUSY_TIMEOUT);
            Assert.Equal("corr-phase2-001", failure.Error.CorrelationId);
            Assert.True(failure.Error.IsTransient);
        }
    }
}
