using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Threading;
using DeviceDock.Models;

namespace DeviceDock.Services;

/// <summary>
/// The shared state behind both the main window and the tray menu:
/// the Bluetooth radio, paired Bluetooth devices, and printers, plus every one-click action.
/// All members are used from the UI thread.
/// </summary>
public sealed class DeviceHub : ObservableObject, IDisposable
{
    private readonly Dispatcher _dispatcher;
    private readonly BluetoothService _bluetooth = new();
    private readonly PrinterService _printers = new();

    private bool _hasBluetooth;
    private bool _isBluetoothOn;
    private bool _isRefreshing;
    private bool _isTogglingRadio;
    private string _statusMessage = "Loading…";

    public DeviceHub(Dispatcher dispatcher)
    {
        _dispatcher = dispatcher;
        BluetoothDevices.CollectionChanged += (_, _) => Raise(nameof(HasNoBluetoothDevices));
        Printers.CollectionChanged += (_, _) => Raise(nameof(HasNoPrinters));
    }

    public ObservableCollection<BluetoothDeviceItem> BluetoothDevices { get; } = new();

    public ObservableCollection<PrinterItem> Printers { get; } = new();

    /// <summary>Bluetooth devices and printers together. The main window splits these into
    /// "Connected devices" and "Not connected devices", grouped by type.</summary>
    public ObservableCollection<DeviceItemBase> AllDevices { get; } = new();

    public bool HasBluetooth
    {
        get => _hasBluetooth;
        private set { if (Set(ref _hasBluetooth, value)) { Raise(nameof(NoBluetoothRadio)); Raise(nameof(BluetoothStateText)); Raise(nameof(IsBluetoothOffHintVisible)); } }
    }

    public bool NoBluetoothRadio => !HasBluetooth;

    public bool IsBluetoothOn
    {
        get => _isBluetoothOn;
        private set { if (Set(ref _isBluetoothOn, value)) { Raise(nameof(BluetoothStateText)); Raise(nameof(IsBluetoothOffHintVisible)); } }
    }

    public string BluetoothStateText => !HasBluetooth ? "Not available" : IsBluetoothOn ? "On" : "Off";

    /// <summary>True when the PC has Bluetooth but it's switched off (shows a hint in the window).</summary>
    public bool IsBluetoothOffHintVisible => HasBluetooth && !IsBluetoothOn;

    public bool HasNoBluetoothDevices => BluetoothDevices.Count == 0;

    public bool HasNoPrinters => Printers.Count == 0;

