using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SpellingDrill.Services;
using System.Windows;

namespace SpellingDrill.ViewModels;

public partial class SettingsViewModel : ObservableObject
{
    private const string JsonSample = """
{
  "version": 1,
  "words": [
    { "word": "hello", "hint": "你好" },
    { "word": "world", "hint": "世界" }
  ]
}
""";

    private readonly UserSettingsService _settings;
    private readonly SessionService _sessionService;

    [ObservableProperty]
    private string _dbPath = "spelling.db";

    [ObservableProperty]
    private string _version = "1.0.0";

    [ObservableProperty]
    private bool _isReviewFirstSelected;

    [ObservableProperty]
    private bool _isNewFirstSelected;

    [ObservableProperty]
    private string _jsonSampleText = JsonSample;

    public SettingsViewModel(UserSettingsService settings, SessionService sessionService)
    {
        _settings = settings;
        _sessionService = sessionService;

        // DB path in the same directory as the executable
        var exeDir = AppDomain.CurrentDomain.BaseDirectory;
        DbPath = System.IO.Path.Combine(exeDir, "spelling.db");
        RefreshQueueOrderSelection();
    }

    [RelayCommand]
    private void OpenImport()
    {
        NavigateToImportPage?.Invoke();
    }

    [RelayCommand]
    private void GoBack()
    {
        NavigateBack?.Invoke();
    }

    [RelayCommand]
    private void UseReviewFirst()
    {
        SetQueueOrderPreference(QueueOrderPreference.ReviewFirst);
    }

    [RelayCommand]
    private void UseNewFirst()
    {
        SetQueueOrderPreference(QueueOrderPreference.NewFirst);
    }

    [RelayCommand]
    private void CopyJsonSample()
    {
        Clipboard.SetText(JsonSampleText);
    }

    private void SetQueueOrderPreference(QueueOrderPreference preference)
    {
        if (_settings.QueueOrderPreference == preference)
            return;

        _settings.QueueOrderPreference = preference;
        _sessionService.ReorderTodayUnseenPendingQueue(preference);
        RefreshQueueOrderSelection();
    }

    private void RefreshQueueOrderSelection()
    {
        var preference = _settings.QueueOrderPreference;
        IsReviewFirstSelected = preference == QueueOrderPreference.ReviewFirst;
        IsNewFirstSelected = preference == QueueOrderPreference.NewFirst;
    }

    public Action? NavigateToImportPage;
    public Action? NavigateBack;
}
