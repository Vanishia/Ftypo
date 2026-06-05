using Microsoft.Win32;
using System.Windows;
using System.Windows.Interop;
using System.Runtime.InteropServices;

namespace SpellingDrill.Services;

public class ThemeService
{
    private const string RegistryKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private const string RegistryValueName = "AppsUseLightTheme";
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;

    public bool IsLightTheme { get; private set; } = true;

    public event Action? ThemeChanged;

    /// <summary>
    /// Detect current Windows theme from registry.
    /// </summary>
    public void Initialize()
    {
        IsLightTheme = DetectSystemTheme();
        ApplyTheme();
    }

    /// <summary>
    /// Start listening for system theme changes.
    /// </summary>
    public void StartListening()
    {
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
    }

    public void StopListening()
    {
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
    }

    private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category == UserPreferenceCategory.General)
        {
            bool newTheme = DetectSystemTheme();
            if (newTheme != IsLightTheme)
            {
                IsLightTheme = newTheme;
                ApplyTheme();
                ThemeChanged?.Invoke();
            }
        }
    }

    private static bool DetectSystemTheme()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RegistryKeyPath);
            var value = key?.GetValue(RegistryValueName);
            if (value is int intVal)
                return intVal != 0; // 1 = light, 0 = dark
        }
        catch
        {
            // Fallback to light
        }
        return true;
    }

    private void ApplyTheme()
    {
        var app = Application.Current;
        if (app is null) return;

        var dicts = app.Resources.MergedDictionaries;

        // Remove existing theme dictionaries
        for (int i = dicts.Count - 1; i >= 0; i--)
        {
            var src = dicts[i].Source?.ToString() ?? "";
            if (src.Contains("Light.xaml") || src.Contains("Dark.xaml"))
                dicts.RemoveAt(i);
        }

        // Add the correct theme
        string themeName = IsLightTheme ? "Light.xaml" : "Dark.xaml";
        var uri = new Uri($"Themes/{themeName}", UriKind.Relative);
        dicts.Add(new ResourceDictionary { Source = uri });
    }

    public void ApplyWindowChromeTheme(Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero)
            return;

        int useDarkMode = IsLightTheme ? 0 : 1;
        DwmSetWindowAttribute(
            handle,
            DWMWA_USE_IMMERSIVE_DARK_MODE,
            ref useDarkMode,
            Marshal.SizeOf<int>());
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(
        IntPtr hwnd,
        int dwAttribute,
        ref int pvAttribute,
        int cbAttribute);
}
