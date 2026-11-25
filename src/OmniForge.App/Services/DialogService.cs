using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using OmniForge.App.Controls.Dialogs;
using OmniForge.Core.Common;
using OmniForge.Core.Contracts;
using OmniForge.Core.Models;

namespace OmniForge.App.Services;

/// <summary>
/// Centralized, theme-synchronized, concurrency-safe implementation of <see cref="IDialogService"/>.
/// Guarantees only one ContentDialog is active at a time and automatically inherits the host window's XamlRoot and RequestedTheme.
/// </summary>
public sealed class DialogService : IDialogService, IDisposable
{
    private readonly ILocalizationService _localizationService;
    private readonly IClipboardService _clipboardService;
    private readonly SemaphoreSlim _dialogGate = new(1, 1);
    private FrameworkElement? _hostRoot;

    public void Dispose()
    {
        _dialogGate.Dispose();
    }

    public DialogService(
        ILocalizationService localizationService,
        IClipboardService clipboardService)
    {
        _localizationService = localizationService ?? throw new ArgumentNullException(nameof(localizationService));
        _clipboardService = clipboardService ?? throw new ArgumentNullException(nameof(clipboardService));
    }

    /// <summary>
    /// Attaches the root FrameworkElement of the main Window so all dialogs resolve XamlRoot and RequestedTheme accurately.
    /// </summary>
    public void Initialize(FrameworkElement hostRoot)
    {
        _hostRoot = hostRoot ?? throw new ArgumentNullException(nameof(hostRoot));
    }

    private (XamlRoot? XamlRoot, ElementTheme Theme) ResolveHostContext()
    {
        if (_hostRoot is null)
        {
            return (null, ElementTheme.Default);
        }

        var theme = _hostRoot.RequestedTheme != ElementTheme.Default
            ? _hostRoot.RequestedTheme
            : _hostRoot.ActualTheme;

        return (_hostRoot.XamlRoot, theme);
    }

    public async Task ShowAlertAsync(
        string title,
        string message,
        DialogSeverity severity = DialogSeverity.Info,
        string? closeButtonText = null,
        CancellationToken cancellationToken = default)
    {
        var (xamlRoot, theme) = ResolveHostContext();
        if (xamlRoot is null) return;

        await _dialogGate.WaitAsync(cancellationToken).ConfigureAwait(true);
        try
        {
            var dialog = new ContentDialog
            {
                XamlRoot = xamlRoot,
                RequestedTheme = theme,
                Content = new AlertDialogContent(title, message, severity),
                CloseButtonText = closeButtonText ?? _localizationService.GetString(LocalizationKeys.Common_Close),
                DefaultButton = ContentDialogButton.Close
            };

            await dialog.ShowAsync().AsTask(cancellationToken).ConfigureAwait(true);
        }
        finally
        {
            _dialogGate.Release();
        }
    }

    public async Task<bool> ShowConfirmAsync(
        string title,
        string message,
        string? confirmText = null,
        string? cancelText = null,
        DialogSeverity severity = DialogSeverity.Warning,
        CancellationToken cancellationToken = default)
    {
        var (xamlRoot, theme) = ResolveHostContext();
        if (xamlRoot is null) return false;

        await _dialogGate.WaitAsync(cancellationToken).ConfigureAwait(true);
        try
        {
            var dialog = new ContentDialog
            {
                XamlRoot = xamlRoot,
                RequestedTheme = theme,
                Content = new AlertDialogContent(title, message, severity),
                PrimaryButtonText = confirmText ?? _localizationService.GetString(LocalizationKeys.Common_Confirm),
                CloseButtonText = cancelText ?? _localizationService.GetString(LocalizationKeys.Common_Cancel),
                DefaultButton = ContentDialogButton.Primary
            };

            var result = await dialog.ShowAsync().AsTask(cancellationToken).ConfigureAwait(true);
            return result == ContentDialogResult.Primary;
        }
        finally
        {
            _dialogGate.Release();
        }
    }

