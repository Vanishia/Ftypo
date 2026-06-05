using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SpellingDrill.Services;

namespace SpellingDrill.ViewModels;

public partial class FeedbackViewModel : ObservableObject
{
    [ObservableProperty]
    private string _hint = "";

    [ObservableProperty]
    private string _userDisplayLine = "";

    [ObservableProperty]
    private string _answerDisplayLine = "";

    [ObservableProperty]
    private ObservableCollection<DiffChar> _userDiffChars = new();

    [ObservableProperty]
    private ObservableCollection<DiffChar> _answerDiffChars = new();

    public void SetDiff(string hint, string normInput, string normAnswer,
        List<DiffChar> inputLine, List<DiffChar> answerLine)
    {
        Hint = hint;
        UserDisplayLine = $"你的输入:  {normInput}";
        AnswerDisplayLine = $"正确答案:  {normAnswer}";

        UserDiffChars = new ObservableCollection<DiffChar>(inputLine);
        AnswerDiffChars = new ObservableCollection<DiffChar>(answerLine);
    }

    [RelayCommand]
    private void Continue()
    {
        ContinueAction?.Invoke();
    }

    /// <summary>
    /// Called by DrillViewModel to indicate "Enter pressed, go back to drill".
    /// </summary>
    public Action? ContinueAction;
}
