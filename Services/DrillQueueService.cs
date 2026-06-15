using SpellingDrill.Models;

namespace SpellingDrill.Services;

/// <summary>
/// Single-queue + index-insertion model (§5.4).
/// All state mutations are persisted immediately via DatabaseService.
/// </summary>
public class DrillQueueService
{
    private readonly DatabaseService _db;
    private readonly string _sessionId;
    private readonly string _today;
    private readonly QueueOrderPreference _orderPreference;

    private List<QueueEntry> _queue = new();
    private int _currentIndex = 0;
    private int _initialQueueSize = 0;
    private bool _currentEntryWasReinserted;
    private readonly Random _rng = new();

    public DrillQueueService(
        DatabaseService db,
        string sessionId,
        string today,
        QueueOrderPreference orderPreference)
    {
        _db = db;
        _sessionId = sessionId;
        _today = today;
        _orderPreference = orderPreference;
    }

    // ── Properties for ViewModel ─────────────────────────────────────────────

    public int CurrentIndex => _currentIndex;
    public int QueueCount => _queue.Count;
    public int InitialQueueSize => _initialQueueSize;

    public int CompletedCount => _queue.Count(e => e.State.IsCompletedToday == 1);
    public int RetryingCount => _queue.Count(e => e.State.IsCompletedToday == 0 && e.State.HadWrongToday == 1);
    public int PendingCount => _queue.Count(e => e.State.IsCompletedToday == 0 && e.State.HadWrongToday == 0);

    public bool IsFinished => _currentIndex >= _queue.Count;

    // ── Initialization ───────────────────────────────────────────────────────

    /// <summary>
    /// Build initial queue from DB. Used on new session creation.
    /// </summary>
    public void BuildInitialQueue()
    {
        var dueWords = _db.GetDueWordsForToday(_today, null, _orderPreference);
        _queue = new List<QueueEntry>(dueWords.Count);
        _initialQueueSize = dueWords.Count;

        for (int i = 0; i < dueWords.Count; i++)
        {
            var (word, rp) = dueWords[i];
            int seed = _rng.Next();
            var ss = new SessionState
            {
                SessionId = _sessionId,
                SessionDate = _today,
                WordId = word.Id,
                HadWrongToday = 0,
                CleanCorrectStreakToday = 0,
                PostErrorCorrectCount = 0,
                TimesShownToday = 0,
                IsCompletedToday = 0,
                CurrentMaskSeed = seed,
                QueuePosition = i,
                CreatedAt = DateTime.Now.ToString("O"),
            };
            _db.InsertSessionState(ss);
            _queue.Add(new QueueEntry(word, rp, ss));
        }
    }

    /// <summary>
    /// Restore queue from persisted session_states (§8.1).
    /// </summary>
    public void RestoreFromSession()
    {
        var states = _db.GetSessionStates(_sessionId, _today);
        _queue = new List<QueueEntry>(states.Count);
        var knownWordIds = new HashSet<string>(StringComparer.Ordinal);

        for (int i = 0; i < states.Count; i++)
        {
            var ss = states[i];
            var word = _db.GetWordById(ss.WordId);
            var rp = _db.GetReviewProgress(ss.WordId);
            if (word is null || rp is null || word.IsArchived)
            {
                _db.DeleteSessionState(_sessionId, ss.WordId);
                continue;
            }

            _queue.Add(new QueueEntry(word, rp, ss));
            knownWordIds.Add(ss.WordId);
        }

        var dueWords = _db.GetDueWordsForToday(_today, _sessionId, _orderPreference);
        for (int i = 0; i < dueWords.Count; i++)
        {
            var (word, rp) = dueWords[i];
            if (!knownWordIds.Add(word.Id))
                continue;

            var ss = new SessionState
            {
                SessionId = _sessionId,
                SessionDate = _today,
                WordId = word.Id,
                HadWrongToday = 0,
                CleanCorrectStreakToday = 0,
                PostErrorCorrectCount = 0,
                TimesShownToday = 0,
                IsCompletedToday = 0,
                CurrentMaskSeed = _rng.Next(),
                QueuePosition = _queue.Count,
                CreatedAt = DateTime.Now.ToString("O"),
            };
            _db.InsertSessionState(ss);
            _queue.Add(new QueueEntry(word, rp, ss));
        }

        RenumberPositions();
        _initialQueueSize = _queue.Count;

        // Position currentIndex at first non-completed word
        _currentIndex = 0;
        SkipCompletedEntries();
    }

    // ── Queue access ─────────────────────────────────────────────────────────

    public QueueEntry? CurrentWord
    {
        get
        {
            if (_currentIndex < _queue.Count)
                return _queue[_currentIndex];
            return null;
        }
    }

    /// <summary>
    /// Determine current mask level based on session state (§5.3 mask table).
    /// </summary>
    public int GetMaskLevel(QueueEntry entry)
    {
        var ss = entry.State;
        if (ss.HadWrongToday == 1)
            return 0; // fixed basic when had error
        return ss.CleanCorrectStreakToday switch
        {
            0 => 0,
            1 => 1,
            >= 2 => 2,
            _ => 0,
        };
    }

    // ── Answer handling ──────────────────────────────────────────────────────

