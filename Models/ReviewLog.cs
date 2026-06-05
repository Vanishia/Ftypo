namespace SpellingDrill.Models;

public class ReviewLog
{
    public long Id { get; set; }
    public string WordId { get; set; } = "";
    public string SessionId { get; set; } = "";
    public string ReviewedAt { get; set; } = "";
    public int ShownMaskLevel { get; set; }
    public string Result { get; set; } = "";  // 'correct' | 'wrong'
    public string? UserInput { get; set; }
    public string? NormalizedInput { get; set; }
}
