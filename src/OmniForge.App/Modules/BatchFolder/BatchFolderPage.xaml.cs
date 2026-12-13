using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Navigation;

namespace OmniForge.App.Modules.BatchFolder;

/// <summary>
/// Code-behind for the Batch Folder Creator module page.
/// Complies with strict Zero Code-Behind MVVM architecture.
/// </summary>
public sealed partial class BatchFolderPage : Page
{
    public FolderCreatorViewModel ViewModel { get; } = App.GetService<FolderCreatorViewModel>();

    public BatchFolderPage()
    {
        DataContext = ViewModel;
        InitializeComponent();
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        base.OnNavigatedFrom(e);
        ViewModel.Dispose();
    }

    private void SavePresetAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        ViewModel.SavePresetCommand.Execute(null);
        args.Handled = true;
    }

    private void RefreshAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        ViewModel.RefreshPreviewCommand.Execute(null);
        args.Handled = true;
    }

    private void CancelAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        ViewModel.CancelCurrentOperationCommand.Execute(null);
        args.Handled = true;
    }

    private void QuickAddTextBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == Windows.System.VirtualKey.Enter)
        {
            ViewModel.QuickAddFolderCommand.Execute(null);
            e.Handled = true;
        }
    }
}

