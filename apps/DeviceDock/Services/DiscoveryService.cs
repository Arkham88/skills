using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Threading;
using DeviceDock.Models;
using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;

namespace DeviceDock.Services;

/// <summary>The user's answer to a pairing request: accept or not, plus a PIN when the device asks for one.</summary>
public readonly record struct PairingAnswer(bool Accept, string? Pin = null);

/// <summary>
/// Finds nearby devices that aren't set up yet, for the "Other Devices" list, and pairs them.
/// Bluetooth: classic and Low Energy devices in pairing mode.
/// Printers: network printers that announce themselves with WSD (Web Services for Devices).
/// Searching uses the radio, so the main window only runs it while it's open.
/// </summary>
public sealed class DiscoveryService : IDisposable
{
    // Association-endpoint protocol id for WSD devices, which is how most network printers announce themselves.
    private const string WsdProtocolId = "{782232aa-a2f9-4993-971b-aedc551346b0}";

    private const string CodMajorProperty = "System.Devices.Aep.Bluetooth.Cod.Major";

    private static readonly string[] BasicProperties =
    {
        "System.Devices.Aep.IsPresent",
        "System.Devices.Aep.Category",
    };

    // Also asks for the Bluetooth "major class" (audio, phone, peripheral…), so found devices can show their type.
    private static readonly string[] ExtraProperties = { BasicProperties[0], BasicProperties[1], CodMajorProperty };

    private readonly Dispatcher _dispatcher;
    private readonly List<DeviceWatcher> _watchers = new();
    private readonly Dictionary<string, DiscoveredDevice> _byId = new();
    private int _running;

    public DiscoveryService(Dispatcher dispatcher) => _dispatcher = dispatcher;

    public ObservableCollection<DiscoveredDevice> Devices { get; } = new();

    /// <summary>Raised on the UI thread when every watcher has finished its first full pass.</summary>
    public event EventHandler? InitialScanCompleted;

    public bool IsRunning => _watchers.Count > 0;

    /// <param name="includeBluetooth">False while Bluetooth is off: then only network printers are searched for.</param>
    public void Start(bool includeBluetooth)
    {
        Stop();

        if (includeBluetooth)
        {
            AddWatcher(BluetoothDevice.GetDeviceSelectorFromPairingState(false), "Bluetooth device", DeviceType.Other, null);
            AddWatcher(BluetoothLEDevice.GetDeviceSelectorFromPairingState(false), "Bluetooth device", DeviceType.Other, null);
        }

        var wsd = $"System.Devices.Aep.ProtocolId:=\"{WsdProtocolId}\" AND System.Devices.Aep.IsPaired:=System.StructuredQueryType.Boolean#False";
        AddWatcher(wsd, "Network printer", DeviceType.Printer, IsPrinterCategory);

        _running = _watchers.Count;
        foreach (var w in _watchers) w.Start();
    }

    private static bool IsPrinterCategory(DeviceInformation info)
    {
        if (!info.Properties.TryGetValue("System.Devices.Aep.Category", out var value) || value is not string[] categories)
            return true; // Category unknown: show it rather than hide a printer.
        return categories.Any(c => c.StartsWith("PrintFax", StringComparison.OrdinalIgnoreCase));
    }

    private void AddWatcher(string selector, string kindText, DeviceType type, Func<DeviceInformation, bool>? filter)
    {
        DeviceWatcher watcher;
        try
        {
            watcher = DeviceInformation.CreateWatcher(selector, ExtraProperties, DeviceInformationKind.AssociationEndpoint);
        }
        catch (ArgumentException)
        {
            // Older Windows versions may not know the class-of-device property; search without it.
            watcher = DeviceInformation.CreateWatcher(selector, BasicProperties, DeviceInformationKind.AssociationEndpoint);
        }

        watcher.Added += (_, info) => _dispatcher.BeginInvoke(() =>
        {
            // Skip unnamed devices and ones that can't be added (beacons, other people's
            // devices that aren't in pairing mode), so the list stays short and useful.
            if (string.IsNullOrWhiteSpace(info.Name) || _byId.ContainsKey(info.Id) || !info.Pairing.CanPair) return;
            if (filter != null && !filter(info)) return;
            var deviceType = type == DeviceType.Other ? TypeFromMajorClass(info) : type;
            var label = deviceType == DeviceType.Other ? kindText : DeviceTypes.GroupLabel(deviceType);
            var device = new DiscoveredDevice(info, label, deviceType);
            _byId[info.Id] = device;
            Devices.Add(device);
        });

        watcher.Updated += (_, update) => _dispatcher.BeginInvoke(() =>
        {
            if (_byId.TryGetValue(update.Id, out var device))
            {
                device.Info.Update(update);
                device.Name = device.Info.Name;
            }
        });

        watcher.Removed += (_, update) => _dispatcher.BeginInvoke(() =>
        {
            if (_byId.Remove(update.Id, out var device) && !device.IsBusy)
                Devices.Remove(device);
        });

        watcher.EnumerationCompleted += (_, _) => _dispatcher.BeginInvoke(() =>
        {
            if (--_running == 0) InitialScanCompleted?.Invoke(this, EventArgs.Empty);
        });

        _watchers.Add(watcher);
    }

