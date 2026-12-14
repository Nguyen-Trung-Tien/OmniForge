namespace OmniForge.Core.Models;

/// <summary>
/// Semantic severity level for alerts, confirmation modals, and toast notifications.
/// </summary>
public enum DialogSeverity
{
    Info,
    Success,
    Warning,
    Error
}

/// <summary>
/// Represents a transient, non-blocking toast notification item.
/// </summary>
public sealed record ToastNotificationItem(
    Guid Id,
    string Title,
    string Message,
    DialogSeverity Severity,
    int DurationMs,
    string? ActionLabel = null,
    Action? ActionCallback = null,
    string? ActionUrl = null,
    string? DeduplicationKey = null);

/// <summary>
/// Localized theme selection option for Settings and Command Palette.
/// </summary>
public sealed record ThemeOptionItem(string Key, string DisplayName)
{
    public override string ToString() => DisplayName;
}
