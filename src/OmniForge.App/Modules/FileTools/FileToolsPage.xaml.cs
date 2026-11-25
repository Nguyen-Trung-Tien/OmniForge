using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace OmniForge.App.Modules.FileTools;

public sealed partial class FileToolsPage : Page
{
    public FileToolsViewModel ViewModel { get; }

    public FileToolsPage()
    {
        ViewModel = App.GetService<FileToolsViewModel>();
        DataContext = ViewModel;
        InitializeComponent();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        try
        {
            await ViewModel.ConsumePendingHandoffAsync();
        }
        catch (Exception ex)
        {
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private void CopyFilePathButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: FileItemDisplayModel item })
        {
            ViewModel.CopyFilePathCommand.Execute(item);
        }
    }

    private void RevealFileButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: FileItemDisplayModel item })
        {
            ViewModel.RevealFileInExplorerCommand.Execute(item);
        }
    }

    private void SendChecksumButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: FileItemDisplayModel item })
        {
            ViewModel.SendFileToChecksumCommand.Execute(item);
        }
    }
}
