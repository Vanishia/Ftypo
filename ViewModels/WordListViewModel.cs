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

    public ObservableCollection<WordListItemViewModel> Words { get; } = new();

    public WordListViewModel(DatabaseService db)
    {
        _db = db;
        LoadWords();
    }

    private void LoadWords()
    {
        var today = SrsService.TodayString();
        var rows = _db.GetAllWordsWithProgress();

        Words.Clear();
        foreach (var (word, progress) in rows)
            Words.Add(new WordListItemViewModel(word, progress, ToggleArchive));

        TotalCount = rows.Count;
        ArchivedCount = rows.Count(x => x.Word.IsArchived);
        ActiveCount = TotalCount - ArchivedCount;
        DueTodayCount = rows.Count(x => !x.Word.IsArchived && string.CompareOrdinal(x.Progress.DueDate, today) <= 0);
    }

    private void ToggleArchive(WordListItemViewModel item)
    {
        _db.SetWordArchived(item.WordId, !item.IsArchived, SrsService.TodayString());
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

    public string WordId { get; }

    [ObservableProperty] private string _wordText;
    [ObservableProperty] private string _hint;
    [ObservableProperty] private bool _isArchived;
    [ObservableProperty] private string _scheduleText;
    [ObservableProperty] private string _proficiencyText;
    [ObservableProperty] private string _reviewStatsText;

    public string ArchiveButtonText => IsArchived ? "恢复" : "归档";

    public IRelayCommand ToggleArchiveCommand { get; }

    public WordListItemViewModel(Word word, ReviewProgress progress, Action<WordListItemViewModel> toggleArchive)
    {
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
