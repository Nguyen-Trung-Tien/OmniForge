using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using OmniForge.App.Helpers;

namespace OmniForge.App.Controls.Primitives;

/// <summary>
/// Shimmering skeleton placeholder that automatically disables motion when OS Reduce Motion is enabled.
/// </summary>
public sealed partial class SkeletonBlock : UserControl
{
    public static readonly DependencyProperty BlockHeightProperty =
        DependencyProperty.Register(nameof(BlockHeight), typeof(double), typeof(SkeletonBlock), new PropertyMetadata(16.0));

    public static readonly DependencyProperty BlockWidthProperty =
        DependencyProperty.Register(nameof(BlockWidth), typeof(double), typeof(SkeletonBlock), new PropertyMetadata(double.NaN));

    public static readonly DependencyProperty BlockCornerRadiusProperty =
        DependencyProperty.Register(nameof(BlockCornerRadius), typeof(CornerRadius), typeof(SkeletonBlock), new PropertyMetadata(new CornerRadius(4)));

    private Storyboard? _storyboard;

    public SkeletonBlock()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    public double BlockHeight
    {
        get => (double)GetValue(BlockHeightProperty);
        set => SetValue(BlockHeightProperty, value);
    }

    public double BlockWidth
    {
        get => (double)GetValue(BlockWidthProperty);
        set => SetValue(BlockWidthProperty, value);
    }

    public CornerRadius BlockCornerRadius
    {
        get => (CornerRadius)GetValue(BlockCornerRadiusProperty);
        set => SetValue(BlockCornerRadiusProperty, value);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (!MotionHelper.AreAnimationsEnabled)
        {
            return;
        }

        _storyboard ??= CreatePulseStoryboard();
        _storyboard.Begin();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        _storyboard?.Stop();
    }

    private Storyboard CreatePulseStoryboard()
    {
        var animation = new DoubleAnimation
        {
            From = 0.45,
            To = 1.0,
            Duration = new Duration(TimeSpan.FromMilliseconds(900)),
            AutoReverse = true,
            RepeatBehavior = RepeatBehavior.Forever,
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
        };

        Storyboard.SetTarget(animation, ShimmerTarget);
        Storyboard.SetTargetProperty(animation, "Opacity");

        var sb = new Storyboard();
        sb.Children.Add(animation);
        return sb;
    }
}
