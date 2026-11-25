using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Xaml.Controls;
using OmniForge.Core.Models;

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
    public IRelayCommand DismissCommand { get; }

    public ToastItemViewModel(ToastNotificationItem item, Action<Guid> onDismiss)
    {
        Id = item.Id;
        Title = item.Title;
        Message = item.Message;
        Severity = item.Severity switch
        {
            DialogSeverity.Success => InfoBarSeverity.Success,
            DialogSeverity.Warning => InfoBarSeverity.Warning,
            DialogSeverity.Error => InfoBarSeverity.Error,
            _ => InfoBarSeverity.Informational
        };
        DismissCommand = new RelayCommand(() => onDismiss(Id));
    }
}
