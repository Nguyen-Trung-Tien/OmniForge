using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace OmniForge.App.Controls.Dialogs;

public sealed partial class InputPromptDialogContent : UserControl
{
    public string InputText => InputTextBox.Text;

    public InputPromptDialogContent(string message, string? placeholder, string? initialValue)
    {
        InitializeComponent();

        MessageTextBlock.Text = message;
        MessageTextBlock.Visibility = string.IsNullOrWhiteSpace(message) ? Visibility.Collapsed : Visibility.Visible;
        InputTextBox.PlaceholderText = placeholder ?? string.Empty;
        InputTextBox.Text = initialValue ?? string.Empty;

        Loaded += (_, _) =>
        {
            InputTextBox.Focus(FocusState.Programmatic);
            InputTextBox.SelectAll();
        };
    }
}
