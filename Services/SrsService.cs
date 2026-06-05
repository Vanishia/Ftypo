namespace SpellingDrill.Services;

public class SrsService
{
    /// <summary>
    /// Update review_progress based on whether the word had any wrong answer today (§5.5).
    /// Called exactly once when the word is completed for the day.
    /// </summary>
    public static (int intervalDays, string dueDate, int priority, string lastResult) CalculateUpdate(
        int currentInterval,
        bool hadWrongToday,
        string today)
    {
        int interval;
        int priority;
        string lastResult;

        if (!hadWrongToday)
        {
            interval = Math.Max(1, currentInterval * 2);
            if (interval > 30) interval = 30;
            priority = 0;
            lastResult = "correct";
        }
        else
        {
            interval = 1;
            priority = 1;
            lastResult = "wrong";
        }

        string dueDate = AddDays(today, interval);
        return (interval, dueDate, priority, lastResult);
    }

    public static string TodayString() => DateTime.Today.ToString("yyyy-MM-dd");

    private static string AddDays(string dateStr, int days)
    {
        if (DateTime.TryParse(dateStr, out var dt))
            return dt.AddDays(days).ToString("yyyy-MM-dd");
        return DateTime.Today.AddDays(days).ToString("yyyy-MM-dd");
    }
}
