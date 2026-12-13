using Microsoft.UI.Xaml.Markup;
using OmniForge.App.Helpers;
using OmniForge.Core.Contracts;

namespace OmniForge.App.Helpers;

/// <summary>
/// XAML MarkupExtension for resolving localized strings by resource key.
/// For live hot-reloading bindings, prefer <c>{Binding Source={StaticResource Loc}, Path=[Key]}</c>.
/// </summary>
[MarkupExtensionReturnType(ReturnType = typeof(string))]
public sealed class LocExtension : MarkupExtension
{
    public string Key { get; set; } = string.Empty;

    protected override object ProvideValue()
    {
        if (string.IsNullOrWhiteSpace(Key))
        {
            return string.Empty;
        }

        if (LocalizationManager.Current is not null)
        {
            return LocalizationManager.Current[Key];
        }

        var loc = App.GetService<ILocalizationService>();
        return loc?.GetString(Key) ?? Key;
    }
}