    /// <summary>
    /// A rough type from the Bluetooth major class (1 computer, 2 phone, 4 audio, 5 peripheral, 6 printer/imaging).
    /// Peripherals stay "Other" because the major class alone can't tell a keyboard from a mouse.
    /// </summary>
    private static DeviceType TypeFromMajorClass(DeviceInformation info)
    {
        if (!info.Properties.TryGetValue(CodMajorProperty, out var value) || value == null) return DeviceType.Other;
        int major;
        try { major = Convert.ToInt32(value); }
        catch { return DeviceType.Other; }
        return major switch
        {
            1 => DeviceType.Computer,
            2 => DeviceType.Phone,
            4 => DeviceType.Audio,
            6 => DeviceType.Printer,
            _ => DeviceType.Other,
        };
    }

    public void Stop()
    {
        foreach (var w in _watchers)
        {
            if (w.Status is DeviceWatcherStatus.Started or DeviceWatcherStatus.EnumerationCompleted)
                w.Stop();
        }
        _watchers.Clear();
        _byId.Clear();
        Devices.Clear();
    }

    /// <summary>Pairs a device. <paramref name="prompt"/> is called when the device needs a confirmation or a PIN.</summary>
    public static async Task PairAsync(DiscoveredDevice device, Func<DevicePairingKinds, string?, Task<PairingAnswer>> prompt)
    {
        var pairing = device.Info.Pairing;
        if (pairing.IsPaired) return;
        if (!pairing.CanPair)
            throw new InvalidOperationException($"{device.Name} can't be paired right now. Make sure it's in pairing mode.");

        var custom = pairing.Custom;
        async void OnPairingRequested(DeviceInformationCustomPairing sender, DevicePairingRequestedEventArgs args)
        {
            var deferral = args.GetDeferral();
            try
            {
                var answer = args.PairingKind == DevicePairingKinds.ConfirmOnly
                    ? new PairingAnswer(true)
                    : await prompt(args.PairingKind, args.Pin);

                if (!answer.Accept) return;
                if (args.PairingKind == DevicePairingKinds.ProvidePin) args.Accept(answer.Pin ?? "");
                else args.Accept();
            }
            finally
            {
                deferral.Complete();
            }
        }

        custom.PairingRequested += OnPairingRequested;
        try
        {
            var kinds = DevicePairingKinds.ConfirmOnly | DevicePairingKinds.DisplayPin
                      | DevicePairingKinds.ConfirmPinMatch | DevicePairingKinds.ProvidePin;
            var result = await custom.PairAsync(kinds, DevicePairingProtectionLevel.Default);

            switch (result.Status)
            {
                case DevicePairingResultStatus.Paired:
                case DevicePairingResultStatus.AlreadyPaired:
                    return;
                case DevicePairingResultStatus.PairingCanceled:
                case DevicePairingResultStatus.RejectedByHandler:
                    throw new OperationCanceledException("Pairing was cancelled.");
                case DevicePairingResultStatus.AuthenticationFailure:
                case DevicePairingResultStatus.AuthenticationTimeout:
                    throw new InvalidOperationException("The PIN or confirmation didn't match. Try again.");
                default:
                    throw new InvalidOperationException($"Couldn't pair with {device.Name} ({result.Status}). Make sure it's on and in pairing mode.");
            }
        }
        finally
        {
            custom.PairingRequested -= OnPairingRequested;
        }
    }

    public void Dispose() => Stop();
}
