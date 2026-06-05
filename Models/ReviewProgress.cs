namespace SpellingDrill.Models;

public class ReviewProgress
{
    public string WordId { get; set; } = "";
    public int IntervalDays { get; set; }
    public string DueDate { get; set; } = "";
    public int Priority { get; set; }  // 0=normal, 1=high
    public string? LastResult { get; set; }  // 'correct' | 'wrong'
    public string? LastReviewedAt { get; set; }
    public int TotalReviews { get; set; }
    public int TotalCorrect { get; set; }
    public int TotalWrong { get; set; }
}
