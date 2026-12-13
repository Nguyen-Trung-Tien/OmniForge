using OmniForge.Core.Common;
using OmniForge.Core.Models;
using OmniForge.Services.Lifecycle;

namespace OmniForge.Tests.Services;

public sealed class BackgroundTaskRunnerTests
{
    [Fact]
    public async Task RunAsync_CancelledMidFlight_ShouldReturnCancelledAndReleaseResources()
    {
        using var runner = new BackgroundTaskRunner(maxConcurrency: 2);
        using var cts = new CancellationTokenSource();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var streamDisposed = false;

        var task = runner.RunAsync<int>(
            "Checksum",
            async (progress, ct) =>
            {
                await using var ms = new MemoryStream([1, 2, 3]);
                try
                {
                    progress.Report(new TaskProgressReport(string.Empty, "Checksum", 10, 1, 10));
                    started.SetResult();
                    await Task.Delay(TimeSpan.FromSeconds(10), ct);
                    return Result.Success(1);
                }
                finally
                {
                    streamDisposed = true;
                }
            },
            cancellationToken: cts.Token);

        await started.Task;
        Assert.True(runner.HasActiveJobs);
        Assert.Equal(1, runner.ActiveJobCount);

        await cts.CancelAsync();
        var result = await task;

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorCodes.INTERNAL_CANCELLED, result.Error.Code);
        Assert.True(streamDisposed);
        Assert.False(runner.HasActiveJobs);
        Assert.Equal(0, runner.ActiveJobCount);
    }

    [Fact]
    public async Task CancelAllAsync_ShouldStopAllActiveWorkersCleanly()
    {
        using var runner = new BackgroundTaskRunner(maxConcurrency: 2);
        var started1 = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var started2 = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var t1 = runner.RunAsync<int>("BatchRename", async (_, ct) =>
        {
            started1.SetResult();
            await Task.Delay(TimeSpan.FromSeconds(10), ct);
            return Result.Success(1);
        });

        var t2 = runner.RunAsync<int>("DiskAnalyzer", async (_, ct) =>
        {
            started2.SetResult();
            await Task.Delay(TimeSpan.FromSeconds(10), ct);
            return Result.Success(2);
        });

        await Task.WhenAll(started1.Task, started2.Task);
        Assert.True(runner.HasActiveJobs);
        Assert.Equal(2, runner.ActiveJobCount);

        await runner.CancelAllAsync();
        var results = await Task.WhenAll(t1, t2);

        Assert.All(results, r =>
        {
            Assert.True(r.IsFailure);
            Assert.Equal(ErrorCodes.INTERNAL_CANCELLED, r.Error.Code);
        });
        Assert.False(runner.HasActiveJobs);
    }
}
