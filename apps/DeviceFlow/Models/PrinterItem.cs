using System.Collections.Generic;

namespace DeviceFlow.Models;

/// <summary>An installed printer.</summary>
public sealed class PrinterItem : DeviceItemBase
{
    private bool _isDefault;
    private bool _isPaused;
    private bool _isOffline;
    private bool _isNetwork;
    private int _jobCount;
    private string _state = "Ready";

    public PrinterItem(string name) : base(DeviceType.Printer) => Name = name;

    public string Name { get; }

    public override string OriginalName => Name;

    public override string? NicknameKey => KeyFor(Name);

    public static string KeyFor(string printerName) => "printer:" + printerName;

    /// <summary>A printer counts as connected when Windows can reach it (it isn't offline).</summary>
    public override bool IsConnectedNow => !IsOffline;

    public bool IsDefault
    {
        get => _isDefault;
        set { if (Set(ref _isDefault, value)) { Raise(nameof(CanSetDefault)); Raise(nameof(StatusText)); } }
    }

    public bool CanSetDefault => !IsDefault;

    public bool IsPaused
    {
        get => _isPaused;
        set { if (Set(ref _isPaused, value)) { Raise(nameof(PauseActionText)); Raise(nameof(StatusText)); } }
    }

    public bool IsOffline
    {
        get => _isOffline;
        set { if (Set(ref _isOffline, value)) { Raise(nameof(StatusText)); RaiseConnectionChanged(); } }
    }

    public bool IsNetwork
    {
        get => _isNetwork;
        set => Set(ref _isNetwork, value);
    }

    public int JobCount
    {
        get => _jobCount;
        set { if (Set(ref _jobCount, value)) Raise(nameof(StatusText)); }
    }

    /// <summary>Printer status reported by Windows, such as "Ready" or "Printing".</summary>
    public string State
    {
        get => _state;
        set { if (Set(ref _state, value)) Raise(nameof(StatusText)); }
    }

    public string PauseActionText => IsBusy ? "Please wait…" : IsPaused ? "Resume" : "Pause";

    protected override void OnBusyChanged() => Raise(nameof(PauseActionText));

    /// <summary>A short, plain-language status, with a hint about what to do when something's wrong.</summary>
    public string StatusText
    {
        get
        {
            var parts = new List<string>();
            if (IsDefault) parts.Add("Default printer");
            parts.Add(IsPaused ? "Paused (click Resume to print)"
                : IsOffline ? "Offline (is it turned on?)"
                : State);
            if (JobCount > 0) parts.Add(JobCount == 1 ? "1 document waiting" : $"{JobCount} documents waiting");
            return string.Join(" · ", parts);
        }
    }

    /// <summary>Copies the latest values from a freshly read item, so the UI row updates in place.</summary>
    public void CopyFrom(PrinterItem other)
    {
        IsDefault = other.IsDefault;
        IsPaused = other.IsPaused;
        IsOffline = other.IsOffline;
        IsNetwork = other.IsNetwork;
        JobCount = other.JobCount;
        State = other.State;
    }
}
