using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;

using static SpellingDrill.Services.DiffKind;

namespace SpellingDrill.Converters;

/// <summary>
/// Converts a List&lt;DiffChar&gt; into a collection of Run elements for display.
/// Used as an IValueConverter bound to an ItemsControl or via MultiBinding.
/// Alternatively, use a method to build InlineCollection.
/// </summary>
public class DiffToInlinesConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not IReadOnlyList<Services.DiffChar> diffChars || diffChars.Count == 0)
            return null;

        var paragraph = new Paragraph();
        paragraph.Inlines.AddRange(BuildRuns(diffChars));
        return new FlowDocument(paragraph);
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();

    /// <summary>
    /// Build Run elements for a diff line. Public so ViewModels can call directly.
    /// </summary>
    public static List<Run> BuildRuns(IReadOnlyList<Services.DiffChar> diffChars)
    {
        var runs = new List<Run>();

        foreach (var dc in diffChars)
        {
            var run = new Run(dc.Char.ToString());

            switch (dc.Kind)
            {
                case Match:
                    run.Foreground = TryGetBrush("Foreground");
                    break;
                case Error:
                    run.Foreground = TryGetBrush("DiffErrorChar");
                    run.Background = TryGetBrush("DiffErrorBg");
                    break;
                case CorrectRef:
                    run.Foreground = TryGetBrush("DiffCorrectChar");
                    break;
                case Missing:
                    run.Foreground = TryGetBrush("DiffMissingChar");
                    run.TextDecorations = TextDecorations.Underline;
                    break;
                case Extra:
                    run.Foreground = TryGetBrush("DiffErrorChar");
                    run.Background = TryGetBrush("DiffErrorBg");
                    break;
            }

            // Add a space after each char for readability
            runs.Add(run);
            runs.Add(new Run(" ") { Foreground = TryGetBrush("Foreground") });
        }

        return runs;
    }

    private static Brush TryGetBrush(string key)
    {
        if (Application.Current?.TryFindResource(key) is Brush brush)
            return brush;
        return new SolidColorBrush(Colors.Gray);
    }
}
