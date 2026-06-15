namespace SpellingDrill.Services;

public class SessionService
{
    private readonly DatabaseService _db;
    private readonly UserSettingsService _settings;

    public SessionService(DatabaseService db, UserSettingsService settings)
    {
        _db = db;
        _settings = settings;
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
        var preference = _settings.QueueOrderPreference;

        DrillQueueService queue;
        if (existingId is not null)
        {
            // Resume
            ActiveSessionId = existingId;
            queue = new DrillQueueService(_db, existingId, Today, preference);
            queue.RestoreFromSession();
        }
        else
        {
            // New session
            ActiveSessionId = Guid.NewGuid().ToString("N");
            queue = new DrillQueueService(_db, ActiveSessionId, Today, preference);
            queue.BuildInitialQueue();
        }

        return queue;
    }

    public void ReorderTodayUnseenPendingQueue(QueueOrderPreference preference)
    {
        var today = SrsService.TodayString();
        var sessionId = _db.FindSessionIdForDate(today);
        if (sessionId is null)
            return;

        _db.ReorderUnseenPendingSessionStates(sessionId, today, preference);
    }
}
