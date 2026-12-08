using System;
using System.Collections.Generic;
using System.Linq;
using System.Management;
using System.Threading.Tasks;
using DeviceFlow.Models;
using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;
using Windows.Devices.Radios;

namespace DeviceFlow.Services;

/// <summary>
/// Bluetooth radio on/off, the list of paired devices, and connect / disconnect / remove.
/// </summary>
/// <remarks>
/// Windows has no public API to disconnect a paired device without unpairing it.
/// DeviceFlow instead turns off (disables) the device's entries in Device Manager,
/// which drops the connection but keeps the pairing. Turning them back on lets Windows reconnect.
/// Changing Device Manager entries needs administrator rights, so Windows asks with a UAC prompt.
/// </remarks>
public sealed class BluetoothService : IDisposable
{
    private const int ExitNoDeviceEntries = 3;

    private Radio? _radio;

    // Device objects are kept alive so their ConnectionStatusChanged events keep firing.
    private readonly Dictionary<string, (IDisposable Device, BluetoothDeviceItem Item)> _known = new();

    public event EventHandler? RadioStateChanged;

    /// <summary>
    /// Raised on a background thread when a device connects (true) or disconnects (false).
    /// The receiver applies the change to the item on the UI thread, because the window
    /// regroups its lists when an item changes.
    /// </summary>
    public event Action<BluetoothDeviceItem, bool>? ConnectionChanged;

    public bool HasRadio => _radio != null;

    public bool IsRadioOn => _radio?.State == RadioState.On;

    public async Task InitializeAsync()
    {
        await Radio.RequestAccessAsync();
        var radios = await Radio.GetRadiosAsync();
        _radio = radios.FirstOrDefault(r => r.Kind == RadioKind.Bluetooth);
        if (_radio != null)
            _radio.StateChanged += (_, _) => RadioStateChanged?.Invoke(this, EventArgs.Empty);
    }

    public async Task SetRadioAsync(bool on)
    {
        if (_radio == null)
            throw new InvalidOperationException("This PC has no Bluetooth radio.");

        var result = await _radio.SetStateAsync(on ? RadioState.On : RadioState.Off);
        if (result != RadioAccessStatus.Allowed)
            throw new InvalidOperationException(
                "Windows didn't allow DeviceFlow to change Bluetooth. Check that 'Let apps control device radios' is on in Settings > Privacy & security > Radios.");
    }

