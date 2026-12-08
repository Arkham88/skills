namespace DeviceFlow.Models;

/// <summary>A paired Bluetooth device.</summary>
public sealed class BluetoothDeviceItem : DeviceItemBase
{
    private string _name;
    private bool _isConnected;
    private bool _isDisabled;

    public BluetoothDeviceItem(string id, string name, ulong address, bool isLowEnergy, DeviceType type)
        : base(type)
    {
        Id = id;
        _name = name;
        Address = address;
        IsLowEnergy = isLowEnergy;
    }

    /// <summary>Windows device id (used for pairing and unpairing).</summary>
    public string Id { get; }

    public ulong Address { get; }

    /// <summary>The address as 12 hex digits with no separators, the way it appears in Windows device instance ids.</summary>
    public string AddressHex => Address.ToString("X12");

    public bool IsLowEnergy { get; }

    public string Name
    {
        get => _name;
        set { if (Set(ref _name, value)) RaiseOriginalNameChanged(); }
    }

    public override string OriginalName => Name;

    /// <summary>Nicknames follow the device's Bluetooth address, so they survive re-pairing.</summary>
    public override string? NicknameKey => KeyFor(AddressHex);

    public static string KeyFor(string addressHex) => "bt:" + addressHex.ToUpperInvariant();

    public override bool IsConnectedNow => IsConnected;

    public bool IsConnected
    {
        get => _isConnected;
        set { if (Set(ref _isConnected, value)) RaiseStatus(); }
    }

    /// <summary>True when DeviceFlow (or the user) has turned the device off in Windows, which keeps it disconnected.</summary>
    public bool IsDisabled
    {
        get => _isDisabled;
        set { if (Set(ref _isDisabled, value)) RaiseStatus(); }
    }

    // Kept deliberately simple: whether the device is merely out of range or was switched off
    // by DeviceFlow, the fix is the same ("Connect"), so both just say "Not connected".
    public string StatusText => IsConnected ? "Connected" : "Not connected";

    /// <summary>Label for the one-click button.</summary>
    public string ActionText => IsBusy ? "Please wait…" : IsConnected ? "Disconnect" : "Connect";

    protected override void OnBusyChanged() => Raise(nameof(ActionText));

    private void RaiseStatus()
    {
        Raise(nameof(StatusText));
        Raise(nameof(ActionText));
        RaiseConnectionChanged();
    }
}
