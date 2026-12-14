using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using OmniForge.Core.Models;
using Windows.System;

namespace OmniForge.App.ViewModels;

/// <summary>
/// Presentation wrapper for a non-blocking toast notification displayed in the MainWindow overlay host.
/// </summary>
public sealed partial class ToastItemViewModel : ObservableObject
{
    public Guid Id { get; }
    public string Title { get; }
    public string Message { get; }
    public InfoBarSeverity Severity { get; }
    public string ActionLabel { get; }
    public bool HasAction { get; }
    public Visibility ActionVisibility { get; }
    public string? DeduplicationKey { get; }
    public IRelayCommand DismissCommand { get; }
    public IRelayCommand ActionCommand { get; }

    public ToastItemViewModel(ToastNotificationItem item, Action<Guid> onDismiss)
    {
        Id = item.Id;
        Title = item.Title;
        Message = item.Message;
        DeduplicationKey = item.DeduplicationKey;
        Severity = item.Severity switch
        {
            DialogSeverity.Success => InfoBarSeverity.Success,
            DialogSeverity.Warning => InfoBarSeverity.Warning,
            DialogSeverity.Error => InfoBarSeverity.Error,
            _ => InfoBarSeverity.Informational
        };

        ActionLabel = item.ActionLabel ?? string.Empty;
        HasAction = !string.IsNullOrWhiteSpace(ActionLabel)
            && (item.ActionCallback is not null || !string.IsNullOrWhiteSpace(item.ActionUrl));
        ActionVisibility = HasAction ? Visibility.Visible : Visibility.Collapsed;

        DismissCommand = new RelayCommand(() => onDismiss(Id));
        ActionCommand = new RelayCommand(() =>
        {
            try
            {
                if (item.ActionCallback is not null)
                {
                    item.ActionCallback.Invoke();
                }
                else if (!string.IsNullOrWhiteSpace(item.ActionUrl)
                    && Uri.TryCreate(item.ActionUrl, UriKind.Absolute, out var uri)
                    && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp))
                {
                    _ = Launcher.LaunchUriAsync(uri);
                }
            }
            finally
            {
                onDismiss(Id);
            }
        });
    }
}
