using OmniForge.Core.Contracts;
using OmniForge.Core.Models;

namespace OmniForge.App.Services;

/// <summary>
/// Thread-safe, UI-dispatcher-marshaled implementation of <see cref="INotificationService"/>.
/// </summary>
public sealed class NotificationService : INotificationService
{
    private readonly IDispatcherService _dispatcherService;

    public event EventHandler<ToastNotificationItem>? ToastRequested;
    public event EventHandler? DismissAllRequested;

    public NotificationService(IDispatcherService dispatcherService)
    {
        _dispatcherService = dispatcherService ?? throw new ArgumentNullException(nameof(dispatcherService));
    }

    public void ShowToast(
        string message,
        string? title = null,
        DialogSeverity severity = DialogSeverity.Info,
        int durationMs = 4000)
    {
        if (string.IsNullOrWhiteSpace(message)) return;

        var item = new ToastNotificationItem(
            Guid.NewGuid(),
            title ?? string.Empty,
            message,
            severity,
            Math.Clamp(durationMs, 1500, 15000));

        _dispatcherService.TryEnqueue(() => ToastRequested?.Invoke(this, item));
    }

    public void DismissAll()
    {
        _dispatcherService.TryEnqueue(() => DismissAllRequested?.Invoke(this, EventArgs.Empty));
    }
}
