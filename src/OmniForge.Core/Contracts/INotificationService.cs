using OmniForge.Core.Models;

namespace OmniForge.Core.Contracts;

/// <summary>
/// Application-wide non-blocking toast notification service.
/// </summary>
public interface INotificationService
{
    /// <summary>
    /// Raised when a new toast notification should be presented by the shell host.
    /// </summary>
    event EventHandler<ToastNotificationItem>? ToastRequested;

    /// <summary>
    /// Raised when all active toasts should be dismissed.
    /// </summary>
    event EventHandler? DismissAllRequested;

    /// <summary>
    /// Enqueues a non-blocking toast notification with optional action button and deduplication key.
    /// </summary>
    void ShowToast(
        string message,
        string? title = null,
        DialogSeverity severity = DialogSeverity.Info,
        int durationMs = 4000,
        string? actionLabel = null,
        Action? actionCallback = null,
        string? actionUrl = null,
        string? deduplicationKey = null);

    /// <summary>
    /// Dismisses all currently visible toast notifications.
    /// </summary>
    void DismissAll();
}
