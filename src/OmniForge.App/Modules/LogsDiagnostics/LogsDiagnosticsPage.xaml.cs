using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Navigation;

namespace OmniForge.App.Modules.LogsDiagnostics;

public sealed partial class LogsDiagnosticsPage : Page
{
    public LogsDiagnosticsViewModel ViewModel { get; } = App.GetService<LogsDiagnosticsViewModel>();

    public LogsDiagnosticsPage()
    {
        DataContext = ViewModel;
        InitializeComponent();
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        base.OnNavigatedFrom(e);
        ViewModel.Dispose();
    }

    private void RefreshAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        ViewModel.LoadLogsCommand.Execute(null);
        args.Handled = true;
    }
}
