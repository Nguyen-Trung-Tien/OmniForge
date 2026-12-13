using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace OmniForge.App.Controls.Primitives;

/// <summary>
/// TextBox primitive with inline validation error display and error border highlight.
/// </summary>
public sealed partial class ValidatedTextBox : UserControl
{
    public static readonly DependencyProperty HeaderProperty =
        DependencyProperty.Register(nameof(Header), typeof(string), typeof(ValidatedTextBox), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty PlaceholderTextProperty =
        DependencyProperty.Register(nameof(PlaceholderText), typeof(string), typeof(ValidatedTextBox), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty TextProperty =
        DependencyProperty.Register(nameof(Text), typeof(string), typeof(ValidatedTextBox), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty ErrorMessageProperty =
        DependencyProperty.Register(nameof(ErrorMessage), typeof(string), typeof(ValidatedTextBox), new PropertyMetadata(string.Empty, OnErrorChanged));

    public static readonly DependencyProperty IsReadOnlyProperty =
        DependencyProperty.Register(nameof(IsReadOnly), typeof(bool), typeof(ValidatedTextBox), new PropertyMetadata(false));

    public static readonly DependencyProperty IsMonospaceProperty =
        DependencyProperty.Register(nameof(IsMonospace), typeof(bool), typeof(ValidatedTextBox), new PropertyMetadata(false, OnMonospaceChanged));

    public ValidatedTextBox()
    {
        InitializeComponent();
    }

    public string Header
    {
        get => (string)GetValue(HeaderProperty);
        set => SetValue(HeaderProperty, value);
    }

    public string PlaceholderText
    {
        get => (string)GetValue(PlaceholderTextProperty);
        set => SetValue(PlaceholderTextProperty, value);
    }

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public string ErrorMessage
    {
        get => (string)GetValue(ErrorMessageProperty);
        set => SetValue(ErrorMessageProperty, value);
    }

    public bool IsReadOnly
    {
        get => (bool)GetValue(IsReadOnlyProperty);
        set => SetValue(IsReadOnlyProperty, value);
    }

    public bool IsMonospace
    {
        get => (bool)GetValue(IsMonospaceProperty);
        set => SetValue(IsMonospaceProperty, value);
    }

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    public Brush? EffectiveBorderBrush => HasError
        ? Application.Current.Resources["SystemFillColorCriticalBrush"] as Brush
        : Application.Current.Resources["ControlStrokeColorDefaultBrush"] as Brush;

    private static void OnErrorChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is ValidatedTextBox box)
        {
            box.Bindings.Update();
        }
    }

    private static void OnMonospaceChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is ValidatedTextBox box && box.InnerTextBox is not null)
        {
            if (box.IsMonospace && Application.Current.Resources.TryGetValue("MonoFontFamily", out var mono))
            {
                box.InnerTextBox.FontFamily = mono as FontFamily;
            }
            else if (Application.Current.Resources.TryGetValue("UiFontFamily", out var ui))
            {
                box.InnerTextBox.FontFamily = ui as FontFamily;
            }
        }
    }
}
