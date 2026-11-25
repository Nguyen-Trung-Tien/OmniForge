namespace OmniForge.App.Controls.Dialogs;

/// <summary>
/// Implemented by custom modal UserControls that can programmatically request their host ContentDialog to close.
/// </summary>
public interface IClosableDialogContent
{
    event EventHandler<bool>? CloseRequested;
}
