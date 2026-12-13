using System.Windows.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace OmniForge.App.Controls.Shared;

/// <summary>
/// UI-virtualized ListView (<see cref="ItemsStackPanel"/>) on solid opaque <c>SurfaceL2</c>
/// with integrated Skeleton, Error+Retry, FilteredEmpty, and Empty states.
/// </summary>
public sealed partial class VirtualizedListView : UserControl
{
    public static readonly DependencyProperty ItemsSourceProperty =
        DependencyProperty.Register(nameof(ItemsSource), typeof(object), typeof(VirtualizedListView), new PropertyMetadata(null, OnStateChanged));

    public static readonly DependencyProperty ItemTemplateProperty =
        DependencyProperty.Register(nameof(ItemTemplate), typeof(DataTemplate), typeof(VirtualizedListView), new PropertyMetadata(null));

    public static readonly DependencyProperty SelectedItemProperty =
        DependencyProperty.Register(nameof(SelectedItem), typeof(object), typeof(VirtualizedListView), new PropertyMetadata(null));

    public static readonly DependencyProperty SelectionModeProperty =
        DependencyProperty.Register(nameof(SelectionMode), typeof(ListViewSelectionMode), typeof(VirtualizedListView), new PropertyMetadata(ListViewSelectionMode.Single));

    public static readonly DependencyProperty IsLoadingProperty =
        DependencyProperty.Register(nameof(IsLoading), typeof(bool), typeof(VirtualizedListView), new PropertyMetadata(false, OnStateChanged));

    public static readonly DependencyProperty IsEmptyProperty =
        DependencyProperty.Register(nameof(IsEmpty), typeof(bool), typeof(VirtualizedListView), new PropertyMetadata(false, OnStateChanged));

    public static readonly DependencyProperty IsFilteredEmptyProperty =
        DependencyProperty.Register(nameof(IsFilteredEmpty), typeof(bool), typeof(VirtualizedListView), new PropertyMetadata(false, OnStateChanged));

    public static readonly DependencyProperty HasErrorProperty =
        DependencyProperty.Register(nameof(HasError), typeof(bool), typeof(VirtualizedListView), new PropertyMetadata(false, OnStateChanged));

    public static readonly DependencyProperty ErrorTitleProperty =
        DependencyProperty.Register(nameof(ErrorTitle), typeof(string), typeof(VirtualizedListView), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty ErrorCodeProperty =
        DependencyProperty.Register(nameof(ErrorCode), typeof(string), typeof(VirtualizedListView), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty ErrorMessageProperty =
        DependencyProperty.Register(nameof(ErrorMessage), typeof(string), typeof(VirtualizedListView), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty CorrelationIdProperty =
        DependencyProperty.Register(nameof(CorrelationId), typeof(string), typeof(VirtualizedListView), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty RetryCommandProperty =
        DependencyProperty.Register(nameof(RetryCommand), typeof(ICommand), typeof(VirtualizedListView), new PropertyMetadata(null));

    public static readonly DependencyProperty ClearFilterCommandProperty =
        DependencyProperty.Register(nameof(ClearFilterCommand), typeof(ICommand), typeof(VirtualizedListView), new PropertyMetadata(null));

    public static readonly DependencyProperty EmptyIconGlyphProperty =
        DependencyProperty.Register(nameof(EmptyIconGlyph), typeof(string), typeof(VirtualizedListView), new PropertyMetadata("\uE8B7"));

    public static readonly DependencyProperty EmptyTitleProperty =
        DependencyProperty.Register(nameof(EmptyTitle), typeof(string), typeof(VirtualizedListView), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty EmptyDescriptionProperty =
        DependencyProperty.Register(nameof(EmptyDescription), typeof(string), typeof(VirtualizedListView), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty EmptyActionTextProperty =
        DependencyProperty.Register(nameof(EmptyActionText), typeof(string), typeof(VirtualizedListView), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty EmptyActionCommandProperty =
        DependencyProperty.Register(nameof(EmptyActionCommand), typeof(ICommand), typeof(VirtualizedListView), new PropertyMetadata(null));

    public VirtualizedListView()
    {
        InitializeComponent();
    }

    public object? ItemsSource { get => GetValue(ItemsSourceProperty); set => SetValue(ItemsSourceProperty, value); }
    public DataTemplate? ItemTemplate { get => (DataTemplate?)GetValue(ItemTemplateProperty); set => SetValue(ItemTemplateProperty, value); }
    public object? SelectedItem { get => GetValue(SelectedItemProperty); set => SetValue(SelectedItemProperty, value); }
    public ListViewSelectionMode SelectionMode { get => (ListViewSelectionMode)GetValue(SelectionModeProperty); set => SetValue(SelectionModeProperty, value); }
    public bool IsLoading { get => (bool)GetValue(IsLoadingProperty); set => SetValue(IsLoadingProperty, value); }
    public bool IsEmpty { get => (bool)GetValue(IsEmptyProperty); set => SetValue(IsEmptyProperty, value); }
    public bool IsFilteredEmpty { get => (bool)GetValue(IsFilteredEmptyProperty); set => SetValue(IsFilteredEmptyProperty, value); }
    public bool HasError { get => (bool)GetValue(HasErrorProperty); set => SetValue(HasErrorProperty, value); }
    public string ErrorTitle { get => (string)GetValue(ErrorTitleProperty); set => SetValue(ErrorTitleProperty, value); }
    public string ErrorCode { get => (string)GetValue(ErrorCodeProperty); set => SetValue(ErrorCodeProperty, value); }
    public string ErrorMessage { get => (string)GetValue(ErrorMessageProperty); set => SetValue(ErrorMessageProperty, value); }
    public string CorrelationId { get => (string)GetValue(CorrelationIdProperty); set => SetValue(CorrelationIdProperty, value); }
    public ICommand? RetryCommand { get => (ICommand?)GetValue(RetryCommandProperty); set => SetValue(RetryCommandProperty, value); }
    public ICommand? ClearFilterCommand { get => (ICommand?)GetValue(ClearFilterCommandProperty); set => SetValue(ClearFilterCommandProperty, value); }
    public string EmptyIconGlyph { get => (string)GetValue(EmptyIconGlyphProperty); set => SetValue(EmptyIconGlyphProperty, value); }
    public string EmptyTitle { get => (string)GetValue(EmptyTitleProperty); set => SetValue(EmptyTitleProperty, value); }
    public string EmptyDescription { get => (string)GetValue(EmptyDescriptionProperty); set => SetValue(EmptyDescriptionProperty, value); }
    public string EmptyActionText { get => (string)GetValue(EmptyActionTextProperty); set => SetValue(EmptyActionTextProperty, value); }
    public ICommand? EmptyActionCommand { get => (ICommand?)GetValue(EmptyActionCommandProperty); set => SetValue(EmptyActionCommandProperty, value); }

    public bool ShowError => !IsLoading && HasError;
    public bool ShowFilteredEmpty => !IsLoading && !HasError && IsFilteredEmpty;
    public bool ShowEmpty => !IsLoading && !HasError && !IsFilteredEmpty && IsEmpty;
    public bool ShowList => !IsLoading && !HasError && !IsFilteredEmpty && !IsEmpty;

    private static void OnStateChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is VirtualizedListView list)
        {
            list.Bindings.Update();
        }
    }
}
