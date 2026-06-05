using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using SpellingDrill.Converters;
using SpellingDrill.ViewModels;

namespace SpellingDrill.Views;

public partial class FeedbackPage : Page
{
    public FeedbackPage()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private void OnLoaded(object sender, System.Windows.RoutedEventArgs e)
    {
        if (DataContext is FeedbackViewModel vm)
        {
            Keyboard.Focus(this);

            UserLineDisplay.Text = GetNormDisplay(vm, isUser: true);
            AnswerLineDisplay.Text = GetNormDisplay(vm, isUser: false);

            var userPara = new Paragraph();
            userPara.Inlines.AddRange(
                DiffToInlinesConverter.BuildRuns(vm.UserDiffChars));
            UserDiffBox.Document = new FlowDocument(userPara);

            var answerPara = new Paragraph();
            answerPara.Inlines.AddRange(
                DiffToInlinesConverter.BuildRuns(vm.AnswerDiffChars));
            AnswerDiffBox.Document = new FlowDocument(answerPara);
        }
    }

    private static string GetNormDisplay(FeedbackViewModel vm, bool isUser)
    {
        var chars = isUser ? vm.UserDiffChars : vm.AnswerDiffChars;
        if (chars is null || chars.Count == 0) return "（空）";

        var text = string.Concat(chars.Select(c => c.Char)).TrimEnd();
        return string.IsNullOrEmpty(text) ? "（空）" : text;
    }

    private void Page_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            if (DataContext is FeedbackViewModel vm)
                vm.ContinueCommand.Execute(null);
            e.Handled = true;
        }
    }
}
