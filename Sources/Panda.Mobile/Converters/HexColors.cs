using System.Globalization;

namespace Panda.Mobile.Converters;

public static class HexColors
{
    private static readonly Dictionary<string, Color> Cache = new(StringComparer.OrdinalIgnoreCase);

    public static Color ToColor(string? hex)
    {
        if (string.IsNullOrWhiteSpace(hex))
        {
            return Colors.Transparent;
        }

        if (!Cache.TryGetValue(hex, out var color))
        {
            color = Color.TryParse(hex, out var parsed) ? parsed : Colors.Transparent;
            Cache[hex] = color;
        }

        return color;
    }

    public static LinearGradientBrush ToGradient(string? from, string? to) => new(
        [new GradientStop(ToColor(from), 0), new GradientStop(ToColor(to), 1)],
        new Point(0, 0),
        new Point(1, 1));
}

public sealed class HexToColorConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => HexColors.ToColor(value as string);

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => null;
}

public sealed class HexToBrushConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        new SolidColorBrush(HexColors.ToColor(value as string));

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => null;
}

public sealed class GradientConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(values);

        return HexColors.ToGradient(values.ElementAtOrDefault(0) as string, values.ElementAtOrDefault(1) as string);
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) => [];
}
