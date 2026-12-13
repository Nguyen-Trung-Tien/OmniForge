using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using OmniForge.Core.Common;
using OmniForge.Core.Contracts;
using OmniForge.Core.Models;

namespace OmniForge.Services.Lifecycle;

/// <summary>
/// Bounded-concurrency background task coordinator preventing UI thread blocking and handle leaks.
/// </summary>
public sealed class BackgroundTaskRunner : IBackgroundTaskRunner
{
    private readonly SemaphoreSlim _concurrencyGate;
    private readonly ConcurrentDictionary<string, JobEntry> _activeJobs = new(StringComparer.Ordinal);
    private readonly ILogger<BackgroundTaskRunner> _logger;
    private int _disposed;

    public BackgroundTaskRunner(int maxConcurrency = 0, ILogger<BackgroundTaskRunner>? logger = null)
    {
        int effectiveLimit = maxConcurrency > 0 ? maxConcurrency : Math.Max(2, Environment.ProcessorCount);
        _concurrencyGate = new SemaphoreSlim(effectiveLimit, effectiveLimit);
        _logger = logger ?? NullLogger<BackgroundTaskRunner>.Instance;
    }

    public bool HasActiveJobs => !_activeJobs.IsEmpty;

    public int ActiveJobCount => _activeJobs.Count;

    public event EventHandler<int>? ActiveJobCountChanged;

    public async Task<Result<T>> RunAsync<T>(
        string moduleId,
        Func<IProgress<TaskProgressReport>, CancellationToken, Task<Result<T>>> work,
        IProgress<TaskProgressReport>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) == 1, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(moduleId);
        ArgumentNullException.ThrowIfNull(work);

        var taskId = Guid.NewGuid().ToString("N")[..12];
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var entry = new JobEntry(linkedCts, tcs.Task);

        _activeJobs[taskId] = entry;
        ActiveJobCountChanged?.Invoke(this, _activeJobs.Count);
        var gateAcquired = false;

        try
        {
            await _concurrencyGate.WaitAsync(linkedCts.Token).ConfigureAwait(false);
            gateAcquired = true;

            var progressAdapter = new Progress<TaskProgressReport>(report =>
            {
                progress?.Report(report with { TaskId = taskId, ModuleId = moduleId });
            });

            return await Task.Run(() => work(progressAdapter, linkedCts.Token), linkedCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return Result.Failure<T>(ErrorCodes.INTERNAL_CANCELLED, new Dictionary<string, string> { ["taskId"] = taskId, ["moduleId"] = moduleId });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled exception in background task '{TaskId}' for module '{ModuleId}'.", taskId, moduleId);
            return Result.Failure<T>(ErrorCodes.INTERNAL_UNEXPECTED, new Dictionary<string, string> { ["taskId"] = taskId, ["exceptionType"] = ex.GetType().Name });
        }
        finally
        {
            _activeJobs.TryRemove(taskId, out _);
            ActiveJobCountChanged?.Invoke(this, _activeJobs.Count);
            if (gateAcquired)
            {
                _concurrencyGate.Release();
            }

            tcs.TrySetResult();
        }
    }

    public async Task CancelAllAsync(CancellationToken cancellationToken = default)
    {
        var snapshot = _activeJobs.ToArray();
        if (snapshot.Length == 0)
        {
            return;
        }

        foreach (var (_, entry) in snapshot)
        {
            try
            {
                await entry.Cts.CancelAsync().ConfigureAwait(false);
            }
            catch (ObjectDisposedException)
            {
                // Job already completed and disposed its CTS
            }
        }

        var waitAll = Task.WhenAll(snapshot.Select(kvp => kvp.Value.Completion));
        await waitAll.WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            foreach (var (_, entry) in _activeJobs)
            {
                try
                {
                    entry.Cts.Cancel();
                }
                catch (ObjectDisposedException)
                {
                    // Ignore already disposed CTS
                }
            }

            _concurrencyGate.Dispose();
        }
    }

    private sealed record JobEntry(CancellationTokenSource Cts, Task Completion);
}
