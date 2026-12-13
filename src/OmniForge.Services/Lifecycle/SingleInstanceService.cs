using System.Diagnostics;
using System.Runtime.InteropServices;
using OmniForge.Core.Contracts;

namespace OmniForge.Services.Lifecycle;

/// <summary>
/// Named-Mutex single-instance coordinator synchronized with Inno Setup (<c>Global\OmniForge_SingleInstance_Mutex</c>).
/// </summary>
public sealed partial class SingleInstanceService : ISingleInstanceService
{
    public const string DefaultMutexName = @"Global\OmniForge_SingleInstance_Mutex";

    private const int SwRestore = 9;

    private readonly string _mutexName;
    private readonly string _processName;
    private Mutex? _mutex;
    private bool _ownsMutex;

    public bool IsPrimaryInstance => _ownsMutex;

    public SingleInstanceService()
        : this(DefaultMutexName, GetCurrentProcessName())
    {
    }

    public SingleInstanceService(string mutexName, string? processName = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(mutexName);
        _mutexName = mutexName;
        _processName = string.IsNullOrWhiteSpace(processName)
            ? GetCurrentProcessName()
            : processName;
    }

    private static string GetCurrentProcessName()
    {
        using var current = Process.GetCurrentProcess();
        return current.ProcessName;
    }

    public bool TryAcquire()
    {
        if (_ownsMutex && _mutex is not null)
        {
            return true;
        }

        Mutex? candidate = null;
        try
        {
            candidate = new Mutex(initiallyOwned: true, _mutexName, out bool createdNew);
            if (createdNew)
            {
                _mutex = candidate;
                _ownsMutex = true;
                return true;
            }

            // Another instance holds the mutex; check if it was abandoned or still active
            if (candidate.WaitOne(0, exitContext: false))
            {
                _mutex = candidate;
                _ownsMutex = true;
                return true;
            }

            candidate.Dispose();
            _ownsMutex = false;
            return false;
        }
        catch (AbandonedMutexException)
        {
            // Previous instance terminated abnormally; current process now owns the mutex
            _mutex = candidate;
            _ownsMutex = true;
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            candidate?.Dispose();
            _ownsMutex = false;
            return false;
        }
    }

    public bool ActivateExistingInstance()
    {
        var currentPid = Environment.ProcessId;
        var processes = Process.GetProcessesByName(_processName);
        try
        {
            foreach (var process in processes)
            {
                if (process.Id == currentPid)
                {
                    continue;
                }

                var handle = process.MainWindowHandle;
                if (handle != IntPtr.Zero)
                {
                    if (IsIconic(handle))
                    {
                        ShowWindow(handle, SwRestore);
                    }

                    SetForegroundWindow(handle);
                    return true;
                }
            }
        }
        finally
        {
            foreach (var process in processes)
            {
                process.Dispose();
            }
        }

        return false;
    }

    public void ReleaseMutexForUpdate()
    {
        if (_mutex is null)
        {
            _ownsMutex = false;
            return;
        }

        if (_ownsMutex)
        {
            try
            {
                _mutex.ReleaseMutex();
            }
            catch (ApplicationException)
            {
                // Ignore if mutex was not owned by the calling thread
            }
            _ownsMutex = false;
        }

        _mutex.Dispose();
        _mutex = null;
    }

    public void Dispose()
    {
        ReleaseMutexForUpdate();
    }

    [DllImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsIconic(IntPtr hWnd);
}
