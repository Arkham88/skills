namespace DeviceDock.Models;

/// <summary>A paired Bluetooth device.</summary>
public sealed class BluetoothDeviceItem : DeviceItemBase
{
    private string _name;
    private bool _isConnected;
    private bool _isDisabled;

    public BluetoothDeviceItem(string id, string name, ulong address, bool isLowEnergy, string glyph)
    {
        Id = id;
        _name = name;
        Address = address;
        IsLowEnergy = isLowEnergy;
        Glyph = glyph;
    }

    /// <summary>Windows device id (used for pairing and unpairing).</summary>
    public string Id { get; }

    public ulong Address { get; }

    /// <summary>The address as 12 hex digits with no separators, the way it appears in Windows device instance ids.</summary>
    public string AddressHex => Address.ToString("X12");

    public bool IsLowEnergy { get; }

    /// <summary>A Segoe MDL2 / Fluent icon character.</summary>
    public string Glyph { get; }

    public string Name
    {
        get => _name;
        set => Set(ref _name, value);
    }

    public bool IsConnected
    {
        get => _isConnected;
        set { if (Set(ref _isConnected, value)) RaiseStatus(); }
    }

    /// <summary>True when DeviceDock (or the user) has turned the device off in Windows, which keeps it disconnected.</summary>
    public bool IsDisabled
    {
        get => _isDisabled;
        set { if (Set(ref _isDisabled, value)) RaiseStatus(); }
    }

    public string StatusText =>
        IsDisabled ? "Turned off"
        : IsConnected ? "Connected"
        : "Paired, not connected";

    /// <summary>Label for the one-click button.</summary>
    public string ActionText => IsConnected ? "Disconnect" : "Connect";

    private void RaiseStatus()
    {
        Raise(nameof(StatusText));
        Raise(nameof(ActionText));
    }
}
