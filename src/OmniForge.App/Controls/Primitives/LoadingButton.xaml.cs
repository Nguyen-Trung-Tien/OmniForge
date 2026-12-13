using System.Windows.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace OmniForge.App.Controls.Primitives;

/// <summary>
/// Button primitive that prevents double-click re-entrancy when <see cref="IsLoading"/> is true
/// and displays an inline <see cref="ProgressRing"/>.
/// </summary>
public sealed partial class LoadingButton : UserControl
{
    public static readonly DependencyProperty TextProperty =
        DependencyProperty.Register(nameof(Text), typeof(string), typeof(LoadingButton), new PropertyMetadata(string.Empty, OnVisualStateChanged));

    public static readonly DependencyProperty LoadingTextProperty =
        DependencyProperty.Register(nameof(LoadingText), typeof(string), typeof(LoadingButton), new PropertyMetadata(string.Empty, OnVisualStateChanged));

    public static readonly DependencyProperty IconGlyphProperty =
        DependencyProperty.Register(nameof(IconGlyph), typeof(string), typeof(LoadingButton), new PropertyMetadata(string.Empty, OnVisualStateChanged));

    public static readonly DependencyProperty IsLoadingProperty =
        DependencyProperty.Register(nameof(IsLoading), typeof(bool), typeof(LoadingButton), new PropertyMetadata(false, OnVisualStateChanged));

    public static readonly DependencyProperty IsActionEnabledProperty =
        DependencyProperty.Register(nameof(IsActionEnabled), typeof(bool), typeof(LoadingButton), new PropertyMetadata(true, OnVisualStateChanged));

    public static readonly DependencyProperty IsAccentProperty =
        DependencyProperty.Register(nameof(IsAccent), typeof(bool), typeof(LoadingButton), new PropertyMetadata(false, OnAccentChanged));

    public static readonly DependencyProperty CommandProperty =
        DependencyProperty.Register(nameof(Command), typeof(ICommand), typeof(LoadingButton), new PropertyMetadata(null));

    public static readonly DependencyProperty CommandParameterProperty =
        DependencyProperty.Register(nameof(CommandParameter), typeof(object), typeof(LoadingButton), new PropertyMetadata(null));

    public event RoutedEventHandler? Click;

    public LoadingButton()
    {
        InitializeComponent();
    }

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public string LoadingText
    {
        get => (string)GetValue(LoadingTextProperty);
        set => SetValue(LoadingTextProperty, value);
    }

    public string IconGlyph
    {
        get => (string)GetValue(IconGlyphProperty);
        set => SetValue(IconGlyphProperty, value);
    }

    public bool IsLoading
    {
        get => (bool)GetValue(IsLoadingProperty);
        set => SetValue(IsLoadingProperty, value);
    }

    public bool IsActionEnabled
    {
        get => (bool)GetValue(IsActionEnabledProperty);
        set => SetValue(IsActionEnabledProperty, value);
    }

    public bool IsAccent
    {
        get => (bool)GetValue(IsAccentProperty);
        set => SetValue(IsAccentProperty, value);
    }

    public ICommand? Command
    {
        get => (ICommand?)GetValue(CommandProperty);
        set => SetValue(CommandProperty, value);
    }

    public object? CommandParameter
    {
        get => GetValue(CommandParameterProperty);
        set => SetValue(CommandParameterProperty, value);
    }

    public bool IsButtonEnabled => IsActionEnabled && !IsLoading;

    public bool ShowIdleIcon => !IsLoading && !string.IsNullOrEmpty(IconGlyph);

    public string DisplayText => IsLoading && !string.IsNullOrEmpty(LoadingText) ? LoadingText : Text;

    private static void OnVisualStateChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is LoadingButton btn)
        {
            btn.Bindings.Update();
        }
    }

    private static void OnAccentChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is LoadingButton btn && btn.InnerButton is not null)
        {
            btn.InnerButton.Style = btn.IsAccent && Application.Current.Resources.TryGetValue("AccentButtonStyle", out var style)
                ? style as Style
                : null;
        }
    }

    private void InnerButton_Click(object sender, RoutedEventArgs e)
    {
        if (!IsLoading)
        {
            Click?.Invoke(this, e);
        }
    }
}
