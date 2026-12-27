using System.Globalization;

namespace Panda.Mobile.Converters;

public sealed class ExistsConverter : IValueConverter
{
    public const string Invert = "invert";

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var exists = value switch
        {
            null => false,
            string text => text.Length > 0,
            bool flag => flag,
            _ => true,
        };

        return Equals(parameter, Invert) ? !exists : exists;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => null;
}

public sealed class DimConverter : IValueConverter
{
    public const string Hide = "hide";
    public const string HideWhenOn = "hide-on";

    private const double Dimmed = 0.35;

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var isOn = value is true;
        if (Equals(parameter, Hide))
        {
            return isOn ? 1.0 : 0.0;
        }

        if (Equals(parameter, HideWhenOn))
        {
            return isOn ? 0.0 : 1.0;
        }

        return Equals(parameter, ExistsConverter.Invert) ? (isOn ? Dimmed : 1.0) : (isOn ? 1.0 : Dimmed);
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => null;
}
