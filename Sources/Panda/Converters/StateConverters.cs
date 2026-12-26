using System.Collections;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace Panda.Converters;

public sealed class VisibleConverter : IValueConverter
{
    public const string Invert = "invert";

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var isSet = value switch
        {
            null => false,
            bool flag => flag,
            string text => text.Length > 0,
            int number => number != 0,
            ICollection collection => collection.Count > 0,
            _ => true,
        };

        return isSet != Equals(parameter, Invert) ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}

public sealed class SameConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var isSame = Equals(value, parameter);
        return targetType == typeof(Visibility) ? (isSame ? Visibility.Visible : Visibility.Collapsed) : isSame;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true ? parameter : Binding.DoNothing;
}

public sealed class ShareConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var share = value is double number ? Math.Clamp(number, 0, 1) : 0.5;
        return new GridLength(Equals(parameter, VisibleConverter.Invert) ? 1 - share : share, GridUnitType.Star);
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}
