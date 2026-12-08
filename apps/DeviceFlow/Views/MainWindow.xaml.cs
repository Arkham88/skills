using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using DeviceFlow.Models;
using DeviceFlow.Services;
using Windows.Devices.Enumeration;

namespace DeviceFlow.Views;

/// <summary>
/// The main window: Bluetooth on/off, "My Devices" (everything set up on this PC, with a
/// connected / not connected symbol) and "Other Devices" (nearby devices that can be added).
/// The window is closed, not hidden, when you close it, so it uses no memory or radio time
/// while you aren't looking at it.
/// </summary>
public partial class MainWindow : Window
{
    private readonly DeviceHub _hub;
    private readonly DiscoveryService _discovery;
    private readonly ListCollectionView _myDevices;
    private readonly ListCollectionView _otherDevices;

    public MainWindow(DeviceHub hub)
    {
        InitializeComponent();
        _hub = hub;
        DataContext = hub;
        RefreshStartupCheckBox();
        RefreshAppearance();
        if (CurrentApp.Theme is { } theme)
            theme.ThemeChanged += (_, _) => Dispatcher.Invoke(RefreshAppearance);

        _myDevices = CreateGroupedView(_hub.AllDevices);
        MyDevicesList.ItemsSource = _myDevices;
        MyDevicesList.GroupStyle.Add((GroupStyle)FindResource("DeviceGroupStyle"));

        _discovery = new DiscoveryService(Dispatcher);
        _otherDevices = CreateGroupedView(_discovery.Devices);
        OtherDevicesList.ItemsSource = _otherDevices;
        OtherDevicesList.GroupStyle.Add((GroupStyle)FindResource("DeviceGroupStyle"));
        _discovery.InitialScanCompleted += (_, _) => UpdateEmptyTexts();

        // Search for nearby devices only while this window is open; restart when Bluetooth is switched.
        _hub.PropertyChanged += Hub_PropertyChanged;
        Loaded += (_, _) => StartDiscovery();
        Closed += (_, _) =>
        {
            _hub.PropertyChanged -= Hub_PropertyChanged;
            _discovery.Dispose();
        };

        UpdateEmptyTexts();
    }

    private static App CurrentApp => (App)Application.Current;

    public void RefreshStartupCheckBox() => StartupCheckBox.IsChecked = StartupService.IsEnabled;

