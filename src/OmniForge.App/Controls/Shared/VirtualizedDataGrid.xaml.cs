using System.Windows.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace OmniForge.App.Controls.Shared;

/// <summary>
/// UI-virtualized tabular data grid with fixed header row, solid <c>SurfaceL2</c> background,
/// and built-in 5-state management (Skeleton, Empty, FilteredEmpty, Error+Retry).
/// </summary>
public sealed partial class VirtualizedDataGrid : UserControl
{
    public static readonly DependencyProperty HeaderContentProperty =
        DependencyProperty.Register(nameof(HeaderContent), typeof(object), typeof(VirtualizedDataGrid), new PropertyMetadata(null, OnHeaderChanged));

    public static readonly DependencyProperty ItemsSourceProperty =
        DependencyProperty.Register(nameof(ItemsSource), typeof(object), typeof(VirtualizedDataGrid), new PropertyMetadata(null));

    public static readonly DependencyProperty RowTemplateProperty =
        DependencyProperty.Register(nameof(RowTemplate), typeof(DataTemplate), typeof(VirtualizedDataGrid), new PropertyMetadata(null));

    public static readonly DependencyProperty SelectedItemProperty =
        DependencyProperty.Register(nameof(SelectedItem), typeof(object), typeof(VirtualizedDataGrid), new PropertyMetadata(null));

    public static readonly DependencyProperty IsLoadingProperty =
        DependencyProperty.Register(nameof(IsLoading), typeof(bool), typeof(VirtualizedDataGrid), new PropertyMetadata(false));

    public static readonly DependencyProperty IsEmptyProperty =
        DependencyProperty.Register(nameof(IsEmpty), typeof(bool), typeof(VirtualizedDataGrid), new PropertyMetadata(false));

    public static readonly DependencyProperty IsFilteredEmptyProperty =
        DependencyProperty.Register(nameof(IsFilteredEmpty), typeof(bool), typeof(VirtualizedDataGrid), new PropertyMetadata(false));

    public static readonly DependencyProperty HasErrorProperty =
        DependencyProperty.Register(nameof(HasError), typeof(bool), typeof(VirtualizedDataGrid), new PropertyMetadata(false));

    public static readonly DependencyProperty ErrorTitleProperty =
        DependencyProperty.Register(nameof(ErrorTitle), typeof(string), typeof(VirtualizedDataGrid), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty ErrorCodeProperty =
        DependencyProperty.Register(nameof(ErrorCode), typeof(string), typeof(VirtualizedDataGrid), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty ErrorMessageProperty =
        DependencyProperty.Register(nameof(ErrorMessage), typeof(string), typeof(VirtualizedDataGrid), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty CorrelationIdProperty =
        DependencyProperty.Register(nameof(CorrelationId), typeof(string), typeof(VirtualizedDataGrid), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty RetryCommandProperty =
        DependencyProperty.Register(nameof(RetryCommand), typeof(ICommand), typeof(VirtualizedDataGrid), new PropertyMetadata(null));

    public static readonly DependencyProperty ClearFilterCommandProperty =
        DependencyProperty.Register(nameof(ClearFilterCommand), typeof(ICommand), typeof(VirtualizedDataGrid), new PropertyMetadata(null));

    public static readonly DependencyProperty EmptyIconGlyphProperty =
        DependencyProperty.Register(nameof(EmptyIconGlyph), typeof(string), typeof(VirtualizedDataGrid), new PropertyMetadata("\uE8B7"));

    public static readonly DependencyProperty EmptyTitleProperty =
        DependencyProperty.Register(nameof(EmptyTitle), typeof(string), typeof(VirtualizedDataGrid), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty EmptyDescriptionProperty =
        DependencyProperty.Register(nameof(EmptyDescription), typeof(string), typeof(VirtualizedDataGrid), new PropertyMetadata(string.Empty));

    public VirtualizedDataGrid()
    {
        InitializeComponent();
    }

    public object? HeaderContent { get => GetValue(HeaderContentProperty); set => SetValue(HeaderContentProperty, value); }
    public object? ItemsSource { get => GetValue(ItemsSourceProperty); set => SetValue(ItemsSourceProperty, value); }
    public DataTemplate? RowTemplate { get => (DataTemplate?)GetValue(RowTemplateProperty); set => SetValue(RowTemplateProperty, value); }
    public object? SelectedItem { get => GetValue(SelectedItemProperty); set => SetValue(SelectedItemProperty, value); }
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

    public bool HasHeader => HeaderContent is not null;

    private static void OnHeaderChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is VirtualizedDataGrid grid)
        {
            grid.Bindings.Update();
        }
    }
}