    public bool IsRefreshing
    {
        get => _isRefreshing;
        private set => Set(ref _isRefreshing, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => Set(ref _statusMessage, value);
    }

    /// <summary>
    /// Called before an action that makes Windows show its "allow changes?" prompt.
    /// The app uses it to explain, once, that clicking Yes is expected. Return false to cancel.
    /// </summary>
    public Func<bool>? BeforePermissionPrompt { get; set; }

    /// <summary>Raised after an action finishes (title, message), so the tray can show a notification.</summary>
    public event Action<string, string>? Notification;

    /// <summary>Raised whenever the overall state changes (used to update the tray icon).</summary>
    public event EventHandler? StateChanged;

    public async Task InitializeAsync()
    {
        try
        {
            await _bluetooth.InitializeAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = "Bluetooth isn't available: " + ex.Message;
        }

        _bluetooth.RadioStateChanged += (_, _) => _dispatcher.BeginInvoke(async () =>
        {
            UpdateRadio();
            await RefreshAsync(keepStatusMessage: true);
        });
        _bluetooth.ConnectionChanged += (item, connected) => _dispatcher.BeginInvoke(() =>
        {
            item.IsConnected = connected;
            SortBluetoothDevices();
            StateChanged?.Invoke(this, EventArgs.Empty);
        });

        await RefreshAsync();
    }

    private void UpdateRadio()
    {
        HasBluetooth = _bluetooth.HasRadio;
        IsBluetoothOn = _bluetooth.IsRadioOn;
    }

    /// <param name="keepStatusMessage">Leave the status line alone (used right after an action, so its result stays visible).</param>
    public async Task RefreshAsync(bool keepStatusMessage = false)
    {
        if (IsRefreshing) return;
        IsRefreshing = true;
        var problems = new List<string>();
        try
        {
            UpdateRadio();

            try
            {
                var devices = await _bluetooth.GetPairedDevicesAsync();
                Sync(BluetoothDevices, devices);
            }
            catch (Exception ex)
            {
                problems.Add("Bluetooth: " + ex.Message);
            }

            try
            {
                var printers = await Task.Run(_printers.GetPrinters);
                SyncPrinters(printers);
            }
            catch (Exception ex)
            {
                problems.Add("Printers: " + ex.Message);
            }

            Sync(AllDevices, BluetoothDevices.Cast<DeviceItemBase>().Concat(Printers).ToList());

            if (problems.Count > 0) StatusMessage = string.Join("  ", problems);
            else if (!keepStatusMessage) StatusMessage = $"Updated {DateTime.Now:t}";
        }
        finally
        {
            IsRefreshing = false;
            StateChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private static void Sync<T>(ObservableCollection<T> target, IReadOnlyList<T> source) where T : class
    {
        for (int i = target.Count - 1; i >= 0; i--)
            if (!source.Contains(target[i])) target.RemoveAt(i);

        for (int i = 0; i < source.Count; i++)
        {
            var existing = target.IndexOf(source[i]);
            if (existing == -1) target.Insert(i, source[i]);
            else if (existing != i) target.Move(existing, i);
        }
    }

    private void SortBluetoothDevices()
    {
        var sorted = BluetoothDevices
            .OrderByDescending(d => d.IsConnected)
            .ThenBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
        Sync(BluetoothDevices, sorted);
    }

    private void SyncPrinters(List<PrinterItem> fresh)
    {
        var ordered = new List<PrinterItem>();
        foreach (var p in fresh)
        {
            var existing = Printers.FirstOrDefault(x => x.Name == p.Name);
            if (existing != null)
            {
                existing.CopyFrom(p);
                ordered.Add(existing);
            }
            else
            {
                ordered.Add(p);
            }
        }
        Sync(Printers, ordered);
    }

    // ---------- Actions ----------

    public async Task SetBluetoothAsync(bool on)
    {
        if (_isTogglingRadio) return;
        _isTogglingRadio = true;
        try
        {
            await RunAsync(null, $"Bluetooth turned {(on ? "on" : "off")}.", () => _bluetooth.SetRadioAsync(on));
        }
        finally
        {
            _isTogglingRadio = false;
            UpdateRadio();
        }
    }

    public Task ToggleBluetoothAsync() => SetBluetoothAsync(!IsBluetoothOn);

    /// <summary>The one-click action: disconnect if connected, otherwise connect.</summary>
    public Task ToggleConnectionAsync(BluetoothDeviceItem device) =>
        device.IsConnected ? DisconnectAsync(device) : ConnectAsync(device);

    public Task DisconnectAsync(BluetoothDeviceItem device) =>
        ReadyForPermissionPrompt()
            ? RunAsync(device, $"{device.Name} is disconnected.", () => _bluetooth.DisconnectAsync(device))
            : Task.CompletedTask;

    public Task ConnectAsync(BluetoothDeviceItem device) =>
        ReadyForPermissionPrompt()
            ? RunAsync(device, $"Connecting to {device.Name}. Make sure it's turned on and nearby.", () => _bluetooth.ConnectAsync(device))
            : Task.CompletedTask;

    private bool ReadyForPermissionPrompt() =>
        Elevation.IsAdministrator || BeforePermissionPrompt?.Invoke() != false;

    public Task ForgetBluetoothAsync(BluetoothDeviceItem device) =>
        RunAsync(device, $"{device.Name} was removed from this PC.", () => _bluetooth.RemoveAsync(device));

    public Task SetDefaultPrinterAsync(PrinterItem printer) =>
        RunAsync(printer, $"{printer.Name} is now your default printer. Documents will print there.", () => _printers.SetDefaultAsync(printer.Name));

    public Task TogglePausePrinterAsync(PrinterItem printer) =>
        printer.IsPaused
            ? RunAsync(printer, $"{printer.Name} resumed.", () => _printers.ResumeAsync(printer.Name))
            : RunAsync(printer, $"{printer.Name} paused.", () => _printers.PauseAsync(printer.Name));

    public Task ClearPrinterQueueAsync(PrinterItem printer) =>
        RunAsync(printer, $"Cleared the print queue for {printer.Name}.", () => _printers.ClearQueueAsync(printer.Name));

    public Task PrintTestPageAsync(PrinterItem printer) =>
        RunAsync(printer, $"Test page sent to {printer.Name}.", () => _printers.PrintTestPageAsync(printer.Name));

    public Task ForgetPrinterAsync(PrinterItem printer) =>
        RunAsync(printer, $"{printer.Name} was removed from this PC.", () => _printers.RemoveAsync(printer.Name));

    public void OpenPrinterQueue(PrinterItem printer)
    {
        try { PrinterService.OpenQueue(printer.Name); }
        catch (Exception ex) { Report("Couldn't open the print queue", ex.Message); }
    }

    /// <summary>Called after a device was paired from the "Add a device" window.</summary>
    public void ReportPaired(string name)
    {
        Report("Device added", $"{name} was added.");
        _ = RefreshAsync(keepStatusMessage: true);
    }

    private async Task RunAsync(DeviceItemBase? item, string successMessage, Func<Task> action)
    {
        if (item is { IsBusy: true }) return;
        if (item != null) item.IsBusy = true;
        try
        {
            await action();
            Report("Done", successMessage);
        }
        catch (OperationCanceledException ex)
        {
            Report("Nothing was changed", ex.Message);
        }
        catch (Exception ex)
        {
            Report("That didn't work", ex.Message);
        }
        finally
        {
            if (item != null) item.IsBusy = false;
        }
        await RefreshAsync(keepStatusMessage: true);
    }

    private void Report(string title, string message)
    {
        StatusMessage = message;
        Notification?.Invoke(title, message);
    }

    public void Dispose() => _bluetooth.Dispose();
}
