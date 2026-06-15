using System.Windows;
using System.Windows.Controls;
using SpellingDrill.Services;
using SpellingDrill.ViewModels;
using SpellingDrill.Views;

namespace SpellingDrill;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Closed += OnClosed;
        NavigateToHome();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        App.ThemeService.ApplyWindowChromeTheme(this);
        App.ThemeService.ThemeChanged += OnThemeChanged;
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        App.ThemeService.ThemeChanged -= OnThemeChanged;
    }

    private void OnThemeChanged()
    {
        Dispatcher.Invoke(() => App.ThemeService.ApplyWindowChromeTheme(this));
    }

    public void NavigateToHome()
    {
        var homeVm = new HomeViewModel(App.DbService, App.SessionService, App.UserSettingsService);
        homeVm.NavigateToDrillPage = OnStartDrill;
        homeVm.NavigateToSettingsPage = NavigateToSettings;
        homeVm.NavigateToImportPage = () => NavigateToImport(NavigateToHome);
        homeVm.NavigateToWordListPage = NavigateToWordList;
        homeVm.RefreshCount();

        var page = new HomePage { DataContext = homeVm };
        MainFrame.Navigate(page);
    }

    private void NavigateToWordList()
    {
        var wordListVm = new WordListViewModel(App.DbService);
        wordListVm.NavigateBack = NavigateToHome;

        var page = new WordListPage { DataContext = wordListVm };
        MainFrame.Navigate(page);
    }

    private void NavigateToSettings()
    {
        var settingsVm = new SettingsViewModel(App.UserSettingsService, App.SessionService);
        settingsVm.NavigateToImportPage = () => NavigateToImport(NavigateToSettings);
        settingsVm.NavigateBack = NavigateToHome;

        var page = new SettingsPage { DataContext = settingsVm };
        MainFrame.Navigate(page);
    }

    private void NavigateToImport(Action navigateBack)
    {
        var importService = new ImportService(App.DbService);
        var importVm = new ImportViewModel(importService);
        importVm.NavigateBack = navigateBack;

        var page = new ImportPage { DataContext = importVm };
        MainFrame.Navigate(page);
    }

    public void OnStartDrill(DrillQueueService queue)
    {
        var drillVm = new DrillViewModel(queue);
        drillVm.NavigateHome = NavigateToHome;
        drillVm.NavigateToCompletion = () => NavigateToCompletion(queue);
        drillVm.NavigateToFeedback = (hint, normInput, normAnswer, inputLine, answerLine) =>
            NavigateToFeedback(hint, normInput, normAnswer, inputLine, answerLine, drillVm);

        var page = new DrillPage { DataContext = drillVm };
        MainFrame.Navigate(page);
    }

    private void NavigateToFeedback(
        string hint, string normInput, string normAnswer,
        List<Services.DiffChar> inputLine, List<Services.DiffChar> answerLine,
        DrillViewModel drillVm)
    {
        var feedbackVm = new FeedbackViewModel();
        feedbackVm.SetDiff(hint, normInput, normAnswer, inputLine, answerLine);
        feedbackVm.ContinueAction = () =>
        {
            drillVm.ContinueAfterAnswer();
            // The drill page is still active — navigate back
            var page = new DrillPage { DataContext = drillVm };
            MainFrame.Navigate(page);
        };

        var page = new FeedbackPage { DataContext = feedbackVm };
        MainFrame.Navigate(page);
    }

    private void NavigateToCompletion(DrillQueueService queue)
    {
        var completionVm = new CompletionViewModel();
        completionVm.SetStats(queue);
        completionVm.NavigateHome = NavigateToHome;

        var page = new CompletionPage { DataContext = completionVm };
        MainFrame.Navigate(page);
    }
}