    /// <summary>A list grouped by device type ("Keyboards", "Printers"…) and sorted by name.</summary>
    private ListCollectionView CreateGroupedView(System.Collections.IList source)
    {
        var view = new ListCollectionView(source) { IsLiveSorting = true };
        view.LiveSortingProperties.Add(nameof(DeviceItemBase.DisplayName));
        view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(DeviceItemBase.GroupLabel)));
        view.SortDescriptions.Add(new SortDescription(nameof(DeviceItemBase.GroupOrder), ListSortDirection.Ascending));
        view.SortDescriptions.Add(new SortDescription(nameof(DeviceItemBase.DisplayName), ListSortDirection.Ascending));
        ((INotifyCollectionChanged)view).CollectionChanged += (_, _) => UpdateEmptyTexts();
        return view;
    }

    private void UpdateEmptyTexts()
    {
        if (MyDevicesEmptyText == null) return; // still loading
        MyDevicesEmptyText.Visibility = _myDevices.IsEmpty ? Visibility.Visible : Visibility.Collapsed;
        OtherDevicesEmptyText.Visibility = _otherDevices.IsEmpty ? Visibility.Visible : Visibility.Collapsed;
        OtherDevicesEmptyText.Text = _hub.IsBluetoothOn || !_hub.HasBluetooth
            ? "Looking for devices nearby… Make sure the device is turned on and in pairing mode."
            : "Bluetooth is off, so only network printers are shown. Turn Bluetooth on to find headphones, keyboards and mice.";
    }

    private void Hub_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DeviceHub.IsBluetoothOn) && IsLoaded)
            StartDiscovery();
    }

    private void StartDiscovery()
    {
        try
        {
            _discovery.Start(includeBluetooth: _hub.IsBluetoothOn);
            ScanProgress.Visibility = Visibility.Visible;
        }
        catch (Exception)
        {
            ScanProgress.Visibility = Visibility.Collapsed;
        }
        UpdateEmptyTexts();
    }

    private static T ItemOf<T>(object sender) => (T)((FrameworkElement)sender).DataContext;

    private async void Refresh_Click(object sender, RoutedEventArgs e)
    {
        await _hub.RefreshAsync();
        StartDiscovery();
    }

    private void StartupCheckBox_Click(object sender, RoutedEventArgs e) => CurrentApp.ToggleStartWithWindows();

    /// <summary>Shows which appearance is picked (also called when the tray menu changes it).</summary>
    public void RefreshAppearance()
    {
        var choice = CurrentApp.Theme?.Choice ?? ThemeChoice.MatchWindows;
        foreach (var radio in new[] { MatchWindowsRadio, LightRadio, DarkRadio })
            radio.IsChecked = (string)radio.Tag == choice.ToString();
    }

    private void Appearance_Click(object sender, RoutedEventArgs e)
    {
        var tag = (string)((RadioButton)sender).Tag;
        CurrentApp.Theme?.SetChoice(Enum.Parse<ThemeChoice>(tag));
    }

    // ---------- Renaming ----------

    private void Rename_Click(object sender, RoutedEventArgs e)
    {
        var device = ItemOf<DeviceItemBase>(sender);
        var name = DeviceNameWindow.ShowRename(this, device.DisplayName, device.OriginalName);
        if (name != null) _hub.SetNickname(device, name);
    }

    // ---------- Adding a nearby device ----------

    private async void Pair_Click(object sender, RoutedEventArgs e)
    {
        var device = ItemOf<DiscoveredDevice>(sender);
        var printersBefore = _hub.Printers.Select(p => p.Name).ToHashSet();
        var address = device.Type == DeviceType.Printer ? null : device.BluetoothAddressHex;

        device.IsBusy = true;
        device.StatusText = "";
        try
        {
            await DiscoveryService.PairAsync(device, PromptAsync);
        }
        catch (OperationCanceledException)
        {
            device.StatusText = "Not added. Click Add to try again.";
            device.IsBusy = false;
            return;
        }
        catch (Exception ex)
        {
            device.StatusText = ex.Message;
            device.IsBusy = false;
            return;
        }

        _discovery.Devices.Remove(device);
        var added = await _hub.FindNewlyAddedAsync(address, printersBefore);

        // The big green check, and the chance to give it a memorable name.
        var name = DeviceNameWindow.ShowAdded(this, added?.DisplayName ?? device.DisplayName);
        if (added != null && name != null)
            _hub.SetNickname(added, name);
    }

    /// <summary>Asks the user to confirm a pairing number, or to type a PIN, when the device requires it.</summary>
    private Task<PairingAnswer> PromptAsync(DevicePairingKinds kind, string? pin) =>
        Dispatcher.InvokeAsync(() =>
        {
            switch (kind)
            {
                case DevicePairingKinds.DisplayPin:
                    // Show the number without blocking, so the user can type it on the device.
                    Dispatcher.BeginInvoke(() => MessageBox.Show(this,
                        $"Type this number on the device, then press Enter on it:\n\n{pin}",
                        "Type this number", MessageBoxButton.OK, MessageBoxImage.Information));
                    return new PairingAnswer(true);

                case DevicePairingKinds.ConfirmPinMatch:
                    var match = MessageBox.Show(this,
                        $"Does the device show this number?\n\n{pin}\n\nClick Yes if it matches.",
                        "Check the number", MessageBoxButton.YesNo, MessageBoxImage.Question);
                    return new PairingAnswer(match == MessageBoxResult.Yes);

                case DevicePairingKinds.ProvidePin:
                    var entered = PinDialog.Ask(this);
                    return entered == null ? new PairingAnswer(false) : new PairingAnswer(true, entered);

                default:
                    return new PairingAnswer(true);
            }
        }).Task;

    private void WindowsSettings_Click(object sender, RoutedEventArgs e) => OpenUri("ms-settings:bluetooth");

    // ---------- Bluetooth ----------

    private async void BluetoothToggle_Click(object sender, RoutedEventArgs e)
    {
        var toggle = (CheckBox)sender;
        var wantOn = toggle.IsChecked == true;
        // The switch shows the real radio state. SetCurrentValue keeps the binding in place
        // (assigning IsChecked directly would break it), so the switch only moves once Windows confirms.
        toggle.SetCurrentValue(ToggleButton.IsCheckedProperty, _hub.IsBluetoothOn);
        await _hub.SetBluetoothAsync(wantOn);
        toggle.SetCurrentValue(ToggleButton.IsCheckedProperty, _hub.IsBluetoothOn);
    }

    private async void BluetoothPrimary_Click(object sender, RoutedEventArgs e) =>
        await _hub.ToggleConnectionAsync(ItemOf<BluetoothDeviceItem>(sender));

    private async void BluetoothForget_Click(object sender, RoutedEventArgs e)
    {
        var device = ItemOf<BluetoothDeviceItem>(sender);
        if (Ask($"Forget {device.DisplayName}?\n\nIt will be removed from this PC. To use it again, find it under Other Devices and click Add.", "Forget device"))
            await _hub.ForgetBluetoothAsync(device);
    }

    // ---------- Printers ----------

    private async void PrinterDefault_Click(object sender, RoutedEventArgs e) =>
        await _hub.SetDefaultPrinterAsync(ItemOf<PrinterItem>(sender));

    private async void PrinterPause_Click(object sender, RoutedEventArgs e) =>
        await _hub.TogglePausePrinterAsync(ItemOf<PrinterItem>(sender));

    private void PrinterMore_Click(object sender, RoutedEventArgs e)
    {
        var button = (Button)sender;
        var menu = button.ContextMenu;
        menu.DataContext = button.DataContext;
        menu.PlacementTarget = button;
        menu.Placement = PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    private void PrinterQueue_Click(object sender, RoutedEventArgs e) =>
        _hub.OpenPrinterQueue(ItemOf<PrinterItem>(sender));

    private async void PrinterClear_Click(object sender, RoutedEventArgs e)
    {
        var printer = ItemOf<PrinterItem>(sender);
        if (Ask($"Cancel every document waiting to print on {printer.DisplayName}?\n\nThey won't be printed.", "Cancel documents"))
            await _hub.ClearPrinterQueueAsync(printer);
    }

    private async void PrinterTestPage_Click(object sender, RoutedEventArgs e) =>
        await _hub.PrintTestPageAsync(ItemOf<PrinterItem>(sender));

    private async void PrinterForget_Click(object sender, RoutedEventArgs e)
    {
        var printer = ItemOf<PrinterItem>(sender);
        if (Ask($"Forget {printer.DisplayName}?\n\nIt will be removed from this PC. To use it again, find it under Other Devices and click Add.", "Forget printer"))
            await _hub.ForgetPrinterAsync(printer);
    }

    /// <summary>A plain Yes/No question. "No" is the safe default.</summary>
    private bool Ask(string question, string title) =>
        MessageBox.Show(this, question, title, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No)
            == MessageBoxResult.Yes;

    internal static void OpenUri(string uri)
    {
        try { Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true }); }
        catch (Exception ex) { MessageBox.Show(ex.Message, "DeviceFlow"); }
    }
}
