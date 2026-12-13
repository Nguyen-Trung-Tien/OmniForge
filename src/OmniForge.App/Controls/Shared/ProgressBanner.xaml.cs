using System.Windows.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace OmniForge.App.Controls.Shared;

/// <summary>
/// Determinate/indeterminate active progress banner with tabular-nums percentage and Cancel command.
/// </summary>
public sealed partial class ProgressBanner : UserControl
{
    public static readonly DependencyProperty StatusTextProperty =
        DependencyProperty.Register(nameof(StatusText), typeof(string), typeof(ProgressBanner), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty ProgressValueProperty =
        DependencyProperty.Register(nameof(ProgressValue), typeof(double), typeof(ProgressBanner), new PropertyMetadata(0.0, OnChanged));

    public static readonly DependencyProperty IsIndeterminateProperty =
        DependencyProperty.Register(nameof(IsIndeterminate), typeof(bool), typeof(ProgressBanner), new PropertyMetadata(false, OnChanged));

    public static readonly DependencyProperty CancelCommandProperty =
        DependencyProperty.Register(nameof(CancelCommand), typeof(ICommand), typeof(ProgressBanner), new PropertyMetadata(null, OnChanged));

    public ProgressBanner()
    {
        InitializeComponent();
    }

    public string StatusText
    {
        get => (string)GetValue(StatusTextProperty);
        set => SetValue(StatusTextProperty, value);
    }

    public double ProgressValue
    {
        get => (double)GetValue(ProgressValueProperty);
        set => SetValue(ProgressValueProperty, value);
    }

    public bool IsIndeterminate
    {
        get => (bool)GetValue(IsIndeterminateProperty);
        set => SetValue(IsIndeterminateProperty, value);
    }

    public ICommand? CancelCommand
    {
        get => (ICommand?)GetValue(CancelCommandProperty);
        set => SetValue(CancelCommandProperty, value);
    }

    public bool ShowPercentage => !IsIndeterminate;
    public bool CanCancel => CancelCommand is not null;
    public string ProgressDisplay => $"{Math.Clamp(ProgressValue, 0, 100):0}%";

    private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is ProgressBanner banner)
        {
            banner.Bindings.Update();
        }
    }
}
