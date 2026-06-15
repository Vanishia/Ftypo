using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SpellingDrill.Services;

namespace SpellingDrill.ViewModels;

public partial class HomeViewModel : ObservableObject
{
    private readonly DatabaseService _db;
    private readonly SessionService _sessionService;
    private readonly UserSettingsService _settings;

    [ObservableProperty]
    private int _todayReviewCount;

    [ObservableProperty]
    private int _totalWordCount;

    [ObservableProperty]
    private bool _hasWords;

    public HomeViewModel(
        DatabaseService db,
        SessionService sessionService,
        UserSettingsService settings)
    {
        _db = db;
        _sessionService = sessionService;
        _settings = settings;
        RefreshCount();
    }

    public void RefreshCount()
    {
        TotalWordCount = _db.GetTotalWordCount();
        HasWords = TotalWordCount > 0;

        // Only query session if there are words
        if (!HasWords)
        {
            TodayReviewCount = 0;
            return;
        }

        var today = SrsService.TodayString();
        var existingId = _db.FindSessionIdForDate(today);

        if (existingId is not null)
        {
            var q = new DrillQueueService(_db, existingId, today, _settings.QueueOrderPreference);
            q.RestoreFromSession();
            TodayReviewCount = q.QueueCount - q.CompletedCount;
        }
        else
        {
            TodayReviewCount = _db.GetDueWordsForToday(today, null, _settings.QueueOrderPreference).Count;
        }
    }

    [RelayCommand]
    private void Start()
    {
        var queue = _sessionService.StartOrResumeSession();
        NavigateToDrillPage?.Invoke(queue);
    }

    [RelayCommand]
    private void OpenSettings()
    {
        NavigateToSettingsPage?.Invoke();
    }

    [RelayCommand]
    private void OpenWordList()
    {
        NavigateToWordListPage?.Invoke();
    }

    [RelayCommand]
    private void OpenImport()
    {
        NavigateToImportPage?.Invoke();
    }

    // Navigation callbacks set by MainWindow
    public Action<DrillQueueService>? NavigateToDrillPage;
    public Action? NavigateToSettingsPage;
    public Action? NavigateToImportPage;
    public Action? NavigateToWordListPage;
}
