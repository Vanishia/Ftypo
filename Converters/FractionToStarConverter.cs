using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace SpellingDrill.Converters;

/// <summary>
/// Converts a double fraction (0.0 ~ 1.0) to a GridLength star value.
/// Used by the 3-color progress bar column widths.
/// </summary>
public class FractionToStarConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        double fraction = value is double d ? d : 0.0;
        // Guard against too-small values
        if (fraction < 0.01) fraction = 0;
        return new GridLength(fraction, GridUnitType.Star);
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
