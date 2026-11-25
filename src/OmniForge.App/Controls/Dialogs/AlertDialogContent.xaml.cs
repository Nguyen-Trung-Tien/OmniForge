using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using OmniForge.Core.Models;

namespace OmniForge.App.Controls.Dialogs;

public sealed partial class AlertDialogContent : UserControl
{
    public AlertDialogContent(string title, string message, DialogSeverity severity)
    {
        InitializeComponent();

        TitleTextBlock.Text = title;
        MessageTextBlock.Text = message;
        MessageBorder.Visibility = string.IsNullOrWhiteSpace(message) ? Visibility.Collapsed : Visibility.Visible;

        InfoIcon.Visibility = severity == DialogSeverity.Info ? Visibility.Visible : Visibility.Collapsed;
        SuccessIcon.Visibility = severity == DialogSeverity.Success ? Visibility.Visible : Visibility.Collapsed;
        WarningIcon.Visibility = severity == DialogSeverity.Warning ? Visibility.Visible : Visibility.Collapsed;
        ErrorIcon.Visibility = severity == DialogSeverity.Error ? Visibility.Visible : Visibility.Collapsed;
    }
}
