// Reference Win2D CanvasControl cleanup pattern in Page code-behind
private void OnPageUnloaded(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
{
    WheelCanvas.RemoveFromVisualTree();
    WheelCanvas = null;
}
