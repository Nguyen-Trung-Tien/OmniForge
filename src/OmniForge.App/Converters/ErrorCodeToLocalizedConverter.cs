using Microsoft.UI.Xaml.Data;
using OmniForge.Core.Common;
using OmniForge.Core.Contracts;

namespace OmniForge.App.Converters;

/// <summary>
/// Converts a canonical <see cref="ErrorCodes"/> string into a localized user-facing message
/// using the active <see cref="ILocalizationService"/>.
/// </summary>
public sealed class ErrorCodeToLocalizedConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        if (value is not string code || string.IsNullOrWhiteSpace(code))
        {
            return string.Empty;
        }

        var key = ErrorCodes.GetResourceKey(code);
        var loc = App.GetService<ILocalizationService>();
        return loc?.GetString(key) ?? code;
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language) =>
        throw new NotSupportedException();
}
