namespace SpellingDrill.Services;

public class MaskService
{
    /// <summary>
    /// Generate a masked display template for a normalized word.
    /// Returns (displayString, list-of-visible-bools, level).
    /// displayString example: "e _ _ _ r _ _ _ _ _ t (11)"
    /// </summary>
    public static MaskResult GenerateMask(string normalizedWord, int level, int seed)
    {
        int len = normalizedWord.Length;
        if (len == 0) return new MaskResult("(0)", Array.Empty<bool>(), level);

        int keep = level switch
        {
            0 => len <= 4 ? 1 : Math.Max(2, (int)Math.Floor(len * 0.4)),
            1 => len <= 2 ? 1 : 2,
            2 => 1,
            _ => len <= 4 ? 1 : Math.Max(2, (int)Math.Floor(len * 0.4)),
        };

        // Deterministically select 'keep' indices via seeded random
        var rng = new Random(seed);
        var indices = Enumerable.Range(0, len).OrderBy(_ => rng.Next()).Take(keep).ToHashSet();

        var visible = new bool[len];
        for (int i = 0; i < len; i++) visible[i] = indices.Contains(i);

        // Build display string
        var chars = new List<string>();
        for (int i = 0; i < len; i++)
        {
            if (visible[i])
                chars.Add(normalizedWord[i].ToString());
            else
                chars.Add("_");
        }
        string display = string.Join(" ", chars) + $" ({len})";

        return new MaskResult(display, visible, level);
    }
}

public record MaskResult(string DisplayText, bool[] VisiblePositions, int Level);
