using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using DeviceFlow.Models;
using DeviceFlow.Services;

namespace DeviceFlow.Tray;

/// <summary>
/// The notification-area icon. Left-click opens the window; right-click shows one-click actions:
/// Bluetooth on/off, connect/disconnect each paired device, and printer controls.
/// </summary>
internal sealed class TrayIcon : IDisposable
{
    private readonly App _app;
    private readonly DeviceHub _hub;
    private readonly ThemeService _theme;
    private readonly NotifyIcon _notifyIcon;
    private readonly ContextMenuStrip _menu = new();
    private readonly Icon _onIcon = LoadIcon("DeviceFlow.ico");
    private readonly Icon _offIcon = LoadIcon("DeviceFlow-off.ico");
    private readonly Font _font = new("Segoe UI", 11f);
    private readonly Font _boldFont = new("Segoe UI", 11f, FontStyle.Bold);

    public TrayIcon(App app, DeviceHub hub, ThemeService theme)
    {
        _app = app;
        _hub = hub;
        _theme = theme;

        // Larger text than a normal menu, so it's easy to read.
        _menu.Font = _font;
        _menu.ShowItemToolTips = true;
        _menu.Renderer = MenuRenderer.Create(theme.IsDark);
        theme.ThemeChanged += (_, _) => _menu.Renderer = MenuRenderer.Create(theme.IsDark);

        // Rebuilt every time it opens, so it always shows the current state.
        _menu.Opening += (_, _) =>
        {
            BuildMenu();
            // Printers aren't watched while the window is closed; check them now (shown next time it opens).
            _ = _hub.RefreshIfStaleAsync(TimeSpan.FromSeconds(30));
        };
        // Build once so the menu has items the first time it opens.
        BuildMenu();

        _notifyIcon = new NotifyIcon
        {
            Icon = _onIcon,
            Text = "DeviceFlow",
            ContextMenuStrip = _menu,
            Visible = true,
        };
        _notifyIcon.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left) _app.ShowMainWindow();
        };
        _notifyIcon.BalloonTipClicked += (_, _) => _app.ShowMainWindow();

        _hub.StateChanged += (_, _) => UpdateIcon();
        UpdateIcon();
    }

    /// <summary>Loads a tray icon from the app's resources, at the size Windows uses for the tray.</summary>
    private static Icon LoadIcon(string file)
    {
        var resource = System.Windows.Application.GetResourceStream(new Uri($"pack://application:,,,/Assets/{file}"));
        using var stream = resource.Stream;
        return new Icon(stream, SystemInformation.SmallIconSize);
    }

    public void ShowNotification(string title, string message)
    {
        _notifyIcon.BalloonTipTitle = title;
        _notifyIcon.BalloonTipText = message;
        _notifyIcon.ShowBalloonTip(3000);
    }

    private void UpdateIcon()
    {
        _notifyIcon.Icon = _hub.IsBluetoothOn ? _onIcon : _offIcon;

        var connected = _hub.BluetoothDevices.Count(d => d.IsConnected);
        var text = $"DeviceFlow\nBluetooth: {_hub.BluetoothStateText}";
        if (_hub.IsBluetoothOn) text += $" ({connected} connected)";
        var defaultPrinter = _hub.Printers.FirstOrDefault(p => p.IsDefault);
        if (defaultPrinter != null) text += $"\nPrinter: {defaultPrinter.DisplayName}";

        // The tray tooltip is limited to 127 characters.
        _notifyIcon.Text = text.Length > 127 ? text[..124] + "..." : text;
    }

    private void BuildMenu()
    {
        _menu.SuspendLayout();
        foreach (ToolStripItem old in _menu.Items) old.Dispose();
        _menu.Items.Clear();

        _menu.Items.Add(new ToolStripMenuItem("Open DeviceFlow", null, (_, _) => _app.ShowMainWindow()) { Font = _boldFont });
        _menu.Items.Add(new ToolStripSeparator());

        // --- Bluetooth ---
        if (_hub.HasBluetooth)
        {
            _menu.Items.Add(new ToolStripMenuItem(_hub.IsBluetoothOn ? "Bluetooth is on" : "Bluetooth is off", null,
                (_, _) => _ = _hub.ToggleBluetoothAsync())
            {
                Checked = _hub.IsBluetoothOn,
                ToolTipText = "Click to turn Bluetooth " + (_hub.IsBluetoothOn ? "off" : "on"),
            });

            if (_hub.IsBluetoothOn)
            {
                // Same split as the window: connected devices first, then the rest.
                var connected = _hub.BluetoothDevices.Where(d => d.IsConnected).ToList();
                var notConnected = _hub.BluetoothDevices.Where(d => !d.IsConnected).ToList();
                AddDeviceGroup("Connected", connected);
                AddDeviceGroup("Not connected", notConnected);

                if (_hub.BluetoothDevices.Count == 0)
                    _menu.Items.Add(new ToolStripMenuItem("No Bluetooth devices yet") { Enabled = false });
            }
        }
        else
        {
            _menu.Items.Add(new ToolStripMenuItem("Bluetooth not available") { Enabled = false });
        }

        _menu.Items.Add(new ToolStripSeparator());

        // --- Printers ---
        if (_hub.Printers.Count > 0)
        {
            var defaultMenu = new ToolStripMenuItem("Default printer");
            foreach (var printer in _hub.Printers)
            {
                var p = printer;
                defaultMenu.DropDownItems.Add(new ToolStripMenuItem(p.DisplayName, null, (_, _) => _ = _hub.SetDefaultPrinterAsync(p))
                {
                    Checked = p.IsDefault,
                    Enabled = p.IsIdle,
                });
            }
            _menu.Items.Add(defaultMenu);

            var printersMenu = new ToolStripMenuItem("Printers");
            foreach (var printer in _hub.Printers)
                printersMenu.DropDownItems.Add(CreatePrinterItem(printer));
            _menu.Items.Add(printersMenu);
        }
        else
        {
            _menu.Items.Add(new ToolStripMenuItem("No printers installed") { Enabled = false });
        }

        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add(new ToolStripMenuItem("Add a device…", null, (_, _) => _app.ShowMainWindow())
        {
            ToolTipText = "Opens DeviceFlow. New devices nearby appear under Other Devices.",
        });

        // --- App ---
        _menu.Items.Add(CreateAppearanceMenu());
        _menu.Items.Add(new ToolStripMenuItem("Start with Windows", null, (_, _) => _app.ToggleStartWithWindows())
        {
            Checked = StartupService.IsEnabled,
        });
        _menu.Items.Add(new ToolStripMenuItem("Exit", null, (_, _) => _app.ExitApp()));

        _menu.ResumeLayout();
    }

    private void AddDeviceGroup(string heading, System.Collections.Generic.List<BluetoothDeviceItem> devices)
    {
        if (devices.Count == 0) return;
        _menu.Items.Add(new ToolStripMenuItem(heading) { Enabled = false, Font = _boldFont });
        foreach (var device in devices.OrderBy(d => d.GroupOrder).ThenBy(d => d.DisplayName, StringComparer.CurrentCultureIgnoreCase))
            _menu.Items.Add(CreateDeviceItem(device));
    }

    private ToolStripMenuItem CreateAppearanceMenu()
    {
        var menu = new ToolStripMenuItem("Appearance");
        void Add(string text, ThemeChoice choice) =>
            menu.DropDownItems.Add(new ToolStripMenuItem(text, null, (_, _) => _theme.SetChoice(choice))
            {
                Checked = _theme.Choice == choice,
            });
        Add("Match Windows", ThemeChoice.MatchWindows);
        Add("Light", ThemeChoice.Light);
        Add("Dark", ThemeChoice.Dark);
        return menu;
    }

    private ToolStripMenuItem CreateDeviceItem(BluetoothDeviceItem device)
    {
        var label = device.IsBusy ? $"{device.DisplayName} — please wait…" : device.DisplayName;
        return new ToolStripMenuItem(label, null, (_, _) => _ = _hub.ToggleConnectionAsync(device))
        {
            Checked = device.IsConnected,
            Enabled = device.IsIdle,
            ToolTipText = device.IsConnected ? "Click to disconnect" : "Click to connect",
        };
    }

    private ToolStripMenuItem CreatePrinterItem(PrinterItem printer)
    {
        var item = new ToolStripMenuItem($"{printer.DisplayName} — {printer.StatusText}") { Enabled = printer.IsIdle };
        item.DropDownItems.Add(new ToolStripMenuItem("Set as default", null, (_, _) => _ = _hub.SetDefaultPrinterAsync(printer))
        {
            Enabled = !printer.IsDefault,
        });
        item.DropDownItems.Add(new ToolStripMenuItem(printer.PauseActionText, null, (_, _) => _ = _hub.TogglePausePrinterAsync(printer)));
        item.DropDownItems.Add(new ToolStripMenuItem("Cancel documents waiting to print", null, (_, _) => _ = _hub.ClearPrinterQueueAsync(printer))
        {
            Enabled = printer.JobCount > 0,
        });
        item.DropDownItems.Add(new ToolStripMenuItem("See what's printing", null, (_, _) => _hub.OpenPrinterQueue(printer)));
        return item;
    }

    public void Dispose()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _menu.Dispose();
        _onIcon.Dispose();
        _offIcon.Dispose();
        _font.Dispose();
        _boldFont.Dispose();
    }
}
