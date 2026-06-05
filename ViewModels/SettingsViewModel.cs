using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace SpellingDrill.ViewModels;

public partial class SettingsViewModel : ObservableObject
{
    [ObservableProperty]
    private string _dbPath = "spelling.db";

    [ObservableProperty]
    private string _version = "1.0.0";

    public SettingsViewModel()
    {
        // DB path in the same directory as the executable
        var exeDir = AppDomain.CurrentDomain.BaseDirectory;
        DbPath = System.IO.Path.Combine(exeDir, "spelling.db");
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

    public Action? NavigateToImportPage;
    public Action? NavigateBack;
}
