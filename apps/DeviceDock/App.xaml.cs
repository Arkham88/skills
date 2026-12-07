using System;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using DeviceDock.Services;
using DeviceDock.Tray;
using DeviceDock.Views;

namespace DeviceDock;

public partial class App : Application
{
    private const string MutexName = "DeviceDock.SingleInstance";
    private const string ShowWindowEventName = "DeviceDock.ShowWindow";

    private Mutex? _singleInstance;
    private EventWaitHandle? _showWindowEvent;
    private TrayIcon? _tray;
    private MainWindow? _mainWindow;
    private DispatcherTimer? _refreshTimer;

    public DeviceHub Hub { get; private set; } = null!;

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
            MessageBox.Show(args.Exception.Message, "DeviceDock", MessageBoxButton.OK, MessageBoxImage.Warning);
            args.Handled = true;
        };

        Hub = new DeviceHub(Dispatcher);
        _tray = new TrayIcon(this, Hub);
        Hub.Notification += (title, message) =>
        {
            // The window shows results in its status bar; when it's hidden, use a tray notification.
            if (_mainWindow?.IsVisible != true) _tray?.ShowNotification(title, message);
        };

        // "--tray" is used when starting with Windows: stay in the notification area.
        if (!e.Args.Contains("--tray", StringComparer.OrdinalIgnoreCase))
            ShowMainWindow();

        await Hub.InitializeAsync();

        _refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(20) };
        _refreshTimer.Tick += async (_, _) => await Hub.RefreshAsync(keepStatusMessage: true);
        _refreshTimer.Start();
    }

    public void ShowMainWindow()
    {
        _mainWindow ??= new MainWindow(Hub);
        _mainWindow.Show();
        if (_mainWindow.WindowState == WindowState.Minimized)
            _mainWindow.WindowState = WindowState.Normal;
        _mainWindow.Activate();
    }

    public void ShowAddDevice(DiscoveryKind kind)
    {
        var window = new AddDeviceWindow(Hub, kind);
        if (_mainWindow?.IsVisible == true)
        {
            window.Owner = _mainWindow;
            window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }
        window.Show();
        window.Activate();
    }

    public void ToggleStartWithWindows()
    {
        try
        {
            StartupService.SetEnabled(!StartupService.IsEnabled);
            _mainWindow?.RefreshStartupCheckBox();
        }
        catch (Exception ex)
        {
            MessageBox.Show("Couldn't change the startup setting: " + ex.Message, "DeviceDock");
        }
    }

    public void ExitApp()
    {
        IsExiting = true;
        _refreshTimer?.Stop();
        _tray?.Dispose();
        Hub.Dispose();
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _singleInstance?.Dispose();
        base.OnExit(e);
    }
}
