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

/// <summary>A row in the UI that can show a "working…" state while an action runs.</summary>
public abstract class DeviceItemBase : ObservableObject
{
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
