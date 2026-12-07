using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace DeviceDock.Models;

/// <summary>Minimal INotifyPropertyChanged base class.</summary>
public abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        Raise(name!);
        return true;
    }

    protected void Raise(string name) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

/// <summary>
/// A device row in the main window (a Bluetooth device or a printer). It can show a "Please wait…"
/// state while an action runs, and knows its type so the window can group it.
/// </summary>
public abstract class DeviceItemBase : ObservableObject
{
    protected DeviceItemBase(DeviceType type) => Type = type;

    public DeviceType Type { get; }

    /// <summary>The group heading, such as "Keyboards".</summary>
    public string GroupLabel => DeviceTypes.GroupLabel(Type);

    public int GroupOrder => DeviceTypes.Order(Type);

    public string Glyph => DeviceTypes.Glyph(Type);

    public abstract string DisplayName { get; }

    /// <summary>Decides whether the device is listed under "Connected devices" or "Not connected devices".</summary>
    public abstract bool IsConnectedNow { get; }

    private bool _isBusy;

    public bool IsBusy
    {
        get => _isBusy;
        set
        {
            if (!Set(ref _isBusy, value)) return;
            Raise(nameof(IsIdle));
            OnBusyChanged();
        }
    }

    /// <summary>Lets rows update labels such as "Please wait…" while busy.</summary>
    protected virtual void OnBusyChanged() { }

    public bool IsIdle => !_isBusy;
}
