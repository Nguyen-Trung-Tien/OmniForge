using OmniForge.Core.Contracts;
using OmniForge.Core.Models;

namespace OmniForge.App.Controls.Shared;

/// <summary>
/// Typed confirmation dialog wrapper over <see cref="IDialogService"/> supporting standard
/// and high-risk <c>Danger</c> variants (delete, system overwrite, installer handoff).
/// </summary>
public sealed class ConfirmDialogService
{
    private readonly IDialogService _dialogService;

    public ConfirmDialogService(IDialogService dialogService)
    {
        _dialogService = dialogService ?? throw new ArgumentNullException(nameof(dialogService));
    }

    public Task<bool> ConfirmAsync(
        string title,
        string message,
        string? confirmText = null,
        string? cancelText = null,
        CancellationToken cancellationToken = default) =>
        _dialogService.ShowConfirmAsync(title, message, confirmText, cancelText, DialogSeverity.Warning, cancellationToken);

    public Task<bool> ConfirmDangerAsync(
        string title,
        string message,
        string? dangerConfirmText = null,
        string? cancelText = null,
        CancellationToken cancellationToken = default) =>
        _dialogService.ShowConfirmAsync(title, message, dangerConfirmText, cancelText, DialogSeverity.Error, cancellationToken);
}
