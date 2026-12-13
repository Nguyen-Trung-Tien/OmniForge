using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace OmniForge.App.Controls.Primitives;

public enum BadgeSeverity
{
    Neutral,
    Info,
    Success,
    Warning,
    Error
}

/// <summary>
/// Compact semantic status pill badge with Fluent System Icon and tabular-nums typography.
/// </summary>
public sealed partial class StatusBadge : UserControl
{
    public static readonly DependencyProperty TextProperty =
        DependencyProperty.Register(nameof(Text), typeof(string), typeof(StatusBadge), new PropertyMetadata(string.Empty, OnVisualChanged));

    public static readonly DependencyProperty IconGlyphProperty =
        DependencyProperty.Register(nameof(IconGlyph), typeof(string), typeof(StatusBadge), new PropertyMetadata(string.Empty, OnVisualChanged));

    public static readonly DependencyProperty SeverityProperty =
        DependencyProperty.Register(nameof(Severity), typeof(BadgeSeverity), typeof(StatusBadge), new PropertyMetadata(BadgeSeverity.Neutral, OnVisualChanged));

    public StatusBadge()
    {
        InitializeComponent();
    }

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public string IconGlyph
    {
        get => (string)GetValue(IconGlyphProperty);
        set => SetValue(IconGlyphProperty, value);
    }

    public BadgeSeverity Severity
    {
        get => (BadgeSeverity)GetValue(SeverityProperty);
        set => SetValue(SeverityProperty, value);
    }

    public bool HasIcon => !string.IsNullOrWhiteSpace(IconGlyph);

    public Brush? BadgeBackground => Severity switch
    {
        BadgeSeverity.Error => GetBrush("DangerSurfaceBrush"),
        _ => GetBrush("SurfaceL2Brush")
    };

    public Brush? BadgeForeground => Severity switch
    {
        BadgeSeverity.Info => GetBrush("BrandAccentBrush"),
        BadgeSeverity.Success => GetBrush("SystemFillColorSuccessBrush"),
        BadgeSeverity.Warning => GetBrush("SystemFillColorCautionBrush"),
        BadgeSeverity.Error => GetBrush("SystemFillColorCriticalBrush"),
        _ => GetBrush("TextSecondaryBrush")
    };

    private static Brush? GetBrush(string key) =>
        Application.Current.Resources.TryGetValue(key, out var val) ? val as Brush : null;

    private static void OnVisualChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is StatusBadge badge)
        {
            badge.Bindings.Update();
        }
    }
}