    /// <summary>Returns the paired devices. The same item objects are returned on every call, so the UI can update rows in place.</summary>
    public async Task<IReadOnlyList<BluetoothDeviceItem>> GetPairedDevicesAsync()
    {
        var seenIds = new HashSet<string>();
        var result = new List<BluetoothDeviceItem>();

        // Classic Bluetooth (headphones, speakers, keyboards, phones…)
        foreach (var info in await DeviceInformation.FindAllAsync(BluetoothDevice.GetDeviceSelectorFromPairingState(true)))
        {
            seenIds.Add(info.Id);
            var item = await GetOrCreateClassicAsync(info);
            if (item != null) result.Add(item);
        }

        // Bluetooth Low Energy (mice, pens, fitness devices…)
        foreach (var info in await DeviceInformation.FindAllAsync(BluetoothLEDevice.GetDeviceSelectorFromPairingState(true)))
        {
            seenIds.Add(info.Id);
            var item = await GetOrCreateLowEnergyAsync(info);
            // Dual-mode devices show up as both kinds; list them once.
            if (item != null && !result.Any(r => r.Address == item.Address)) result.Add(item);
        }

        foreach (var gone in _known.Keys.Where(id => !seenIds.Contains(id)).ToList())
        {
            _known[gone].Device.Dispose();
            _known.Remove(gone);
        }

        var disabledIds = await Task.Run(GetDisabledBluetoothInstanceIds);
        foreach (var item in result)
            item.IsDisabled = disabledIds.Any(id => id.Contains(item.AddressHex, StringComparison.OrdinalIgnoreCase));

        return result.OrderByDescending(i => i.IsConnected).ThenBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    private async Task<BluetoothDeviceItem?> GetOrCreateClassicAsync(DeviceInformation info)
    {
        if (_known.TryGetValue(info.Id, out var known))
        {
            known.Item.IsConnected = ((BluetoothDevice)known.Device).ConnectionStatus == BluetoothConnectionStatus.Connected;
            return known.Item;
        }

        try
        {
            var device = await BluetoothDevice.FromIdAsync(info.Id);
            if (device == null) return null;

            var item = new BluetoothDeviceItem(info.Id, NameOf(info, device.Name), device.BluetoothAddress,
                isLowEnergy: false, DeviceTypes.FromClassOfDevice(device.ClassOfDevice))
            {
                IsConnected = device.ConnectionStatus == BluetoothConnectionStatus.Connected,
            };
            device.ConnectionStatusChanged += (d, _) =>
                ConnectionChanged?.Invoke(item, d.ConnectionStatus == BluetoothConnectionStatus.Connected);
            _known[info.Id] = (device, item);
            return item;
        }
        catch
        {
            return null; // Device went away or Windows refused access; skip it.
        }
    }

    private async Task<BluetoothDeviceItem?> GetOrCreateLowEnergyAsync(DeviceInformation info)
    {
        if (_known.TryGetValue(info.Id, out var known))
        {
            known.Item.IsConnected = ((BluetoothLEDevice)known.Device).ConnectionStatus == BluetoothConnectionStatus.Connected;
            return known.Item;
        }

        try
        {
            var device = await BluetoothLEDevice.FromIdAsync(info.Id);
            if (device == null) return null;

            var item = new BluetoothDeviceItem(info.Id, NameOf(info, device.Name), device.BluetoothAddress,
                isLowEnergy: true, DeviceTypes.FromAppearance(device.Appearance))
            {
                IsConnected = device.ConnectionStatus == BluetoothConnectionStatus.Connected,
            };
            device.ConnectionStatusChanged += (d, _) =>
                ConnectionChanged?.Invoke(item, d.ConnectionStatus == BluetoothConnectionStatus.Connected);
            _known[info.Id] = (device, item);
            return item;
        }
        catch
        {
            return null;
        }
    }

    private static string NameOf(DeviceInformation info, string deviceName) =>
        !string.IsNullOrWhiteSpace(info.Name) ? info.Name
        : !string.IsNullOrWhiteSpace(deviceName) ? deviceName
        : "Unnamed device";

    /// <summary>Device Manager entries for Bluetooth devices that are currently disabled (error code 22).</summary>
    private static List<string> GetDisabledBluetoothInstanceIds()
    {
        var ids = new List<string>();
        try
        {
            using var searcher = new ManagementObjectSearcher(
                "SELECT DeviceID FROM Win32_PnPEntity WHERE ConfigManagerErrorCode = 22 AND (DeviceID LIKE 'BTHENUM%' OR DeviceID LIKE 'BTHLE%')");
            foreach (var entry in searcher.Get())
                using (entry)
                    if (entry["DeviceID"] is string id) ids.Add(id);
        }
        catch (ManagementException)
        {
            // If WMI is unavailable we simply can't show the "Turned off" state.
        }
        return ids;
    }

    /// <summary>Disconnects the device by turning off its Device Manager entries (asks for admin rights).</summary>
    public Task DisconnectAsync(BluetoothDeviceItem item) =>
        RunPnpScriptAsync(item, "Disable-PnpDevice");

    /// <summary>Turns the device's entries back on (or off and on again), which makes Windows reconnect to it.</summary>
    public Task ConnectAsync(BluetoothDeviceItem item) =>
        item.IsDisabled
            ? RunPnpScriptAsync(item, "Enable-PnpDevice")
            : RunPnpScriptAsync(item, "Disable-PnpDevice", "Start-Sleep -Seconds 2", "Enable-PnpDevice");

    private static async Task RunPnpScriptAsync(BluetoothDeviceItem item, params string[] steps)
    {
        var script = $@"
$addr = {Elevation.PsQuote(item.AddressHex)}
$entries = Get-PnpDevice -ErrorAction SilentlyContinue |
    Where-Object {{ ($_.InstanceId -like 'BTHENUM*' -or $_.InstanceId -like 'BTHLE*') -and $_.InstanceId -like ""*$addr*"" }}
if (-not $entries) {{ exit {ExitNoDeviceEntries} }}
";
        foreach (var step in steps)
        {
            script += step.StartsWith("Start-Sleep", StringComparison.Ordinal)
                ? step + "\n"
                : $"$entries | {step} -Confirm:$false -ErrorAction SilentlyContinue\n";
        }
        script += "exit 0\n";

        var exitCode = await Elevation.RunPowerShellAsync(script, elevated: true);
        if (exitCode == ExitNoDeviceEntries)
            throw new InvalidOperationException($"Windows has no device entries for {item.Name}. Try removing and re-adding it.");
        if (exitCode != 0)
            throw new InvalidOperationException($"Windows couldn't change {item.Name} (error {exitCode}).");
    }

    /// <summary>Unpairs (forgets) the device.</summary>
    public async Task RemoveAsync(BluetoothDeviceItem item)
    {
        var info = await DeviceInformation.CreateFromIdAsync(item.Id);
        var result = await info.Pairing.UnpairAsync();
        if (result.Status is not (DeviceUnpairingResultStatus.Unpaired or DeviceUnpairingResultStatus.AlreadyUnpaired))
            throw new InvalidOperationException($"Windows couldn't remove {item.Name} ({result.Status}).");

        if (_known.Remove(item.Id, out var known))
            known.Device.Dispose();
    }

    public void Dispose()
    {
        foreach (var (device, _) in _known.Values)
            device.Dispose();
        _known.Clear();
    }
}
