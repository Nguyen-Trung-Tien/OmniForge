using OmniForge.Core.Models;

namespace OmniForge.Core.Contracts;

/// <summary>
/// Centralized, theme-synchronized modal and alert service for OmniForge.
/// Replaces ad-hoc ContentDialogs and inline page overlays across all modules.
/// </summary>
public interface IDialogService
{
    /// <summary>
    /// Shows a single-button informational or error alert modal.
    /// </summary>
    Task ShowAlertAsync(
        string title,
        string message,
        DialogSeverity severity = DialogSeverity.Info,
        string? closeButtonText = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Shows a two-button confirmation modal and returns true if confirmed.
    /// </summary>
    Task<bool> ShowConfirmAsync(
        string title,
        string message,
        string? confirmText = null,
        string? cancelText = null,
        DialogSeverity severity = DialogSeverity.Warning,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Shows an input prompt modal and returns the entered text, or null if cancelled.
    /// </summary>
    Task<string?> ShowInputPromptAsync(
        string title,
        string message,
        string? placeholder = null,
        string? initialValue = null,
        string? confirmText = null,
        string? cancelText = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Shows a fault-isolated technical error details modal with Copy-to-Clipboard support.
    /// </summary>
    Task ShowErrorDetailsAsync(
        string title,
        string summary,
        string technicalDetails,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Shows a custom modal content object (e.g., UserControl or ViewModel) inside a theme-synced ContentDialog.
    /// </summary>
    Task<bool> ShowCustomModalAsync(
        string title,
        object content,
        string? primaryButtonText = null,
        string? closeButtonText = null,
        CancellationToken cancellationToken = default);
}
