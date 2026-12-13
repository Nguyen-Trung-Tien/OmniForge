using OmniForge.Services.Lifecycle;

namespace OmniForge.Tests.Services;

public sealed class SingleInstanceServiceTests
{
    [Fact]
    public void TryAcquire_SecondInstanceOnDifferentThread_ShouldFailUntilReleased()
    {
        var mutexName = $"Local\\OmniForge_Test_{Guid.NewGuid():N}";

        using var primary = new SingleInstanceService(mutexName);
        Assert.True(primary.TryAcquire());
        Assert.True(primary.IsPrimaryInstance);

        // Mutex ownership is thread-affine in Windows; use a dedicated OS thread
        bool secondaryAcquired = RunOnDedicatedThread(() =>
        {
            using var secondary = new SingleInstanceService(mutexName);
            return secondary.TryAcquire();
        });
        Assert.False(secondaryAcquired);

        primary.ReleaseMutexForUpdate();
        Assert.False(primary.IsPrimaryInstance);

        bool reacquiredAfterRelease = RunOnDedicatedThread(() =>
        {
            using var updaterChild = new SingleInstanceService(mutexName);
            var acquired = updaterChild.TryAcquire();
            updaterChild.ReleaseMutexForUpdate();
            return acquired;
        });
        Assert.True(reacquiredAfterRelease);
    }

    private static T RunOnDedicatedThread<T>(Func<T> func)
    {
        T result = default!;
        Exception? captured = null;
        var thread = new Thread(() =>
        {
            try
            {
                result = func();
            }
            catch (Exception ex)
            {
                captured = ex;
            }
        })
        {
            IsBackground = true
        };
        thread.Start();
        thread.Join();

        if (captured is not null)
        {
            throw captured;
        }
        return result;
    }
}
