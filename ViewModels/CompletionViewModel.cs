using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SpellingDrill.Services;

namespace SpellingDrill.ViewModels;

public partial class CompletionViewModel : ObservableObject
{
    [ObservableProperty] private int _totalWords;
    [ObservableProperty] private int _firstTryCorrect;
    [ObservableProperty] private int _wrongCount;

    public void SetStats(DrillQueueService queue)
    {
        TotalWords = queue.InitialQueueSize;
        // First-try correct = words completed with had_wrong=0
        // For MVP, approximate from completed vs total
        WrongCount = queue.QueueCount - queue.CompletedCount;
        FirstTryCorrect = queue.CompletedCount - WrongCount;
        if (FirstTryCorrect < 0) FirstTryCorrect = 0;
    }

    [RelayCommand]
    private void BackHome()
    {
        NavigateHome?.Invoke();
    }

    public Action? NavigateHome;
}
