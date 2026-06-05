namespace SpellingDrill.Models;

public class SessionState
{
    public string SessionId { get; set; } = "";
    public string SessionDate { get; set; } = "";
    public string WordId { get; set; } = "";
    public int HadWrongToday { get; set; }
    public int CleanCorrectStreakToday { get; set; }
    public int PostErrorCorrectCount { get; set; }
    public int TimesShownToday { get; set; }
    public int IsCompletedToday { get; set; }
    public int CurrentMaskSeed { get; set; }
    public int QueuePosition { get; set; }
    public string CreatedAt { get; set; } = "";
}
