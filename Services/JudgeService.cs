using System.Text.RegularExpressions;

namespace SpellingDrill.Services;

public class JudgeService
{
    /// <summary>
    /// Normalize a string: lowercase + remove all whitespace including full-width space \u3000.
    /// </summary>
    public static string Normalize(string input)
    {
        if (string.IsNullOrEmpty(input)) return "";
        // Remove all whitespace chars (\s covers space, tab, newline, etc.)
        // plus full-width space U+3000
        var noSpaces = Regex.Replace(input, @"\s|\u3000", "");
        return noSpaces.ToLowerInvariant();
    }

    /// <summary>
    /// Judge: true if normalized input equals normalized answer.
    /// </summary>
    public static bool Judge(string normalizedInput, string normalizedAnswer)
    {
        return normalizedInput == normalizedAnswer;
    }

    /// <summary>
    /// Diff two normalized strings character-by-character (§5.6).
    /// Returns two lists of (char, DiffKind) for display.
    /// </summary>
    public static (List<DiffChar> inputLine, List<DiffChar> answerLine) Diff(
        string normInput, string normAnswer)
    {
        var inputLine = new List<DiffChar>();
        var answerLine = new List<DiffChar>();

        int maxLen = Math.Max(normInput.Length, normAnswer.Length);

        for (int i = 0; i < maxLen; i++)
        {
            if (i >= normInput.Length)
            {
                // user input shorter — missing chars
                answerLine.Add(new DiffChar(normAnswer[i], DiffKind.Missing));
                inputLine.Add(new DiffChar(' ', DiffKind.Missing)); // placeholder
            }
            else if (i >= normAnswer.Length)
            {
                // user input longer — extra chars
                inputLine.Add(new DiffChar(normInput[i], DiffKind.Extra));
                answerLine.Add(new DiffChar(' ', DiffKind.Extra)); // placeholder
            }
            else if (normInput[i] != normAnswer[i])
            {
                // mismatch
                inputLine.Add(new DiffChar(normInput[i], DiffKind.Error));
                answerLine.Add(new DiffChar(normAnswer[i], DiffKind.CorrectRef));
            }
            else
            {
                // match
                inputLine.Add(new DiffChar(normInput[i], DiffKind.Match));
                answerLine.Add(new DiffChar(normAnswer[i], DiffKind.Match));
            }
        }

        return (inputLine, answerLine);
    }
}

public enum DiffKind
{
    Match,       // characters match
    Error,       // user typed wrong char
    CorrectRef,  // the correct char the user should have typed
    Missing,     // user didn't type enough chars
    Extra,       // user typed extra chars
}

public readonly record struct DiffChar(char Char, DiffKind Kind);
