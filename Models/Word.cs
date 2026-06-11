namespace SpellingDrill.Models;

public class Word
{
    public string Id { get; set; } = "";
    public string WordText { get; set; } = "";
    public string Hint { get; set; } = "";
    public string NormalizedWord { get; set; } = "";
    public bool IsArchived { get; set; }
    public string CreatedAt { get; set; } = "";
    public string UpdatedAt { get; set; } = "";
}
