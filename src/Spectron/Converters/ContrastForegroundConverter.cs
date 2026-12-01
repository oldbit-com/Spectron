using System;
using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace OldBit.Spectron.Converters;

public class ContrastForegroundConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not ISolidColorBrush brush)
        {
            return Brushes.Black;
        }

        var color = brush.Color;

        var luminance =
            0.2126 * Linearize(color.R) +
            0.7152 * Linearize(color.G) +
            0.0722 * Linearize(color.B);

        return luminance > 0.179
            ? Brushes.Black
            : Brushes.White;
    }

    private static double Linearize(byte channel)
    {
        var c = channel / 255.0;

        return c <= 0.04045
            ? c / 12.92
            : Math.Pow((c + 0.055) / 1.055, 2.4);
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}