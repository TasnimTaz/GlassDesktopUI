using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
using Shell.Core.Models;

namespace Shell.Theme.Converters;

public sealed class HexToBrushConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        Rgb color = value is string hex
            ? Rgb.FromHex(hex, new Rgb(148, 163, 184))
            : new Rgb(148, 163, 184);

        var brush = new SolidColorBrush(Color.FromRgb(color.R, color.G, color.B));
        brush.Freeze();
        return brush;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
