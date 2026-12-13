using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;

namespace OmniForge.App.Helpers;

/// <summary>
/// Attached dependency property helper enabling <c>Typography.NumeralAlignment="Tabular"</c> (<c>tabular-nums</c>)
/// cleanly in XAML styles and templates for file sizes, checksums, counts, and timestamps.
/// </summary>
public static class TypographyHelper
{
    public static readonly DependencyProperty IsTabularProperty =
        DependencyProperty.RegisterAttached(
            "IsTabular",
            typeof(bool),
            typeof(TypographyHelper),
            new PropertyMetadata(false, OnIsTabularChanged));

    public static bool GetIsTabular(DependencyObject obj) => (bool)obj.GetValue(IsTabularProperty);

    public static void SetIsTabular(DependencyObject obj, bool value) => obj.SetValue(IsTabularProperty, value);

    private static void OnIsTabularChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is bool enabled)
        {
            var alignment = enabled ? FontNumeralAlignment.Tabular : FontNumeralAlignment.Normal;
            if (d is TextBlock or RichTextBlock or TextBox)
            {
                Typography.SetNumeralAlignment(d, alignment);
            }
        }
    }
}
