using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SpellingDrill.Services;

namespace SpellingDrill.ViewModels;

public partial class DrillViewModel : ObservableObject
{
    private readonly DrillQueueService _queue;

    [ObservableProperty] private string _hint = "";
    [ObservableProperty] private string _maskText = "";
    [ObservableProperty] private string _userInput = "";
    [ObservableProperty] private bool _isFeedbackVisible;
    [ObservableProperty] private bool _isCorrectFeedback;
    [ObservableProperty] private bool _isDrillActive = true;

    // Progress bar widths (0.0 ~ 1.0)
    [ObservableProperty] private double _greenFraction;
    [ObservableProperty] private double _orangeFraction;
    [ObservableProperty] private double _grayFraction;

    // Feedback state
    [ObservableProperty] private string _feedbackUserLine = "";
    [ObservableProperty] private string _feedbackAnswerLine = "";

    public DrillViewModel(DrillQueueService queue)
    {
        _queue = queue;
        LoadCurrentCard();
    }

    private void LoadCurrentCard()
    {
        var entry = _queue.CurrentWord;
        if (entry is null)
        {
            // All done — navigate to completion
            NavigateToCompletion?.Invoke();
            return;
        }

        var level = _queue.GetMaskLevel(entry);
        var mask = MaskService.GenerateMask(entry.Word.NormalizedWord, level, entry.State.CurrentMaskSeed);
        Hint = entry.Word.Hint;
        MaskText = mask.DisplayText;
        UserInput = "";
        IsFeedbackVisible = false;
        UpdateProgress();
    }

    [RelayCommand]
    private void Submit()
    {
        var entry = _queue.CurrentWord;
        if (entry is null) return;

        int shownMaskLevel = _queue.GetMaskLevel(entry);
        string normalizedInput = JudgeService.Normalize(UserInput);
        bool isCorrect = JudgeService.Judge(normalizedInput, entry.Word.NormalizedWord);

        bool completed;
        if (isCorrect)
        {
            completed = _queue.ProcessCorrect(entry);
        }
        else
        {
            completed = _queue.ProcessWrong(entry);
        }

        // Log the review
        _queue.InsertReviewLog(entry, shownMaskLevel, isCorrect ? "correct" : "wrong", UserInput, normalizedInput);

        if (isCorrect)
        {
            // Briefly show ✓ feedback then advance
            if (completed || true) // always show brief feedback for correct
            {
                // Navigate to feedback (brief) or advance directly
                // For simplicity in MVP: show inline feedback then advance
                IsFeedbackVisible = true;
                IsCorrectFeedback = true;
                FeedbackUserLine = "";
                FeedbackAnswerLine = "";

                // Auto-advance after 600ms
                Task.Delay(600).ContinueWith(_ =>
                {
                    Application.Current?.Dispatcher.Invoke(() =>
                    {
                        ContinueAfterAnswer();
                    });
                });
            }
        }
        else
        {
            // Wrong answer — navigate to full feedback page
            var (inputLine, answerLine) = JudgeService.Diff(normalizedInput, entry.Word.NormalizedWord);
            NavigateToFeedback?.Invoke(entry.Word.Hint, normalizedInput, entry.Word.NormalizedWord, inputLine, answerLine);
        }
    }

    [RelayCommand]
    private void Skip()
    {
        var entry = _queue.CurrentWord;
        if (entry is null) return;

        int shownMaskLevel = _queue.GetMaskLevel(entry);
        _queue.ProcessWrong(entry);
        _queue.InsertReviewLog(entry, shownMaskLevel, "wrong", "(skipped)", "");
        ContinueAfterAnswer();
    }

    /// <summary>
    /// Called after feedback page dismisses (Enter pressed) or after correct answer delay.
    /// </summary>
    public void ContinueAfterAnswer()
    {
        _queue.Advance();

        if (_queue.IsFinished)
        {
            IsDrillActive = false;
            NavigateToCompletion?.Invoke();
        }
        else
        {
            LoadCurrentCard();
        }
    }

    private void UpdateProgress()
    {
        int total = _queue.InitialQueueSize;
        if (total == 0) { GreenFraction = OrangeFraction = GrayFraction = 0; return; }

        GreenFraction = (double)_queue.CompletedCount / total;
        OrangeFraction = (double)_queue.RetryingCount / total;
        GrayFraction = 1.0 - GreenFraction - OrangeFraction;
        if (GrayFraction < 0) GrayFraction = 0;
    }

    [RelayCommand]
    private void BackHome()
    {
        NavigateHome?.Invoke();
    }

    // Navigation
    public Action? NavigateHome;
    public Action? NavigateToCompletion;
    public Action<string, string, string, List<DiffChar>, List<DiffChar>>? NavigateToFeedback;
}
