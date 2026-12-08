using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace DeviceFlow.Models;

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

    /// <summary>The name the device itself reports (for printers, the Windows printer name).</summary>
    public abstract string OriginalName { get; }

    /// <summary>Where this device's nickname is stored in the settings file, or null if it can't have one.</summary>
    public abstract string? NicknameKey { get; }

    private string? _nickname;

    /// <summary>A name the user chose, such as "Grandma's headphones". Kept only in DeviceFlow's settings.</summary>
    public string? Nickname
    {
        get => _nickname;
        set
        {
            var clean = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
            if (!Set(ref _nickname, clean)) return;
            Raise(nameof(DisplayName));
            Raise(nameof(HasNickname));
        }
    }

    public bool HasNickname => Nickname != null;

    /// <summary>The name shown everywhere in DeviceFlow: the nickname if there is one.</summary>
    public string DisplayName => Nickname ?? OriginalName;

    /// <summary>For the "(original name)" hint under a renamed device.</summary>
    protected void RaiseOriginalNameChanged()
    {
        Raise(nameof(OriginalName));
        Raise(nameof(DisplayName));
    }

    /// <summary>True when the device is connected and ready (a printer: switched on and reachable).
    /// Shown as the green check beside the device.</summary>
    public abstract bool IsConnectedNow { get; }

    public string ConnectionText => IsConnectedNow ? "Connected" : "Not connected";

    protected void RaiseConnectionChanged()
    {
        Raise(nameof(IsConnectedNow));
        Raise(nameof(ConnectionText));
    }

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
