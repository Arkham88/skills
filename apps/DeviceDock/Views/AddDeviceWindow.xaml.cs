using System;
using System.Collections.Specialized;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Data;
using DeviceDock.Models;
using DeviceDock.Services;
using Windows.Devices.Enumeration;

namespace DeviceDock.Views;

/// <summary>Lists nearby devices that aren't paired yet, with a one-click "Add" button for each.</summary>
public partial class AddDeviceWindow : Window
{
    private readonly DeviceHub _hub;
    private readonly DiscoveryKind _kind;
    private readonly DiscoveryService _discovery;

    public AddDeviceWindow(DeviceHub hub, DiscoveryKind kind)
    {
        InitializeComponent();
        _hub = hub;
        _kind = kind;
        _discovery = new DiscoveryService(Dispatcher);

        if (kind == DiscoveryKind.Bluetooth)
        {
            Title = HeadingText.Text = "Add a Bluetooth device";
            HintText.Text = "Turn on your device and put it in pairing mode (usually by holding its power or Bluetooth button). It will appear below.";
            EmptyText.Text = "Nothing found yet. Make sure the device is in pairing mode and close to this PC.";
        }
        else
        {
            Title = HeadingText.Text = "Add a printer";
            HintText.Text = "Showing printers on your network and nearby Bluetooth printers. Make sure the printer is on and connected to the same Wi-Fi network.";
            EmptyText.Text = "No new printers found. Some printers only show up in Windows settings; use the link below.";
        }

        DeviceList.ItemsSource = _discovery.Devices;
        _discovery.Devices.CollectionChanged += Devices_CollectionChanged;
        _discovery.InitialScanCompleted += (_, _) => UpdateScanText(finished: true);

        Loaded += (_, _) => StartScan();
        Closed += (_, _) => _discovery.Dispose();
    }

    private void StartScan()
    {
        if (_kind == DiscoveryKind.Bluetooth && !_hub.IsBluetoothOn)
        {
            ScanText.Text = "Bluetooth is off. Turn it on to look for devices.";
            ScanProgress.Visibility = Visibility.Collapsed;
            return;
        }

        try
        {
            _discovery.Start(_kind);
        }
        catch (Exception ex)
        {
            ScanText.Text = "Couldn't search for devices: " + ex.Message;
            ScanProgress.Visibility = Visibility.Collapsed;
        }
    }

    private void Devices_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) => UpdateScanText(finished: false);

    private bool _scanFinished;

    private void UpdateScanText(bool finished)
    {
        _scanFinished |= finished;
        var count = _discovery.Devices.Count;
        ScanText.Text = count switch
        {
            0 => _scanFinished ? "Still looking…" : "Looking for devices…",
            1 => "1 device found. Still looking…",
            _ => $"{count} devices found. Still looking…",
        };
        EmptyText.Visibility = _scanFinished && count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void Pair_Click(object sender, RoutedEventArgs e)
    {
        var device = (DiscoveredDevice)((FrameworkElement)sender).DataContext;
        device.IsBusy = true;
        device.StatusText = "";
        try
        {
            await DiscoveryService.PairAsync(device, PromptAsync);
            _discovery.Devices.Remove(device);
            _hub.ReportPaired(device.Name);
        }
        catch (OperationCanceledException)
        {
            device.StatusText = "Cancelled";
        }
        catch (Exception ex)
        {
            device.StatusText = ex.Message;
        }
        finally
        {
            device.IsBusy = false;
        }
    }

    /// <summary>Asks the user to confirm a pairing code, or to type a PIN, when the device requires it.</summary>
    private Task<PairingAnswer> PromptAsync(DevicePairingKinds kind, string? pin) =>
        Dispatcher.InvokeAsync(() =>
        {
            switch (kind)
            {
                case DevicePairingKinds.DisplayPin:
                    // Show the PIN without blocking, so the user can type it on the device.
                    Dispatcher.BeginInvoke(() => MessageBox.Show(this,
                        $"Type this PIN on the device, then press Enter on it:\n\n{pin}",
                        "Pairing PIN", MessageBoxButton.OK, MessageBoxImage.Information));
                    return new PairingAnswer(true);

                case DevicePairingKinds.ConfirmPinMatch:
                    var match = MessageBox.Show(this,
                        $"Does the device show this code?\n\n{pin}",
                        "Confirm pairing code", MessageBoxButton.YesNo, MessageBoxImage.Question);
                    return new PairingAnswer(match == MessageBoxResult.Yes);

                case DevicePairingKinds.ProvidePin:
                    var entered = PinDialog.Ask(this);
                    return entered == null ? new PairingAnswer(false) : new PairingAnswer(true, entered);

                default:
                    return new PairingAnswer(true);
            }
        }).Task;

    private void Settings_Click(object sender, RoutedEventArgs e) =>
        MainWindow.OpenUri(_kind == DiscoveryKind.Bluetooth ? "ms-settings:bluetooth" : "ms-settings:printers");

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}

/// <summary>True when a string is not empty (used to show pairing errors on a row).</summary>
public sealed class NonEmptyConverter : IValueConverter
{
    public static readonly NonEmptyConverter Instance = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is string s && s.Length > 0;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
