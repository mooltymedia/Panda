using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace Panda.Converters;

public static class HexColors
{
    private static readonly Dictionary<string, SolidColorBrush> Brushes = new(StringComparer.OrdinalIgnoreCase);

    public static Color ToColor(string? hex) =>
        !string.IsNullOrWhiteSpace(hex) && ColorConverter.ConvertFromString(hex) is Color color ? color : Colors.Transparent;

    public static SolidColorBrush ToBrush(string? hex)
    {
        var key = hex ?? string.Empty;
        if (!Brushes.TryGetValue(key, out var brush))
        {
            brush = new SolidColorBrush(ToColor(hex));
            brush.Freeze();
            Brushes[key] = brush;
        }

        return brush;
    }

    public static LinearGradientBrush ToGradient(string? from, string? to)
    {
        var brush = new LinearGradientBrush(ToColor(from), ToColor(to), new System.Windows.Point(0, 0), new System.Windows.Point(1, 1));
        brush.Freeze();
        return brush;
    }
}

public sealed class HexToBrushConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => HexColors.ToBrush(value as string);

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}

public sealed class HexToColorConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => HexColors.ToColor(value as string);

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}

public sealed class GradientConverter : IMultiValueConverter
{
    public object Convert(object?[] values, Type targetType, object? parameter, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(values);

        return HexColors.ToGradient(values.ElementAtOrDefault(0) as string, values.ElementAtOrDefault(1) as string);
    }

    public object[] ConvertBack(object? value, Type[] targetTypes, object? parameter, CultureInfo culture) => [];
}
