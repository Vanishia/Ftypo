using Microsoft.Data.Sqlite;
using SpellingDrill.Models;

namespace SpellingDrill.Services;

public class DatabaseService
{
    private readonly string _connectionString;

    public DatabaseService(string dbPath)
    {
        _connectionString = $"Data Source={dbPath}";
    }

    // ── Initialization & Migration ──────────────────────────────────────────

    public void Initialize()
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        // Create schema-version meta table
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            CREATE TABLE IF NOT EXISTS meta (
                key   TEXT PRIMARY KEY,
                value TEXT NOT NULL
            );
            INSERT OR IGNORE INTO meta (key, value) VALUES ('schema_version', '1');
        ";
        cmd.ExecuteNonQuery();

        // Run create-tables (version 1)
        CreateTablesV1(conn);

        // Future migration loop
        int currentVersion = GetSchemaVersion(conn);
        if (currentVersion < 2) { MigrateV2(conn); SetSchemaVersion(conn, 2); }
        if (currentVersion < 3) { MigrateV3(conn); SetSchemaVersion(conn, 3); }
        // if (currentVersion < 3) { MigrateV3(conn); SetSchemaVersion(conn, 3); }
    }

    private int GetSchemaVersion(SqliteConnection conn)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT value FROM meta WHERE key = 'schema_version'";
        var result = cmd.ExecuteScalar();
        return result is string s && int.TryParse(s, out var v) ? v : 1;
    }

    private void SetSchemaVersion(SqliteConnection conn, int version)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "INSERT OR REPLACE INTO meta (key, value) VALUES ('schema_version', @v)";
        cmd.Parameters.AddWithValue("@v", version.ToString());
        cmd.ExecuteNonQuery();
    }

    public string? GetMetaValue(string key)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT value FROM meta WHERE key = @key";
        cmd.Parameters.AddWithValue("@key", key);
        return cmd.ExecuteScalar() as string;
    }

    public void SetMetaValue(string key, string value)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "INSERT OR REPLACE INTO meta (key, value) VALUES (@key, @value)";
        cmd.Parameters.AddWithValue("@key", key);
        cmd.Parameters.AddWithValue("@value", value);
        cmd.ExecuteNonQuery();
    }

    // ── V1 schema ────────────────────────────────────────────────────────────

    private static void CreateTablesV1(SqliteConnection conn)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            CREATE TABLE IF NOT EXISTS words (
                id              TEXT PRIMARY KEY,
                word            TEXT NOT NULL,
                hint            TEXT NOT NULL,
                normalized_word TEXT NOT NULL,
                is_archived     INTEGER NOT NULL DEFAULT 0,
                created_at      TEXT NOT NULL,
                updated_at      TEXT NOT NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS idx_words_normalized ON words(normalized_word);

            CREATE TABLE IF NOT EXISTS review_progress (
                word_id        TEXT PRIMARY KEY REFERENCES words(id),
                interval_days  INTEGER NOT NULL DEFAULT 0,
                due_date       TEXT NOT NULL,
                priority       INTEGER NOT NULL DEFAULT 0,
                last_result    TEXT,
                last_reviewed_at TEXT,
                total_reviews  INTEGER NOT NULL DEFAULT 0,
                total_correct  INTEGER NOT NULL DEFAULT 0,
                total_wrong    INTEGER NOT NULL DEFAULT 0
            );

            CREATE TABLE IF NOT EXISTS session_states (
                session_id                TEXT NOT NULL,
                session_date              TEXT NOT NULL,
                word_id                   TEXT NOT NULL REFERENCES words(id),
                had_wrong_today           INTEGER NOT NULL DEFAULT 0,
                clean_correct_streak_today INTEGER NOT NULL DEFAULT 0,
                post_error_correct_count  INTEGER NOT NULL DEFAULT 0,
                times_shown_today         INTEGER NOT NULL DEFAULT 0,
                is_completed_today        INTEGER NOT NULL DEFAULT 0,
                current_mask_seed         INTEGER NOT NULL DEFAULT 0,
                queue_position            INTEGER NOT NULL DEFAULT 0,
                created_at                TEXT NOT NULL,
                PRIMARY KEY (session_id, word_id)
            );

            CREATE TABLE IF NOT EXISTS review_logs (
                id                INTEGER PRIMARY KEY AUTOINCREMENT,
                word_id           TEXT NOT NULL REFERENCES words(id),
                session_id        TEXT NOT NULL,
                reviewed_at       TEXT NOT NULL,
                shown_mask_level  INTEGER NOT NULL,
                result            TEXT NOT NULL,
                user_input        TEXT,
                normalized_input  TEXT
            );
        ";
        cmd.ExecuteNonQuery();
    }

    private static void MigrateV2(SqliteConnection conn)
    {
        // Reserved for future schema changes (e.g. adding columns, indexes)
    }

    private static void MigrateV3(SqliteConnection conn)
    {
        if (ColumnExists(conn, "words", "is_archived"))
            return;

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "ALTER TABLE words ADD COLUMN is_archived INTEGER NOT NULL DEFAULT 0";
        cmd.ExecuteNonQuery();
    }

    private static bool ColumnExists(SqliteConnection conn, string tableName, string columnName)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $"PRAGMA table_info({tableName})";
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            if (string.Equals(reader.GetString(1), columnName, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    // ── Word CRUD ────────────────────────────────────────────────────────────

    public void InsertWord(Word w)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            INSERT INTO words (id, word, hint, normalized_word, is_archived, created_at, updated_at)
            VALUES (@id, @word, @hint, @nw, @ia, @ca, @ua)";
        cmd.Parameters.AddWithValue("@id", w.Id);
        cmd.Parameters.AddWithValue("@word", w.WordText);
        cmd.Parameters.AddWithValue("@hint", w.Hint);
        cmd.Parameters.AddWithValue("@nw", w.NormalizedWord);
        cmd.Parameters.AddWithValue("@ia", w.IsArchived);
        cmd.Parameters.AddWithValue("@ca", w.CreatedAt);
        cmd.Parameters.AddWithValue("@ua", w.UpdatedAt);
        cmd.ExecuteNonQuery();
    }

    public void UpdateWord(Word w)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            UPDATE words
            SET word = @word, hint = @hint, normalized_word = @nw, is_archived = @ia, updated_at = @ua
            WHERE id = @id";
        cmd.Parameters.AddWithValue("@word", w.WordText);
        cmd.Parameters.AddWithValue("@hint", w.Hint);
        cmd.Parameters.AddWithValue("@nw", w.NormalizedWord);
        cmd.Parameters.AddWithValue("@ia", w.IsArchived);
        cmd.Parameters.AddWithValue("@ua", w.UpdatedAt);
        cmd.Parameters.AddWithValue("@id", w.Id);
        cmd.ExecuteNonQuery();
    }

    public Word? GetWordById(string id)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT * FROM words WHERE id = @id";
        cmd.Parameters.AddWithValue("@id", id);
        using var reader = cmd.ExecuteReader();
        return reader.Read() ? ReadWord(reader) : null;
    }

    public Word? GetWordByNormalized(string normalized)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT * FROM words WHERE normalized_word = @nw";
        cmd.Parameters.AddWithValue("@nw", normalized);
        using var reader = cmd.ExecuteReader();
        return reader.Read() ? ReadWord(reader) : null;
    }

    public List<Word> GetAllWords()
    {
        var list = new List<Word>();
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT * FROM words";
        using var reader = cmd.ExecuteReader();
        while (reader.Read()) list.Add(ReadWord(reader));
        return list;
    }

    public int GetTotalWordCount()
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM words";
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    private static Word ReadWord(SqliteDataReader r) => new()
    {
        Id = r.GetString(r.GetOrdinal("id")),
        WordText = r.GetString(r.GetOrdinal("word")),
        Hint = r.GetString(r.GetOrdinal("hint")),
        NormalizedWord = r.GetString(r.GetOrdinal("normalized_word")),
        IsArchived = Convert.ToInt32(r.GetValue(r.GetOrdinal("is_archived"))) != 0,
        CreatedAt = r.GetString(r.GetOrdinal("created_at")),
        UpdatedAt = r.GetString(r.GetOrdinal("updated_at")),
    };

    public void SetWordArchived(string wordId, bool isArchived, string today)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var tx = conn.BeginTransaction();

        using (var updateWordCmd = conn.CreateCommand())
        {
            updateWordCmd.Transaction = tx;
            updateWordCmd.CommandText = @"
                UPDATE words
                SET is_archived = @ia, updated_at = @ua
                WHERE id = @id";
            updateWordCmd.Parameters.AddWithValue("@ia", isArchived);
            updateWordCmd.Parameters.AddWithValue("@ua", DateTime.Now.ToString("O"));
            updateWordCmd.Parameters.AddWithValue("@id", wordId);
            updateWordCmd.ExecuteNonQuery();
        }

        using (var deleteStatesCmd = conn.CreateCommand())
        {
            deleteStatesCmd.Transaction = tx;
            deleteStatesCmd.CommandText = "DELETE FROM session_states WHERE word_id = @wid";
            deleteStatesCmd.Parameters.AddWithValue("@wid", wordId);
            deleteStatesCmd.ExecuteNonQuery();
        }

        if (!isArchived)
        {
            using var restoreProgressCmd = conn.CreateCommand();
            restoreProgressCmd.Transaction = tx;
            restoreProgressCmd.CommandText = @"
                UPDATE review_progress
                SET due_date = @today, priority = 0
                WHERE word_id = @wid";
            restoreProgressCmd.Parameters.AddWithValue("@today", today);
            restoreProgressCmd.Parameters.AddWithValue("@wid", wordId);
            restoreProgressCmd.ExecuteNonQuery();
        }

        tx.Commit();
    }

    // ── ReviewProgress CRUD ──────────────────────────────────────────────────

    public void UpsertReviewProgress(ReviewProgress rp)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            INSERT INTO review_progress (word_id, interval_days, due_date, priority, last_result, last_reviewed_at, total_reviews, total_correct, total_wrong)
            VALUES (@wid, @id, @dd, @p, @lr, @lra, @tr, @tc, @tw)
            ON CONFLICT(word_id) DO UPDATE SET
                interval_days = excluded.interval_days,
                due_date = excluded.due_date,
                priority = excluded.priority,
                last_result = excluded.last_result,
                last_reviewed_at = excluded.last_reviewed_at,
                total_reviews = excluded.total_reviews,
                total_correct = excluded.total_correct,
                total_wrong = excluded.total_wrong";
        cmd.Parameters.AddWithValue("@wid", rp.WordId);
        cmd.Parameters.AddWithValue("@id", rp.IntervalDays);
        cmd.Parameters.AddWithValue("@dd", rp.DueDate);
        cmd.Parameters.AddWithValue("@p", rp.Priority);
        cmd.Parameters.AddWithValue("@lr", (object?)rp.LastResult ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@lra", (object?)rp.LastReviewedAt ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@tr", rp.TotalReviews);
        cmd.Parameters.AddWithValue("@tc", rp.TotalCorrect);
        cmd.Parameters.AddWithValue("@tw", rp.TotalWrong);
        cmd.ExecuteNonQuery();
    }

    public ReviewProgress? GetReviewProgress(string wordId)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT * FROM review_progress WHERE word_id = @wid";
        cmd.Parameters.AddWithValue("@wid", wordId);
        using var reader = cmd.ExecuteReader();
        return reader.Read() ? ReadReviewProgress(reader) : null;
    }

    private static ReviewProgress ReadReviewProgress(SqliteDataReader r) => new()
    {
        WordId = r.GetString(0),
        IntervalDays = r.GetInt32(1),
        DueDate = r.GetString(2),
        Priority = r.GetInt32(3),
        LastResult = r.IsDBNull(4) ? null : r.GetString(4),
        LastReviewedAt = r.IsDBNull(5) ? null : r.GetString(5),
        TotalReviews = r.GetInt32(6),
        TotalCorrect = r.GetInt32(7),
        TotalWrong = r.GetInt32(8),
    };

    // ── Queue query (§5.7) ───────────────────────────────────────────────────

    /// <summary>
    /// Returns words + review_progress joined, ordered by the §5.7 priority,
    /// excluding those already completed in today's session.
    /// </summary>
    public List<(Word Word, ReviewProgress Progress)> GetDueWordsForToday(
        string today,
        string? currentSessionId,
        QueueOrderPreference preference)
    {
        var list = new List<(Word, ReviewProgress)>();
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();

        string excludeClause = currentSessionId is not null
            ? @"AND w.id NOT IN (
                  SELECT word_id FROM session_states
                  WHERE session_date = @today AND is_completed_today = 1
              )"
            : "";

        string orderGroupSql = preference == QueueOrderPreference.NewFirst
            ? "CASE WHEN rp.total_reviews = 0 THEN 0 ELSE 1 END"
            : "CASE WHEN rp.total_reviews > 0 THEN 0 ELSE 1 END";

        cmd.CommandText = $@"
            SELECT w.*, rp.*
            FROM words w
            JOIN review_progress rp ON w.id = rp.word_id
            WHERE w.is_archived = 0
              AND rp.due_date <= @today
              {excludeClause}
            ORDER BY
                {orderGroupSql},
                rp.priority DESC,
                rp.due_date ASC,
                w.created_at ASC,
                w.word COLLATE NOCASE ASC";

        cmd.Parameters.AddWithValue("@today", today);

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var word = ReadWord(reader);
            // review_progress columns start at offset 7 (after words' 7 columns)
            var rp = new ReviewProgress
            {
                WordId = reader.GetString(7),
                IntervalDays = reader.GetInt32(8),
                DueDate = reader.GetString(9),
                Priority = reader.GetInt32(10),
                LastResult = reader.IsDBNull(11) ? null : reader.GetString(11),
                LastReviewedAt = reader.IsDBNull(12) ? null : reader.GetString(12),
                TotalReviews = reader.GetInt32(13),
                TotalCorrect = reader.GetInt32(14),
                TotalWrong = reader.GetInt32(15),
            };
            list.Add((word, rp));
        }

        return list;
    }

    public void ReorderUnseenPendingSessionStates(
        string sessionId,
        string today,
        QueueOrderPreference preference)
    {
        var entries = new List<PendingQueueEntry>();
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using (var selectCmd = conn.CreateCommand())
        {
            selectCmd.CommandText = @"
                SELECT ss.word_id, ss.queue_position, rp.total_reviews, rp.priority,
                       rp.due_date, w.created_at, w.word
                FROM session_states ss
                JOIN review_progress rp ON ss.word_id = rp.word_id
                JOIN words w ON ss.word_id = w.id
                WHERE ss.session_id = @sid
                  AND ss.session_date = @today
                  AND ss.is_completed_today = 0
                  AND ss.times_shown_today = 0
                  AND ss.had_wrong_today = 0
                  AND w.is_archived = 0
                ORDER BY ss.queue_position ASC";
            selectCmd.Parameters.AddWithValue("@sid", sessionId);
            selectCmd.Parameters.AddWithValue("@today", today);

            using var reader = selectCmd.ExecuteReader();
            while (reader.Read())
            {
                entries.Add(new PendingQueueEntry(
                    reader.GetString(0),
                    reader.GetInt32(1),
                    reader.GetInt32(2),
                    reader.GetInt32(3),
                    reader.GetString(4),
                    reader.GetString(5),
                    reader.GetString(6)));
            }
        }

        if (entries.Count <= 1)
            return;

        var targetPositions = entries
            .Select(e => e.QueuePosition)
            .Order()
            .ToList();

        var sortedEntries = SortPendingQueueEntries(entries, preference).ToList();

        using var tx = conn.BeginTransaction();
        for (int i = 0; i < sortedEntries.Count; i++)
        {
            using var updateCmd = conn.CreateCommand();
            updateCmd.Transaction = tx;
            updateCmd.CommandText = @"
                UPDATE session_states
                SET queue_position = @qp
                WHERE session_id = @sid AND word_id = @wid";
            updateCmd.Parameters.AddWithValue("@qp", targetPositions[i]);
            updateCmd.Parameters.AddWithValue("@sid", sessionId);
            updateCmd.Parameters.AddWithValue("@wid", sortedEntries[i].WordId);
            updateCmd.ExecuteNonQuery();
        }

        tx.Commit();
    }

    public List<(Word Word, ReviewProgress Progress)> GetAllWordsWithProgress(bool includeArchived)
    {
        var list = new List<(Word, ReviewProgress)>();
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            SELECT w.*, rp.*
            FROM words w
            JOIN review_progress rp ON w.id = rp.word_id
            WHERE @includeArchived = 1 OR w.is_archived = 0
            ORDER BY
                w.created_at DESC,
                w.word COLLATE NOCASE ASC";
        cmd.Parameters.AddWithValue("@includeArchived", includeArchived ? 1 : 0);

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var word = ReadWord(reader);
            var rp = new ReviewProgress
            {
                WordId = reader.GetString(7),
                IntervalDays = reader.GetInt32(8),
                DueDate = reader.GetString(9),
                Priority = reader.GetInt32(10),
                LastResult = reader.IsDBNull(11) ? null : reader.GetString(11),
                LastReviewedAt = reader.IsDBNull(12) ? null : reader.GetString(12),
                TotalReviews = reader.GetInt32(13),
                TotalCorrect = reader.GetInt32(14),
                TotalWrong = reader.GetInt32(15),
            };
            list.Add((word, rp));
        }

        return list;
    }

    public (int TotalCount, int ActiveCount, int ArchivedCount, int DueTodayCount) GetWordListSummary(string today)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            SELECT
                COUNT(*) AS total_count,
                SUM(CASE WHEN w.is_archived = 0 THEN 1 ELSE 0 END) AS active_count,
                SUM(CASE WHEN w.is_archived = 1 THEN 1 ELSE 0 END) AS archived_count,
                SUM(CASE WHEN w.is_archived = 0 AND rp.due_date <= @today THEN 1 ELSE 0 END) AS due_today_count
            FROM words w
            JOIN review_progress rp ON w.id = rp.word_id";
        cmd.Parameters.AddWithValue("@today", today);

        using var reader = cmd.ExecuteReader();
        if (!reader.Read())
            return (0, 0, 0, 0);

        return (
            ReadAggregateInt(reader, 0),
            ReadAggregateInt(reader, 1),
            ReadAggregateInt(reader, 2),
            ReadAggregateInt(reader, 3));
    }

    private static int ReadAggregateInt(SqliteDataReader reader, int ordinal)
    {
        return reader.IsDBNull(ordinal) ? 0 : Convert.ToInt32(reader.GetValue(ordinal));
    }

    // ── SessionState CRUD ────────────────────────────────────────────────────

    public void InsertSessionState(SessionState ss)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            INSERT INTO session_states
                (session_id, session_date, word_id, had_wrong_today, clean_correct_streak_today,
                 post_error_correct_count, times_shown_today, is_completed_today,
                 current_mask_seed, queue_position, created_at)
            VALUES
                (@sid, @sd, @wid, @hwt, @ccs, @pec, @tst, @ict, @cms, @qp, @ca)";
        cmd.Parameters.AddWithValue("@sid", ss.SessionId);
        cmd.Parameters.AddWithValue("@sd", ss.SessionDate);
        cmd.Parameters.AddWithValue("@wid", ss.WordId);
        cmd.Parameters.AddWithValue("@hwt", ss.HadWrongToday);
        cmd.Parameters.AddWithValue("@ccs", ss.CleanCorrectStreakToday);
        cmd.Parameters.AddWithValue("@pec", ss.PostErrorCorrectCount);
        cmd.Parameters.AddWithValue("@tst", ss.TimesShownToday);
        cmd.Parameters.AddWithValue("@ict", ss.IsCompletedToday);
        cmd.Parameters.AddWithValue("@cms", ss.CurrentMaskSeed);
        cmd.Parameters.AddWithValue("@qp", ss.QueuePosition);
        cmd.Parameters.AddWithValue("@ca", ss.CreatedAt);
        cmd.ExecuteNonQuery();
    }

    public void UpdateSessionState(SessionState ss)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            UPDATE session_states
            SET had_wrong_today = @hwt,
                clean_correct_streak_today = @ccs,
                post_error_correct_count = @pec,
                times_shown_today = @tst,
                is_completed_today = @ict,
                current_mask_seed = @cms,
                queue_position = @qp
            WHERE session_id = @sid AND word_id = @wid";
        cmd.Parameters.AddWithValue("@hwt", ss.HadWrongToday);
        cmd.Parameters.AddWithValue("@ccs", ss.CleanCorrectStreakToday);
        cmd.Parameters.AddWithValue("@pec", ss.PostErrorCorrectCount);
        cmd.Parameters.AddWithValue("@tst", ss.TimesShownToday);
        cmd.Parameters.AddWithValue("@ict", ss.IsCompletedToday);
        cmd.Parameters.AddWithValue("@cms", ss.CurrentMaskSeed);
        cmd.Parameters.AddWithValue("@qp", ss.QueuePosition);
        cmd.Parameters.AddWithValue("@sid", ss.SessionId);
        cmd.Parameters.AddWithValue("@wid", ss.WordId);
        cmd.ExecuteNonQuery();
    }

    /// <summary>Update just the queue_position for a batch of words (after insert/move).</summary>
    public void UpdateQueuePosition(string sessionId, string wordId, int position)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE session_states SET queue_position = @qp WHERE session_id = @sid AND word_id = @wid";
        cmd.Parameters.AddWithValue("@qp", position);
        cmd.Parameters.AddWithValue("@sid", sessionId);
        cmd.Parameters.AddWithValue("@wid", wordId);
        cmd.ExecuteNonQuery();
    }

    public List<SessionState> GetSessionStates(string sessionId, string? sessionDate = null)
    {
        var list = new List<SessionState>();
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();

        if (sessionDate is not null)
        {
            cmd.CommandText = "SELECT * FROM session_states WHERE session_id = @sid AND session_date = @sd ORDER BY queue_position";
            cmd.Parameters.AddWithValue("@sd", sessionDate);
        }
        else
        {
            cmd.CommandText = "SELECT * FROM session_states WHERE session_id = @sid ORDER BY queue_position";
        }
        cmd.Parameters.AddWithValue("@sid", sessionId);

        using var reader = cmd.ExecuteReader();
        while (reader.Read()) list.Add(ReadSessionState(reader));
        return list;
    }

    /// <summary>Check if a session exists for the given date.</summary>
    public string? FindSessionIdForDate(string date)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT session_id FROM session_states WHERE session_date = @sd LIMIT 1";
        cmd.Parameters.AddWithValue("@sd", date);
        var result = cmd.ExecuteScalar();
        return result as string;
    }

    /// <summary>Delete all session states for sessions older than the given date.</summary>
    public void DeleteOldSessions(string beforeDate)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM session_states WHERE session_date < @bd";
        cmd.Parameters.AddWithValue("@bd", beforeDate);
        cmd.ExecuteNonQuery();
    }

    public void DeleteSessionState(string sessionId, string wordId)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM session_states WHERE session_id = @sid AND word_id = @wid";
        cmd.Parameters.AddWithValue("@sid", sessionId);
        cmd.Parameters.AddWithValue("@wid", wordId);
        cmd.ExecuteNonQuery();
    }

    private static SessionState ReadSessionState(SqliteDataReader r) => new()
    {
        SessionId = r.GetString(0),
        SessionDate = r.GetString(1),
        WordId = r.GetString(2),
        HadWrongToday = r.GetInt32(3),
        CleanCorrectStreakToday = r.GetInt32(4),
        PostErrorCorrectCount = r.GetInt32(5),
        TimesShownToday = r.GetInt32(6),
        IsCompletedToday = r.GetInt32(7),
        CurrentMaskSeed = r.GetInt32(8),
        QueuePosition = r.GetInt32(9),
        CreatedAt = r.GetString(10),
    };

    private static IEnumerable<PendingQueueEntry> SortPendingQueueEntries(
        IEnumerable<PendingQueueEntry> entries,
        QueueOrderPreference preference)
    {
        return entries
            .OrderBy(e => GetQueueOrderGroup(e.TotalReviews, preference))
            .ThenByDescending(e => e.Priority)
            .ThenBy(e => e.DueDate, StringComparer.Ordinal)
            .ThenBy(e => e.CreatedAt, StringComparer.Ordinal)
            .ThenBy(e => e.WordText, StringComparer.OrdinalIgnoreCase)
            .ThenBy(e => e.QueuePosition);
    }

    private static int GetQueueOrderGroup(int totalReviews, QueueOrderPreference preference)
    {
        bool isNewWord = totalReviews == 0;
        if (preference == QueueOrderPreference.NewFirst)
            return isNewWord ? 0 : 1;
        return isNewWord ? 1 : 0;
    }

    private sealed record PendingQueueEntry(
        string WordId,
        int QueuePosition,
        int TotalReviews,
        int Priority,
        string DueDate,
        string CreatedAt,
        string WordText);

    // ── ReviewLog ────────────────────────────────────────────────────────────

    public void InsertReviewLog(ReviewLog log)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            INSERT INTO review_logs (word_id, session_id, reviewed_at, shown_mask_level, result, user_input, normalized_input)
            VALUES (@wid, @sid, @ra, @sml, @res, @ui, @ni)";
        cmd.Parameters.AddWithValue("@wid", log.WordId);
        cmd.Parameters.AddWithValue("@sid", log.SessionId);
        cmd.Parameters.AddWithValue("@ra", log.ReviewedAt);
        cmd.Parameters.AddWithValue("@sml", log.ShownMaskLevel);
        cmd.Parameters.AddWithValue("@res", log.Result);
        cmd.Parameters.AddWithValue("@ui", (object?)log.UserInput ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@ni", (object?)log.NormalizedInput ?? DBNull.Value);
        cmd.ExecuteNonQuery();
    }
}
