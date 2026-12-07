using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using DeviceDock.Models;
using DeviceDock.Services;
using DeviceDock.Tray;

namespace DeviceDock.Views;

public partial class MainWindow : Window
{
    private readonly DeviceHub _hub;

    public MainWindow(DeviceHub hub)
    {
        InitializeComponent();
        _hub = hub;
        DataContext = hub;
        SetWindowIcon();
        RefreshStartupCheckBox();
    }

    private static App CurrentApp => (App)Application.Current;

    private void SetWindowIcon()
    {
        // Not disposed: the window keeps using the icon handle.
        var icon = IconFactory.Create(active: true, size: 64);
        Icon = Imaging.CreateBitmapSourceFromHIcon(icon.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
    }

    public void RefreshStartupCheckBox() => StartupCheckBox.IsChecked = StartupService.IsEnabled;

    // Closing the window keeps the app running in the tray.
    protected override void OnClosing(CancelEventArgs e)
    {
        if (!CurrentApp.IsExiting)
        {
            e.Cancel = true;
            Hide();
        }
        base.OnClosing(e);
    }

    private static T ItemOf<T>(object sender) => (T)((FrameworkElement)sender).DataContext;

    private async void Refresh_Click(object sender, RoutedEventArgs e) => await _hub.RefreshAsync();

    private void StartupCheckBox_Click(object sender, RoutedEventArgs e) => CurrentApp.ToggleStartWithWindows();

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

    private async void BluetoothRemove_Click(object sender, RoutedEventArgs e)
    {
        var device = ItemOf<BluetoothDeviceItem>(sender);
        var answer = MessageBox.Show(this,
            $"Remove {device.Name}?\n\nYou'll need to pair it again to use it with this PC.",
            "Remove device", MessageBoxButton.OKCancel, MessageBoxImage.Question, MessageBoxResult.Cancel);
        if (answer == MessageBoxResult.OK)
            await _hub.RemoveBluetoothAsync(device);
    }

    private void AddBluetooth_Click(object sender, RoutedEventArgs e) => CurrentApp.ShowAddDevice(DiscoveryKind.Bluetooth);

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
        var answer = MessageBox.Show(this, $"Cancel every document waiting to print on {printer.Name}?",
            "Clear print queue", MessageBoxButton.OKCancel, MessageBoxImage.Question, MessageBoxResult.Cancel);
        if (answer == MessageBoxResult.OK)
            await _hub.ClearPrinterQueueAsync(printer);
    }

    private async void PrinterTestPage_Click(object sender, RoutedEventArgs e) =>
        await _hub.PrintTestPageAsync(ItemOf<PrinterItem>(sender));

    private async void PrinterRemove_Click(object sender, RoutedEventArgs e)
    {
        var printer = ItemOf<PrinterItem>(sender);
        var answer = MessageBox.Show(this, $"Remove {printer.Name} from this PC?",
            "Remove printer", MessageBoxButton.OKCancel, MessageBoxImage.Question, MessageBoxResult.Cancel);
        if (answer == MessageBoxResult.OK)
            await _hub.RemovePrinterAsync(printer);
    }

    private void AddPrinter_Click(object sender, RoutedEventArgs e) => CurrentApp.ShowAddDevice(DiscoveryKind.Printers);

    private void PrinterSettings_Click(object sender, RoutedEventArgs e) => OpenUri("ms-settings:printers");

    internal static void OpenUri(string uri)
    {
        try { Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true }); }
        catch (Exception ex) { MessageBox.Show(ex.Message, "DeviceDock"); }
    }
}
