using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using OmniForge.Core.Contracts;
using OmniForge.Services.Lifecycle;

namespace OmniForge.App;

/// <summary>
/// Custom WinUI 3 entrypoint that enforces single-instance mutex acquisition
/// before initializing the XAML runtime.
/// </summary>
public static class Program
{
    internal static ISingleInstanceService? ActiveSingleInstance { get; private set; }

    [STAThread]
    public static int Main(string[] args)
    {
        using var singleInstance = new SingleInstanceService();
        if (!singleInstance.TryAcquire())
        {
            singleInstance.ActivateExistingInstance();
            return 0;
        }

        ActiveSingleInstance = singleInstance;

        WinRT.ComWrappersSupport.InitializeComWrappers();
        Application.Start(_ =>
        {
            var context = new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread());
            SynchronizationContext.SetSynchronizationContext(context);
            var app = new App();
            GC.KeepAlive(app);
        });

        ActiveSingleInstance = null;
        return 0;
    }
}
