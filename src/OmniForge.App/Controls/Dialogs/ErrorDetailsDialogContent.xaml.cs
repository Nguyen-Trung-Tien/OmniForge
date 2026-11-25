using Microsoft.UI.Xaml.Controls;

namespace OmniForge.App.Controls.Dialogs;

public sealed partial class ErrorDetailsDialogContent : UserControl
{
    public ErrorDetailsDialogContent(string title, string summary, string technicalDetails)
    {
        InitializeComponent();

        ErrorInfoBar.Title = title;
        ErrorInfoBar.Message = summary;
        SummaryTextBlock.Text = summary;
        DetailsTextBox.Text = technicalDetails;
    }
}
