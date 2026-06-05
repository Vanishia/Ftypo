using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace SpellingDrill.Converters;

/// <summary>
/// Inverts a boolean value.  true → false, false → true.
/// Commonly used to flip Visibility when there's no InverseBooleanConverter built in.
/// </summary>
public class InvertBoolConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        bool inverted = value is bool b && !b;

        if (targetType == typeof(Visibility))
            return inverted ? Visibility.Visible : Visibility.Collapsed;

        return inverted;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is Visibility visibility)
            return visibility != Visibility.Visible;

        if (value is bool b)
            return !b;

        return false;
    }
}
