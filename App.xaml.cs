using System.Windows;
using SpellingDrill.Services;

namespace SpellingDrill;

public partial class App : Application
{
    internal static DatabaseService DbService { get; private set; } = null!;
    internal static ThemeService ThemeService { get; private set; } = null!;
    internal static SessionService SessionService { get; private set; } = null!;
    internal static UserSettingsService UserSettingsService { get; private set; } = null!;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // ── Initialize database ──
        string dbPath = System.IO.Path.Combine(
            AppDomain.CurrentDomain.BaseDirectory, "spelling.db");
        DbService = new DatabaseService(dbPath);
        DbService.Initialize();
        UserSettingsService = new UserSettingsService(DbService);

        // ── Initialize theme ──
        ThemeService = new ThemeService();
        ThemeService.Initialize();
        ThemeService.StartListening();

        // ── Initialize session service ──
        SessionService = new SessionService(DbService, UserSettingsService);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        ThemeService.StopListening();
        base.OnExit(e);
    }
}
