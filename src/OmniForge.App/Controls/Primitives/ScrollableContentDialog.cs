using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace OmniForge.App.Controls.Primitives;

/// <summary>
/// ContentDialog subclass that wraps tall dialog bodies in a single vertical ScrollViewer
/// with horizontal scrolling disabled to enforce the Anti-Double-Scroll contract.
/// </summary>
public class ScrollableContentDialog : ContentDialog
{
    public ScrollableContentDialog(object body, double maxBodyHeight = 520)
    {
        Content = new ScrollViewer
        {
            MaxHeight = maxBodyHeight,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = body
        };
    }
}
