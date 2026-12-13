using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Navigation;

namespace OmniForge.App.Modules.TextInspector;

public sealed partial class TextInspectorPage : Page
{
    public TextInspectorViewModel ViewModel { get; } = App.GetService<TextInspectorViewModel>();

    public TextInspectorPage()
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

    private void CancelAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        ViewModel.CancelCurrentOperationCommand.Execute(null);
        args.Handled = true;
    }
}
