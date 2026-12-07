using System;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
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

        _connected = CreateDeviceView(connected: true);
        _notConnected = CreateDeviceView(connected: false);
        ConnectedList.ItemsSource = _connected;
        NotConnectedList.ItemsSource = _notConnected;
        ConnectedList.GroupStyle.Add((GroupStyle)FindResource("DeviceGroupStyle"));
        NotConnectedList.GroupStyle.Add((GroupStyle)FindResource("DeviceGroupStyle"));
        UpdateSectionCounts();
    }

    private readonly ListCollectionView _connected;
    private readonly ListCollectionView _notConnected;

    /// <summary>
    /// One of the two lists: connected or not connected devices, grouped by type and sorted by name.
    /// "Live" filtering moves a device to the other list as soon as it connects or disconnects.
    /// </summary>
    private ListCollectionView CreateDeviceView(bool connected)
    {
        var view = new ListCollectionView(_hub.AllDevices)
        {
            Filter = item => ((DeviceItemBase)item).IsConnectedNow == connected,
            IsLiveFiltering = true,
            IsLiveSorting = true,
        };
        view.LiveFilteringProperties.Add(nameof(DeviceItemBase.IsConnectedNow));
        view.LiveSortingProperties.Add(nameof(DeviceItemBase.DisplayName));
        view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(DeviceItemBase.GroupLabel)));
        view.SortDescriptions.Add(new SortDescription(nameof(DeviceItemBase.GroupOrder), ListSortDirection.Ascending));
        view.SortDescriptions.Add(new SortDescription(nameof(DeviceItemBase.DisplayName), ListSortDirection.Ascending));
        ((INotifyCollectionChanged)view).CollectionChanged += (_, _) => UpdateSectionCounts();
        return view;
    }

    private void UpdateSectionCounts()
    {
        ConnectedCountText.Text = _connected.Count.ToString();
        NotConnectedCountText.Text = _notConnected.Count.ToString();
        ConnectedEmptyText.Visibility = _connected.IsEmpty ? Visibility.Visible : Visibility.Collapsed;
        NotConnectedEmptyText.Visibility = _notConnected.IsEmpty ? Visibility.Visible : Visibility.Collapsed;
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

    private async void BluetoothForget_Click(object sender, RoutedEventArgs e)
    {
        var device = ItemOf<BluetoothDeviceItem>(sender);
        if (Ask($"Forget {device.Name}?\n\nIt will be removed from this PC. To use it again, click \"Add a Bluetooth device\" and add it again.", "Forget device"))
            await _hub.ForgetBluetoothAsync(device);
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
        if (Ask($"Cancel every document waiting to print on {printer.Name}?\n\nThey won't be printed.", "Cancel documents"))
            await _hub.ClearPrinterQueueAsync(printer);
    }

    private async void PrinterTestPage_Click(object sender, RoutedEventArgs e) =>
        await _hub.PrintTestPageAsync(ItemOf<PrinterItem>(sender));

    private async void PrinterForget_Click(object sender, RoutedEventArgs e)
    {
        var printer = ItemOf<PrinterItem>(sender);
        if (Ask($"Forget {printer.Name}?\n\nIt will be removed from this PC. To use it again, click \"Add a printer\" and add it again.", "Forget printer"))
            await _hub.ForgetPrinterAsync(printer);
    }

    /// <summary>A plain Yes/No question. "No" is the safe default.</summary>
    private bool Ask(string question, string title) =>
        MessageBox.Show(this, question, title, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No)
            == MessageBoxResult.Yes;

    private void AddPrinter_Click(object sender, RoutedEventArgs e) => CurrentApp.ShowAddDevice(DiscoveryKind.Printers);

    private void PrinterSettings_Click(object sender, RoutedEventArgs e) => OpenUri("ms-settings:printers");

    internal static void OpenUri(string uri)
    {
        try { Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true }); }
        catch (Exception ex) { MessageBox.Show(ex.Message, "DeviceDock"); }
    }
}
