namespace SpellingDrill.Services;

public class SessionService
{
    private readonly DatabaseService _db;

    public SessionService(DatabaseService db)
    {
        _db = db;
    }

    public string? ActiveSessionId { get; private set; }
    public string? Today { get; private set; }

    /// <summary>
    /// Start a new session or resume today's existing session (§8.1).
    /// Also cleans up stale sessions from prior days.
    /// </summary>
    public DrillQueueService StartOrResumeSession()
    {
        Today = SrsService.TodayString();

        // Clean up old sessions (prior to today)
        _db.DeleteOldSessions(Today);

        // Check if today's session already exists
        string? existingId = _db.FindSessionIdForDate(Today);

        DrillQueueService queue;
        if (existingId is not null)
        {
            // Resume
            ActiveSessionId = existingId;
            queue = new DrillQueueService(_db, existingId, Today);
            queue.RestoreFromSession();
        }
        else
        {
            // New session
            ActiveSessionId = Guid.NewGuid().ToString("N");
            queue = new DrillQueueService(_db, ActiveSessionId, Today);
            queue.BuildInitialQueue();
        }

        return queue;
    }
}
