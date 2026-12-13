namespace OmniForge.Core.Common;

/// <summary>
/// Ambient correlation identifier propagated across async execution flows for structured logging and audit trails.
/// </summary>
public static class CorrelationContext
{
    private static readonly AsyncLocal<string?> CurrentCorrelationId = new();

    /// <summary>
    /// Gets the current correlation ID, or generates a deterministic session fallback if none is active.
    /// </summary>
    public static string CurrentId => CurrentCorrelationId.Value ?? DefaultSessionId;

    private static readonly string DefaultSessionId = Guid.NewGuid().ToString("N")[..12];

    /// <summary>
    /// Begins a new correlation scope and returns an <see cref="IDisposable"/> that restores the previous ID on disposal.
    /// </summary>
    public static IDisposable BeginScope(string? correlationId = null)
    {
        var previous = CurrentCorrelationId.Value;
        CurrentCorrelationId.Value = string.IsNullOrWhiteSpace(correlationId)
            ? Guid.NewGuid().ToString("N")[..12]
            : correlationId;

        return new CorrelationScope(previous);
    }

    private sealed class CorrelationScope(string? previous) : IDisposable
    {
        public void Dispose()
        {
            CurrentCorrelationId.Value = previous;
        }
    }
}
