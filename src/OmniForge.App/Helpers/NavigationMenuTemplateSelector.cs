using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using OmniForge.App.ViewModels;

namespace OmniForge.App.Helpers;

/// <summary>
/// Selects between category header templates and navigable tool item templates in NavigationView.
/// </summary>
public sealed class NavigationMenuTemplateSelector : DataTemplateSelector
{
    public DataTemplate? ItemTemplate { get; set; }
    public DataTemplate? HeaderTemplate { get; set; }

    protected override DataTemplate? SelectTemplateCore(object item)
    {
        return item is NavigationHeaderViewModel ? HeaderTemplate : ItemTemplate;
    }

    protected override DataTemplate? SelectTemplateCore(object item, DependencyObject container)
    {
        return SelectTemplateCore(item);
    }
}
