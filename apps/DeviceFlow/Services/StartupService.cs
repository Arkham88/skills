using System;
using Microsoft.Win32;

namespace DeviceFlow.Services;

/// <summary>Starts DeviceFlow in the tray when you sign in to Windows (per user, no admin needed).</summary>
public static class StartupService
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "DeviceFlow";

    /// <summary>The app's previous name. A "Start with Windows" entry under that name is moved to the new one.</summary>
    private const string OldValueName = "DeviceDock";

    /// <summary>
    /// If "Start with Windows" was turned on under the old name (DeviceDock), points it at this app instead,
    /// so the old program doesn't start and this one does.
    /// </summary>
    public static void MigrateFromOldName()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
            if (key?.GetValue(OldValueName) == null) return;
            key.DeleteValue(OldValueName, throwOnMissingValue: false);
            key.SetValue(ValueName, $"\"{Environment.ProcessPath}\" --tray");
        }
        catch
        {
            // Not being able to tidy up the old entry shouldn't stop the app.
        }
    }

    public static bool IsEnabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(ValueName) != null;
        }
    }

    public static void SetEnabled(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled)
            key.SetValue(ValueName, $"\"{Environment.ProcessPath}\" --tray");
        else
            key.DeleteValue(ValueName, throwOnMissingValue: false);
    }
}
