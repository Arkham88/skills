using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using DeviceFlow.Services;
using DeviceFlow.Tray;
using DeviceFlow.Views;

namespace DeviceFlow;

public partial class App : Application
{
    private const string MutexName = "DeviceFlow.SingleInstance";
    private const string ShowWindowEventName = "DeviceFlow.ShowWindow";

    private Mutex? _singleInstance;
    private EventWaitHandle? _showWindowEvent;
    private TrayIcon? _tray;
    private MainWindow? _mainWindow;
    private DispatcherTimer? _refreshTimer;
    private AppSettings _settings = null!;
    private ThemeService? _theme;

    public DeviceHub Hub { get; private set; } = null!;

    /// <summary>Light / dark / match Windows. Used by the main window and the tray menu.</summary>
    public ThemeService? Theme => _theme;

    /// <summary>True while the app is shutting down, so closing the window really closes it.</summary>
    public bool IsExiting { get; private set; }

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Only one copy runs. Starting it again just opens the existing window.
        _singleInstance = new Mutex(true, MutexName, out var isFirstInstance);
        if (!isFirstInstance)
        {
            try { EventWaitHandle.OpenExisting(ShowWindowEventName).Set(); } catch { }
            Shutdown();
            return;
        }

        _showWindowEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowWindowEventName);
        new Thread(() =>
        {
            while (_showWindowEvent.WaitOne())
                Dispatcher.BeginInvoke(ShowMainWindow);
        }) { IsBackground = true, Name = "ShowWindowListener" }.Start();

        DispatcherUnhandledException += (_, args) =>
        {
            MessageBox.Show(args.Exception.Message, "DeviceFlow", MessageBoxButton.OK, MessageBoxImage.Warning);
            args.Handled = true;
        };

        _settings = AppSettings.Load();
        StartupService.MigrateFromOldName();
        _theme = new ThemeService(this, _settings);
        _theme.Apply();

        Hub = new DeviceHub(Dispatcher, _settings) { BeforePermissionPrompt = ExplainPermissionPrompt };
        _tray = new TrayIcon(this, Hub, _theme);
        Hub.Notification += (title, message) =>
        {
            // The window shows results in its status bar; when it's hidden, use a tray notification.
            if (_mainWindow?.IsVisible != true) _tray?.ShowNotification(title, message);
        };

        // "--tray" is used when starting with Windows: stay in the notification area.
        if (!e.Args.Contains("--tray", StringComparer.OrdinalIgnoreCase))
            ShowMainWindow();

        await Hub.InitializeAsync();

        // Light on resources: while the window is closed DeviceFlow does no polling at all.
        // Bluetooth changes still arrive as events from Windows, and the tray menu refreshes when opened.
        _refreshTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(30) };
        _refreshTimer.Tick += async (_, _) =>
        {
            if (_mainWindow != null) await Hub.RefreshAsync(keepStatusMessage: true);
        };
        _refreshTimer.Start();

        if (_mainWindow == null) TrimMemory();
    }

    /// <summary>
    /// The first time, explain the Windows "allow changes?" prompt in plain words, so it isn't alarming.
    /// </summary>
    private bool ExplainPermissionPrompt()
    {
        if (_settings.HasSeenPermissionNote) return true;

        var answer = MessageBox.Show(
            "Windows will now ask:\n\n\"Do you want to allow this app to make changes to your device?\"\n\n" +
            "This is normal. Click Yes so DeviceFlow can connect or disconnect your Bluetooth device. " +
            "Windows asks every time, to keep your PC safe.\n\nYou'll only see this explanation once.",
            "Windows will ask for permission", MessageBoxButton.OKCancel, MessageBoxImage.Information, MessageBoxResult.OK);

        _settings.HasSeenPermissionNote = true;
        _settings.Save();
        return answer == MessageBoxResult.OK;
    }

    public void ShowMainWindow()
    {
        if (_mainWindow == null)
        {
            _mainWindow = new MainWindow(Hub);
            // Closing the window really closes it (DeviceFlow stays in the tray), so it uses no memory.
            _mainWindow.Closed += (_, _) =>
            {
                _mainWindow = null;
                Dispatcher.BeginInvoke(TrimMemory, DispatcherPriority.ApplicationIdle);
            };
            _ = Hub.RefreshAsync(keepStatusMessage: true);
        }
        _mainWindow.Show();
        if (_mainWindow.WindowState == WindowState.Minimized)
            _mainWindow.WindowState = WindowState.Normal;
        _mainWindow.Activate();
    }

    /// <summary>Gives memory the closed window was using back to Windows.</summary>
    private static void TrimMemory()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        using var process = Process.GetCurrentProcess();
        SetProcessWorkingSetSize(process.Handle, -1, -1);
    }

    [DllImport("kernel32.dll")]
    private static extern bool SetProcessWorkingSetSize(IntPtr process, IntPtr minimum, IntPtr maximum);

    public void ToggleStartWithWindows()
    {
        try
        {
            StartupService.SetEnabled(!StartupService.IsEnabled);
            _mainWindow?.RefreshStartupCheckBox();
        }
        catch (Exception ex)
        {
            MessageBox.Show("Couldn't change the startup setting: " + ex.Message, "DeviceFlow");
        }
    }

    public void ExitApp()
    {
        IsExiting = true;
        _refreshTimer?.Stop();
        _mainWindow?.Close();
        _tray?.Dispose();
        _theme?.Dispose();
        Hub.Dispose();
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _singleInstance?.Dispose();
        base.OnExit(e);
    }
}
