using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Microsoft.Win32;

namespace DeviceFlow.Services;

/// <summary>
/// Switches the app between light and dark. By default it follows Windows
/// (Settings > Personalization > Colors > "Choose your app mode") and changes live when Windows does.
/// </summary>
public sealed class ThemeService : IDisposable
{
    private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    // Windows 10 2004 and later use attribute 20; Windows 10 1809 to 1903 used 19.
    private const int DwmUseImmersiveDarkModeNew = 20;
    private const int DwmUseImmersiveDarkModeOld = 19;

    private readonly Application _app;
    private readonly AppSettings _settings;
    private ResourceDictionary? _current;

    public ThemeService(Application app, AppSettings settings)
    {
        _app = app;
        _settings = settings;
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;

        // Every window gets a title bar that matches the theme.
        EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent,
            new RoutedEventHandler((sender, _) => ApplyTitleBar((Window)sender)));
    }

    public bool IsDark { get; private set; }

    public ThemeChoice Choice => _settings.Theme;

    /// <summary>Raised after the theme changes (the tray menu uses it to recolour itself).</summary>
    public event EventHandler? ThemeChanged;

    public void SetChoice(ThemeChoice choice)
    {
        _settings.Theme = choice;
        _settings.Save();
        Apply();
    }

    public void Apply()
    {
        IsDark = _settings.Theme switch
        {
            ThemeChoice.Dark => true,
            ThemeChoice.Light => false,
            _ => WindowsUsesDarkMode(),
        };

        var theme = new ResourceDictionary
        {
            Source = new Uri($"pack://application:,,,/DeviceFlow;component/Views/Themes/{(IsDark ? "Dark" : "Light")}.xaml"),
        };

        var merged = _app.Resources.MergedDictionaries;
        if (_current != null) merged.Remove(_current);
        merged.Insert(0, theme);
        _current = theme;

        foreach (Window window in _app.Windows)
            ApplyTitleBar(window);

        ThemeChanged?.Invoke(this, EventArgs.Empty);
    }

    private static bool WindowsUsesDarkMode()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(PersonalizeKey);
            return key?.GetValue("AppsUseLightTheme") is int light && light == 0;
        }
        catch
        {
            return false;
        }
    }

    private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category == UserPreferenceCategory.General && _settings.Theme == ThemeChoice.MatchWindows)
            _app.Dispatcher.BeginInvoke(Apply);
    }

    /// <summary>Makes the window's title bar dark or light (Windows 10 1809 and later; older builds ignore it).</summary>
    private void ApplyTitleBar(Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero) return;
        int value = IsDark ? 1 : 0;
        // On older builds the newer attribute is refused; then try the one they understand.
        if (DwmSetWindowAttribute(handle, DwmUseImmersiveDarkModeNew, ref value, sizeof(int)) != 0)
            DwmSetWindowAttribute(handle, DwmUseImmersiveDarkModeOld, ref value, sizeof(int));
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    public void Dispose() => SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
}