    public async Task<string?> ShowInputPromptAsync(
        string title,
        string message,
        string? placeholder = null,
        string? initialValue = null,
        string? confirmText = null,
        string? cancelText = null,
        CancellationToken cancellationToken = default)
    {
        var (xamlRoot, theme) = ResolveHostContext();
        if (xamlRoot is null) return null;

        await _dialogGate.WaitAsync(cancellationToken).ConfigureAwait(true);
        try
        {
            var content = new InputPromptDialogContent(message, placeholder, initialValue);
            var dialog = new ContentDialog
            {
                XamlRoot = xamlRoot,
                RequestedTheme = theme,
                Title = title,
                Content = content,
                PrimaryButtonText = confirmText ?? _localizationService.GetString(LocalizationKeys.Common_Confirm),
                CloseButtonText = cancelText ?? _localizationService.GetString(LocalizationKeys.Common_Cancel),
                DefaultButton = ContentDialogButton.Primary
            };

            var result = await dialog.ShowAsync().AsTask(cancellationToken).ConfigureAwait(true);
            return result == ContentDialogResult.Primary ? content.InputText : null;
        }
        finally
        {
            _dialogGate.Release();
        }
    }

    public async Task ShowErrorDetailsAsync(
        string title,
        string summary,
        string technicalDetails,
        CancellationToken cancellationToken = default)
    {
        var (xamlRoot, theme) = ResolveHostContext();
        if (xamlRoot is null) return;

        await _dialogGate.WaitAsync(cancellationToken).ConfigureAwait(true);
        try
        {
            var dialog = new ContentDialog
            {
                XamlRoot = xamlRoot,
                RequestedTheme = theme,
                Title = title,
                Content = new ErrorDetailsDialogContent(title, summary, technicalDetails),
                PrimaryButtonText = _localizationService.GetString(LocalizationKeys.Common_Copy),
                CloseButtonText = _localizationService.GetString(LocalizationKeys.Common_Dismiss),
                DefaultButton = ContentDialogButton.Primary
            };

            var result = await dialog.ShowAsync().AsTask(cancellationToken).ConfigureAwait(true);
            if (result == ContentDialogResult.Primary)
            {
                _clipboardService.CopyText(technicalDetails);
            }
        }
        finally
        {
            _dialogGate.Release();
        }
    }

    public async Task<bool> ShowCustomModalAsync(
        string title,
        object content,
        string? primaryButtonText = null,
        string? closeButtonText = null,
        CancellationToken cancellationToken = default)
    {
        var (xamlRoot, theme) = ResolveHostContext();
        if (xamlRoot is null) return false;

        await _dialogGate.WaitAsync(cancellationToken).ConfigureAwait(true);
        try
        {
            var dialog = new ContentDialog
            {
                XamlRoot = xamlRoot,
                RequestedTheme = theme,
                Title = string.IsNullOrWhiteSpace(title) ? null : title,
                Content = content,
                CloseButtonText = closeButtonText ?? _localizationService.GetString(LocalizationKeys.Common_Close),
                DefaultButton = string.IsNullOrWhiteSpace(primaryButtonText) ? ContentDialogButton.Close : ContentDialogButton.Primary
            };

            if (!string.IsNullOrWhiteSpace(primaryButtonText))
            {
                dialog.PrimaryButtonText = primaryButtonText;
            }

            bool? programmaticResult = null;
            EventHandler<bool>? onCloseRequested = null;
            if (content is IClosableDialogContent closable)
            {
                onCloseRequested = (_, confirmed) =>
                {
                    programmaticResult = confirmed;
                    dialog.Hide();
                };
                closable.CloseRequested += onCloseRequested;
            }

            try
            {
                var result = await dialog.ShowAsync().AsTask(cancellationToken).ConfigureAwait(true);
                return programmaticResult ?? (result == ContentDialogResult.Primary);
            }
            finally
            {
                if (content is IClosableDialogContent closableCleanup && onCloseRequested is not null)
                {
                    closableCleanup.CloseRequested -= onCloseRequested;
                }
            }
        }
        finally
        {
            _dialogGate.Release();
        }
    }
}
