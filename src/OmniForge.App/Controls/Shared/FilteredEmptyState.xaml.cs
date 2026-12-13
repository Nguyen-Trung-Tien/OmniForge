using System.Windows.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using OmniForge.App.Helpers;
using OmniForge.Core.Common;

namespace OmniForge.App.Controls.Shared;

/// <summary>
/// Distinct Filtered Empty State with 1-click Clear Filter button.
/// </summary>
public sealed partial class FilteredEmptyState : UserControl
{
    public static readonly DependencyProperty TitleProperty =
        DependencyProperty.Register(nameof(Title), typeof(string), typeof(FilteredEmptyState), new PropertyMetadata(string.Empty, OnChanged));

    public static readonly DependencyProperty DescriptionProperty =
        DependencyProperty.Register(nameof(Description), typeof(string), typeof(FilteredEmptyState), new PropertyMetadata(string.Empty, OnChanged));

    public static readonly DependencyProperty ClearFilterCommandProperty =
        DependencyProperty.Register(nameof(ClearFilterCommand), typeof(ICommand), typeof(FilteredEmptyState), new PropertyMetadata(null));

    public FilteredEmptyState()
    {
        InitializeComponent();
    }

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string Description
    {
        get => (string)GetValue(DescriptionProperty);
        set => SetValue(DescriptionProperty, value);
    }

    public ICommand? ClearFilterCommand
    {
        get => (ICommand?)GetValue(ClearFilterCommandProperty);
        set => SetValue(ClearFilterCommandProperty, value);
    }

    public string EffectiveTitle => !string.IsNullOrWhiteSpace(Title)
        ? Title
        : LocalizationManager.Current?.Get(LocalizationKeys.Controls_FilteredEmptyTitle) ?? "No matching items";

    public string EffectiveDescription => !string.IsNullOrWhiteSpace(Description)
        ? Description
        : LocalizationManager.Current?.Get(LocalizationKeys.Controls_FilteredEmptyDesc) ?? "Try adjusting your search query or clearing the active filter.";

    private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is FilteredEmptyState state)
        {
            state.Bindings.Update();
        }
    }
}
