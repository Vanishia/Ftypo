using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SpellingDrill.Models;
using SpellingDrill.Services;

namespace SpellingDrill.ViewModels;

public partial class WordListViewModel : ObservableObject
{
    private readonly DatabaseService _db;

    [ObservableProperty] private int _totalCount;
    [ObservableProperty] private int _activeCount;
    [ObservableProperty] private int _archivedCount;
    [ObservableProperty] private int _dueTodayCount;
    [ObservableProperty] private bool _showArchived;

    public ObservableCollection<WordListItemViewModel> Words { get; } = new();

    public WordListViewModel(DatabaseService db)
    {
        _db = db;
        LoadWords();
    }

    private void LoadWords()
    {
        var rows = _db.GetAllWordsWithProgress(ShowArchived);

        Words.Clear();
        foreach (var (word, progress) in rows)
            Words.Add(new WordListItemViewModel(word, progress, ToggleArchive));

        RefreshCounts();
    }

    private void ToggleArchive(WordListItemViewModel item)
    {
        var today = SrsService.TodayString();
        var nextIsArchived = !item.IsArchived;

        _db.SetWordArchived(item.WordId, nextIsArchived, today);

        if (nextIsArchived)
        {
            if (item.IsDueTodayWhenActive)
                DueTodayCount--;

            item.SetArchived(true, today);
            ActiveCount--;
            ArchivedCount++;

            if (!ShowArchived)
                Words.Remove(item);
        }
        else
        {
            item.SetArchived(false, today);
            ActiveCount++;
            ArchivedCount--;

            if (item.IsDueTodayWhenActive)
                DueTodayCount++;
        }
    }

    private void RefreshCounts()
    {
        var summary = _db.GetWordListSummary(SrsService.TodayString());
        TotalCount = summary.TotalCount;
        ActiveCount = summary.ActiveCount;
        ArchivedCount = summary.ArchivedCount;
        DueTodayCount = summary.DueTodayCount;
    }

    partial void OnShowArchivedChanged(bool value)
    {
        LoadWords();
    }

    [RelayCommand]
    private void GoBack()
    {
        NavigateBack?.Invoke();
    }

    public Action? NavigateBack;
}

public partial class WordListItemViewModel : ObservableObject
{
    private readonly Action<WordListItemViewModel> _toggleArchive;
    private readonly Word _word;
    private readonly ReviewProgress _progress;

    public string WordId { get; }

    [ObservableProperty] private string _wordText;
    [ObservableProperty] private string _hint;
    [ObservableProperty] private bool _isArchived;
    [ObservableProperty] private string _scheduleText;
    [ObservableProperty] private string _proficiencyText;
    [ObservableProperty] private string _reviewStatsText;

    public string ArchiveButtonText => IsArchived ? "恢复" : "归档";
    public bool IsDueTodayWhenActive => string.CompareOrdinal(_progress.DueDate, SrsService.TodayString()) <= 0;

    public IRelayCommand ToggleArchiveCommand { get; }

    public WordListItemViewModel(Word word, ReviewProgress progress, Action<WordListItemViewModel> toggleArchive)
    {
        _word = word;
        _progress = progress;
        WordId = word.Id;
        _wordText = word.WordText;
        _hint = word.Hint;
        _isArchived = word.IsArchived;
        _scheduleText = BuildScheduleText(word, progress);
        _proficiencyText = BuildProficiencyText(word, progress);
        _reviewStatsText = $"复习 {progress.TotalReviews} 次  正确 {progress.TotalCorrect}  错误 {progress.TotalWrong}";
        _toggleArchive = toggleArchive;
        ToggleArchiveCommand = new RelayCommand(() => _toggleArchive(this));
    }

    public void SetArchived(bool isArchived, string today)
    {
        _word.IsArchived = isArchived;

        if (!isArchived)
        {
            _progress.DueDate = today;
            _progress.Priority = 0;
        }

        IsArchived = isArchived;
        ScheduleText = BuildScheduleText(_word, _progress);
        ProficiencyText = BuildProficiencyText(_word, _progress);
    }

    partial void OnIsArchivedChanged(bool value)
    {
        OnPropertyChanged(nameof(ArchiveButtonText));
    }

    private static string BuildScheduleText(Word word, ReviewProgress progress)
    {
        if (word.IsArchived)
            return "已归档，不参与复习";

        var today = SrsService.TodayString();
        if (progress.TotalReviews == 0)
            return "新词，今日可进入练习";

        if (string.CompareOrdinal(progress.DueDate, today) <= 0)
            return $"今日到期  间隔 {progress.IntervalDays} 天";

        return $"下次复习 {progress.DueDate}  间隔 {progress.IntervalDays} 天";
    }

    private static string BuildProficiencyText(Word word, ReviewProgress progress)
    {
        if (word.IsArchived)
            return "已归档";
        if (progress.TotalReviews == 0)
            return "新词";
        if (progress.Priority == 1 || progress.IntervalDays <= 1)
            return "生疏";
        if (progress.IntervalDays <= 6)
            return "练习中";
        if (progress.IntervalDays <= 14)
            return "熟悉";
        return "稳定";
    }
}
