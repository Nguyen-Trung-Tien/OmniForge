using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Windows.ApplicationModel.DataTransfer;

namespace OmniForge.App.Modules.BatchRename;

/// <summary>
/// WinUI 3 Page for the Batch Rename tool module.
/// Pure code-behind with zero business logic adhering strictly to the AGENTS.md protocol.
/// </summary>
public sealed partial class BatchRenamePage : Page
{
    public BatchRenameViewModel ViewModel { get; } = App.GetService<BatchRenameViewModel>();

    public BatchRenamePage()
    {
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

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        base.OnNavigatedFrom(e);
        ViewModel.Dispose();
    }

    private void SavePresetAccelerator_Invoked(Microsoft.UI.Xaml.Input.KeyboardAccelerator sender, Microsoft.UI.Xaml.Input.KeyboardAcceleratorInvokedEventArgs args)
    {
        ViewModel.SavePresetCommand.Execute(null);
        args.Handled = true;
    }

    private void RefreshAccelerator_Invoked(Microsoft.UI.Xaml.Input.KeyboardAccelerator sender, Microsoft.UI.Xaml.Input.KeyboardAcceleratorInvokedEventArgs args)
    {
        ViewModel.TriggerDebouncePreview();
        args.Handled = true;
    }

    private void CancelAccelerator_Invoked(Microsoft.UI.Xaml.Input.KeyboardAccelerator sender, Microsoft.UI.Xaml.Input.KeyboardAcceleratorInvokedEventArgs args)
    {
        ViewModel.CancelCurrentOperationCommand.Execute(null);
        args.Handled = true;
    }

    private void OnDragOver(object sender, DragEventArgs e)
    {
        e.AcceptedOperation = DataPackageOperation.Copy;
    }

    private async void OnDrop(object sender, DragEventArgs e)
    {
        try
        {
            if (e.DataView.Contains(StandardDataFormats.StorageItems))
            {
                var items = await e.DataView.GetStorageItemsAsync();
                var paths = items.Select(i => i.Path).ToList();
                await ViewModel.ImportPathsAsync(paths);
            }
        }
        catch (Exception ex)
        {
            ViewModel.ErrorMessage = $"Error importing dropped items: {ex.Message}";
        }
    }

    private void RemoveFileButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuFlyoutItem { Tag: OmniForge.Modules.BatchOps.RenamePreviewItem item })
        {
            ViewModel.RemoveFileCommand.Execute(item);
        }
    }

    private void CopyPathMenuItem_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuFlyoutItem { Tag: OmniForge.Modules.BatchOps.RenamePreviewItem item })
        {
            ViewModel.CopyFilePathCommand.Execute(item);
        }
    }

    private void OpenExplorerMenuItem_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuFlyoutItem { Tag: OmniForge.Modules.BatchOps.RenamePreviewItem item })
        {
            ViewModel.OpenFileLocationCommand.Execute(item);
        }
    }
}

