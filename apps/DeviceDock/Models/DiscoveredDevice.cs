using Windows.Devices.Enumeration;

namespace DeviceDock.Models;

/// <summary>A nearby device that is not paired yet, shown in the "Add a device" window.</summary>
public sealed class DiscoveredDevice : DeviceItemBase
{
    private string _name;
    private string _statusText = "";

    public DiscoveredDevice(DeviceInformation info, string kindText, string glyph)
    {
        Info = info;
        _name = info.Name;
        KindText = kindText;
        Glyph = glyph;
    }

    public DeviceInformation Info { get; }

    public string Name
    {
        get => _name;
        set => Set(ref _name, value);
    }

    public string KindText { get; }

    public string Glyph { get; }

    public string StatusText
    {
        get => _statusText;
        set => Set(ref _statusText, value);
    }
}
