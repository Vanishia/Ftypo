using System.Windows.Controls;
using System.Windows.Input;
using SpellingDrill.ViewModels;

namespace SpellingDrill.Views;

public partial class DrillPage : Page
{
    public DrillPage()
    {
        InitializeComponent();
        Loaded += (_, _) => InputBox.Focus();
    }

    private void Page_KeyDown(object sender, KeyEventArgs e)
    {
        if (DataContext is not DrillViewModel vm) return;

        if (e.Key == Key.Enter)
        {
            vm.SubmitCommand.Execute(null);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            vm.BackHomeCommand.Execute(null);
            e.Handled = true;
        }
    }
}
