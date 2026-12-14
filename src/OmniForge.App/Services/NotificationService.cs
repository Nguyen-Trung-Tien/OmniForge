using System.Collections.Concurrent;
using OmniForge.Core.Contracts;
using OmniForge.Core.Models;

namespace OmniForge.App.Services;

/// <summary>
/// Thread-safe, UI-dispatcher-marshaled implementation of <see cref="INotificationService"/>
/// with action button support and duplicate toast suppression.
/// </summary>
public sealed class NotificationService : INotificationService
{
    private static readonly TimeSpan DuplicateWindow = TimeSpan.FromMilliseconds(1500);
    private readonly IDispatcherService _dispatcherService;
    private readonly ConcurrentDictionary<string, DateTimeOffset> _recentToasts = new(StringComparer.Ordinal);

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
        int durationMs = 4000,
        string? actionLabel = null,
        Action? actionCallback = null,
        string? actionUrl = null,
        string? deduplicationKey = null)
    {
        if (string.IsNullOrWhiteSpace(message)) return;

        var effectiveKey = !string.IsNullOrWhiteSpace(deduplicationKey)
            ? deduplicationKey
            : $"{title ?? string.Empty}\0{message}\0{severity}";

        var now = DateTimeOffset.UtcNow;
        if (_recentToasts.TryGetValue(effectiveKey, out var lastShown) && now - lastShown < DuplicateWindow)
        {
            return;
        }
        _recentToasts[effectiveKey] = now;

        var item = new ToastNotificationItem(
            Guid.NewGuid(),
            title ?? string.Empty,
            message,
            severity,
            Math.Clamp(durationMs, 1500, 15000),
            actionLabel,
            actionCallback,
            actionUrl,
            string.IsNullOrWhiteSpace(deduplicationKey) ? null : deduplicationKey);

        _dispatcherService.TryEnqueue(() => ToastRequested?.Invoke(this, item));
    }

    public void DismissAll()
    {
        _recentToasts.Clear();
        _dispatcherService.TryEnqueue(() => DismissAllRequested?.Invoke(this, EventArgs.Empty));
    }
}
