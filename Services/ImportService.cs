using System.IO;
using System.Text;
using System.Text.Json;
using SpellingDrill.Models;

namespace SpellingDrill.Services;

public class ImportService
{
    private readonly DatabaseService _db;

    public ImportService(DatabaseService db)
    {
        _db = db;
    }

    public record ImportResult(int NewCount, int ConflictedCount, int SkippedCount, List<string> SkippedReasons);
    public record ConflictInfo(Word Existing, Word Incoming);
    public record ParseResult(
        bool Success,
        string? Error,
        List<Word> ValidWords,
        int SkippedCount,
        List<string> SkippedReasons);

    // ── Parse & Validate ─────────────────────────────────────────────────────

    public ParseResult ParseAndValidateJson(string filePath)
    {
        try
        {
            // UTF-8 can read both BOM and non-BOM content.
            var json = File.ReadAllText(filePath, Encoding.UTF8);
            return ParseAndValidateJsonContent(json);
        }
        catch (Exception ex)
        {
            return new ParseResult(false, $"文件编码错误，请确保文件使用 UTF-8 编码。({ex.Message})", new(), 0, new());
        }
    }

    public ParseResult ParseAndValidateJsonContent(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return new ParseResult(false, "请先粘贴 JSON 内容。", new(), 0, new());

        try
        {
            using var doc = JsonDocument.Parse(json);
            return ParseDocument(doc.RootElement);
        }
        catch (JsonException ex)
        {
            return new ParseResult(false, $"文件格式错误，请检查 JSON 语法。({ex.Message})", new(), 0, new());
        }
    }

    private static ParseResult ParseDocument(JsonElement root)
    {
        if (!root.TryGetProperty("version", out var versionProp) ||
            versionProp.ValueKind != JsonValueKind.Number ||
            !versionProp.TryGetInt32(out var version) ||
            version != 1)
        {
            return new ParseResult(false, "不支持的文件版本（当前仅支持 version=1）。", new(), 0, new());
        }

        if (!root.TryGetProperty("words", out var wordsArray) || wordsArray.ValueKind != JsonValueKind.Array)
        {
            return new ParseResult(false, "文件中没有词条数据。", new(), 0, new());
        }

        var validWords = new List<Word>();
        var skippedReasons = new List<string>();
        var seenNormalized = new HashSet<string>(StringComparer.Ordinal);
        int invalidCount = 0;
        int duplicateCount = 0;

        foreach (var item in wordsArray.EnumerateArray())
        {
            string? wordText = null;
            string? hint = null;

            if (item.TryGetProperty("word", out var wProp) && wProp.ValueKind == JsonValueKind.String)
                wordText = wProp.GetString();
            if (item.TryGetProperty("hint", out var hProp) && hProp.ValueKind == JsonValueKind.String)
                hint = hProp.GetString();

            if (string.IsNullOrWhiteSpace(wordText))
            {
                invalidCount++;
                continue;
            }
            if (string.IsNullOrWhiteSpace(hint))
            {
                invalidCount++;
                continue;
            }

            var normalizedWord = JudgeService.Normalize(wordText);
            if (!seenNormalized.Add(normalizedWord))
            {
                duplicateCount++;
                continue;
            }

            var now = DateTime.Now.ToString("O");
            var word = new Word
            {
                Id = Guid.NewGuid().ToString("N"),
                WordText = wordText!,
                Hint = hint!,
                NormalizedWord = normalizedWord,
                CreatedAt = now,
                UpdatedAt = now,
            };
            validWords.Add(word);
        }

        if (invalidCount > 0)
            skippedReasons.Add($"已跳过 {invalidCount} 条无效词条（word 或 hint 为空）。");

        if (duplicateCount > 0)
            skippedReasons.Add($"已跳过 {duplicateCount} 条重复词条（同一次导入内存在重复单词）。");

        if (validWords.Count == 0)
            return new ParseResult(false, "文件中没有可导入的有效词条。", new(), invalidCount + duplicateCount, skippedReasons);

        return new ParseResult(true, null, validWords, invalidCount + duplicateCount, skippedReasons);
    }

    // ── Conflict Detection ───────────────────────────────────────────────────

    public (List<Word> newWords, List<ConflictInfo> conflicts) DetectConflicts(List<Word> incoming)
    {
        var newWords = new List<Word>();
        var conflicts = new List<ConflictInfo>();

        foreach (var w in incoming)
        {
            var existing = _db.GetWordByNormalized(w.NormalizedWord);
            if (existing is not null)
            {
                conflicts.Add(new ConflictInfo(existing, w));
            }
            else
            {
                newWords.Add(w);
            }
        }

        return (newWords, conflicts);
    }

    // ── Execute Import ───────────────────────────────────────────────────────

    /// <param name="mode">"skip" = skip conflicts; "overwrite" = overwrite conflicts</param>
    public ImportResult ExecuteImport(
        List<Word> newWords,
        List<ConflictInfo> conflicts,
        string mode,
        int skippedCount,
        List<string> skippedReasons)
    {
        int newCount = 0;
        int overwriteCount = 0;

        // Always insert non-conflicting
        foreach (var w in newWords)
        {
            _db.InsertWord(w);

            // Create initial review_progress for new word (§FR-SRS-3)
            var rp = new ReviewProgress
            {
                WordId = w.Id,
                IntervalDays = 0,
                DueDate = SrsService.TodayString(),
                Priority = 0,
                TotalReviews = 0,
                TotalCorrect = 0,
                TotalWrong = 0,
            };
            _db.UpsertReviewProgress(rp);
            newCount++;
        }

        if (mode == "overwrite")
        {
            foreach (var conflict in conflicts)
            {
                var incoming = conflict.Incoming;
                incoming.Id = conflict.Existing.Id; // keep same ID
                incoming.IsArchived = false;
                incoming.CreatedAt = conflict.Existing.CreatedAt; // preserve original created
                incoming.UpdatedAt = DateTime.Now.ToString("O");
                _db.UpdateWord(incoming);
                if (conflict.Existing.IsArchived)
                    _db.SetWordArchived(incoming.Id, false, SrsService.TodayString());

                // review_progress is NOT reset (§FR-IMP-4)
                overwriteCount++;
            }
        }
        // else: skip — do nothing for conflicts

        int conflictedCount = mode == "overwrite" ? overwriteCount : conflicts.Count;
        return new ImportResult(newCount, conflictedCount, skippedCount, skippedReasons);
    }
}
