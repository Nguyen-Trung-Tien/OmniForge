using OmniForge.Core.Common;
using OmniForge.Core.Models;

namespace OmniForge.Core.Contracts;

/// <summary>
/// Manages bounded-concurrency background execution with real-time progress reporting,
/// deterministic <see cref="CancellationTokenSource"/> lifecycle, and clean shutdown for app exit / auto-update.
/// </summary>
public interface IBackgroundTaskRunner : IDisposable
{
    bool HasActiveJobs { get; }

    int ActiveJobCount { get; }

    event EventHandler<int>? ActiveJobCountChanged;

    Task<Result<T>> RunAsync<T>(
        string moduleId,
        Func<IProgress<TaskProgressReport>, CancellationToken, Task<Result<T>>> work,
        IProgress<TaskProgressReport>? progress = null,
        CancellationToken cancellationToken = default);

    Task CancelAllAsync(CancellationToken cancellationToken = default);
}