    /// <summary>
    /// Process a correct answer. Returns true if the word is now completed.
    /// </summary>
    public bool ProcessCorrect(QueueEntry entry)
    {
        var ss = entry.State;
        ss.TimesShownToday++;
        ss.CleanCorrectStreakToday++;

        bool completed;

        if (ss.HadWrongToday == 0 && ss.TimesShownToday == 1)
        {
            // First showing, first correct → immediately completed (§5.3)
            completed = true;
        }
        else if (ss.HadWrongToday == 1)
        {
            ss.PostErrorCorrectCount++;
            completed = ss.PostErrorCorrectCount >= 2;
        }
        else
        {
            // Clean streak continues but not first time, not yet completed
            completed = false;
        }

        if (completed)
        {
            MarkCompleted(entry);
        }
        else
        {
            ReinsertWithNewSeed(entry);
        }

        PersistEntry(entry);
        return completed;
    }

    /// <summary>
    /// Process a wrong answer. Returns true if force-completed (>=10 shows).
    /// </summary>
    public bool ProcessWrong(QueueEntry entry)
    {
        var ss = entry.State;
        ss.TimesShownToday++;

        if (ss.HadWrongToday == 0)
        {
            ss.HadWrongToday = 1;
            ss.CleanCorrectStreakToday = 0; // reset, now fixed at level 0
        }

        bool forceCompleted = ss.TimesShownToday >= 10;
        if (forceCompleted)
        {
            MarkCompleted(entry);
        }
        else
        {
            ReinsertWithNewSeed(entry);
        }

        PersistEntry(entry);
        return forceCompleted;
    }

    /// <summary>
    /// Advance to next card after an answer.
    /// </summary>
    public void Advance()
    {
        if (_currentEntryWasReinserted)
        {
            _currentEntryWasReinserted = false;
        }
        else
        {
            _currentIndex++;
        }

        SkipCompletedEntries();
    }

    // ── Internal helpers ─────────────────────────────────────────────────────

    private void MarkCompleted(QueueEntry entry)
    {
        _currentEntryWasReinserted = false;
        if (entry.State.IsCompletedToday == 1)
            return;

        entry.State.IsCompletedToday = 1;

        // Update review_progress (§5.5) — only once
        var rp = entry.Progress;
        var (interval, dueDate, priority, lastResult) = SrsService.CalculateUpdate(
            rp.IntervalDays, entry.State.HadWrongToday == 1, _today);
        rp.IntervalDays = interval;
        rp.DueDate = dueDate;
        rp.Priority = priority;
        rp.LastResult = lastResult;
        rp.LastReviewedAt = DateTime.Now.ToString("O");
        rp.TotalReviews++;
        rp.TotalCorrect += entry.State.HadWrongToday == 1 ? entry.State.PostErrorCorrectCount : 1;
        if (entry.State.HadWrongToday == 1)
            rp.TotalWrong += entry.State.TimesShownToday - entry.State.PostErrorCorrectCount;

        _db.UpsertReviewProgress(rp);
    }

    private void ReinsertWithNewSeed(QueueEntry entry)
    {
        // Generate random offset 3~5
        int offset = _rng.Next(3, 6); // Next(3,6) → {3,4,5}
        int insertPos = Math.Min(_currentIndex + offset, _queue.Count);

        // Generate new mask seed
        entry.State.CurrentMaskSeed = _rng.Next();

        // Remove from current position (at _currentIndex) and insert at insertPos
        _queue.RemoveAt(_currentIndex);
        // Adjust insertPos if it was after the removal point
        if (insertPos > _currentIndex) insertPos--;
        _queue.Insert(insertPos, entry);

        // Don't advance _currentIndex — the next word slides into current position
        // But we DO need to renumber queue_positions
        _currentEntryWasReinserted = true;
        RenumberPositions();
    }

    private void SkipCompletedEntries()
    {
        while (_currentIndex < _queue.Count && _queue[_currentIndex].State.IsCompletedToday == 1)
            _currentIndex++;
    }

    private void RenumberPositions()
    {
        for (int i = 0; i < _queue.Count; i++)
        {
            _queue[i].State.QueuePosition = i;
            _db.UpdateQueuePosition(_sessionId, _queue[i].State.WordId, i);
        }
    }

    private void PersistEntry(QueueEntry entry)
    {
        _db.UpdateSessionState(entry.State);
    }

    public void InsertReviewLog(QueueEntry entry, int shownMaskLevel, string result, string? userInput, string? normalizedInput)
    {
        var log = new ReviewLog
        {
            WordId = entry.State.WordId,
            SessionId = _sessionId,
            ReviewedAt = DateTime.Now.ToString("O"),
            ShownMaskLevel = shownMaskLevel,
            Result = result,
            UserInput = userInput,
            NormalizedInput = normalizedInput,
        };
        _db.InsertReviewLog(log);
    }
}

public class QueueEntry
{
    public Word Word { get; }
    public ReviewProgress Progress { get; }
    public SessionState State { get; }

    public QueueEntry(Word word, ReviewProgress progress, SessionState state)
    {
        Word = word;
        Progress = progress;
        State = state;
    }
}
