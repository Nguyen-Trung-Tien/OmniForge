using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;

namespace OmniForge.App.Controls.Primitives;

/// <summary>
/// Standardized 1px-hairline Bento surface card supporting Surface L1 (default) and Surface L2 (elevated).
/// </summary>
[ContentProperty(Name = nameof(CardContent))]
public sealed partial class BentoCard : UserControl
{
    public static readonly DependencyProperty TitleProperty =
        DependencyProperty.Register(nameof(Title), typeof(string), typeof(BentoCard), new PropertyMetadata(string.Empty, OnPropertyChanged));

    public static readonly DependencyProperty SubtitleProperty =
        DependencyProperty.Register(nameof(Subtitle), typeof(string), typeof(BentoCard), new PropertyMetadata(string.Empty, OnPropertyChanged));

    public static readonly DependencyProperty IconGlyphProperty =
        DependencyProperty.Register(nameof(IconGlyph), typeof(string), typeof(BentoCard), new PropertyMetadata(string.Empty, OnPropertyChanged));

    public static readonly DependencyProperty IsElevatedProperty =
        DependencyProperty.Register(nameof(IsElevated), typeof(bool), typeof(BentoCard), new PropertyMetadata(false, OnPropertyChanged));

    public static readonly DependencyProperty HeaderActionProperty =
        DependencyProperty.Register(nameof(HeaderAction), typeof(object), typeof(BentoCard), new PropertyMetadata(null));

    public static readonly DependencyProperty CardContentProperty =
        DependencyProperty.Register(nameof(CardContent), typeof(object), typeof(BentoCard), new PropertyMetadata(null));

    public BentoCard()
    {
        InitializeComponent();
        UpdateElevationState();
    }

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string Subtitle
    {
        get => (string)GetValue(SubtitleProperty);
        set => SetValue(SubtitleProperty, value);
    }

    public string IconGlyph
    {
        get => (string)GetValue(IconGlyphProperty);
        set => SetValue(IconGlyphProperty, value);
    }

    public bool IsElevated
    {
        get => (bool)GetValue(IsElevatedProperty);
        set => SetValue(IsElevatedProperty, value);
    }

    public object? HeaderAction
    {
        get => GetValue(HeaderActionProperty);
        set => SetValue(HeaderActionProperty, value);
    }

    public object? CardContent
    {
        get => GetValue(CardContentProperty);
        set => SetValue(CardContentProperty, value);
    }

    public bool HasIcon => !string.IsNullOrWhiteSpace(IconGlyph);
    public bool HasSubtitle => !string.IsNullOrWhiteSpace(Subtitle);
    public bool HasHeader => !string.IsNullOrWhiteSpace(Title) || HasIcon || HasSubtitle || HeaderAction is not null;

    private void UpdateElevationState()
    {
        VisualStateManager.GoToState(this, IsElevated ? "Elevated" : "Default", false);
    }

    private static void OnPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is BentoCard card)
        {
            if (e.Property == IsElevatedProperty)
            {
                card.UpdateElevationState();
            }
            card.Bindings.Update();
        }
    }
}
