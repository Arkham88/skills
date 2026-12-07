using Windows.Devices.Enumeration;

namespace DeviceDock.Models;

/// <summary>A nearby device that is not paired yet, shown in the "Add a device" window.</summary>
public sealed class DiscoveredDevice : DeviceItemBase
{
    private string _name;
    private string _statusText = "";

    public DiscoveredDevice(DeviceInformation info, string kindText, DeviceType type)
        : base(type)
    {
        Info = info;
        _name = info.Name;
        KindText = kindText;
    }

    public DeviceInformation Info { get; }

    public string Name
    {
        get => _name;
        set => Set(ref _name, value);
    }

    public string KindText { get; }

    public override string DisplayName => Name;

    public override bool IsConnectedNow => false;

    /// <summary>A problem to show under the name (empty when there's none).</summary>
    public string StatusText
    {
        get => _statusText;
        set { if (Set(ref _statusText, value)) { Raise(nameof(SubText)); Raise(nameof(HasProblem)); } }
    }

    public bool HasProblem => StatusText.Length > 0;

    /// <summary>The line under the name: the problem if there is one, otherwise the kind of device.</summary>
    public string SubText => HasProblem ? StatusText : KindText;

    public string ButtonText => IsBusy ? "Adding…" : "Add";

    protected override void OnBusyChanged() => Raise(nameof(ButtonText));
}
