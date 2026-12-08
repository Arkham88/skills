using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace DeviceFlow.Services;

public enum ThemeChoice
{
    /// <summary>Follow Windows' light/dark setting (the default).</summary>
    MatchWindows,
    Light,
    Dark,
}

/// <summary>DeviceFlow's own preferences, saved in %AppData%\DeviceFlow\settings.json.</summary>
public sealed class AppSettings
{
    public ThemeChoice Theme { get; set; } = ThemeChoice.MatchWindows;

    /// <summary>Whether the "Windows will ask for permission, click Yes" note has been shown.</summary>
    public bool HasSeenPermissionNote { get; set; }

    /// <summary>Names the user gave their devices, such as "Kitchen printer".
    /// Keys look like "bt:AABBCCDDEEFF" or "printer:HP OfficeJet Pro 9015e".</summary>
    public Dictionary<string, string> Nicknames { get; set; } = new();

    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DeviceFlow", "settings.json");

    // The app used to be called DeviceDock; its settings are picked up once so nicknames aren't lost.
    private static readonly string OldFilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DeviceDock", "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (!File.Exists(FilePath) && File.Exists(OldFilePath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                File.Copy(OldFilePath, FilePath);
            }

            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings();
        }
        catch
        {
            // A damaged settings file just means default settings.
        }
        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch
        {
            // Not being able to save preferences shouldn't stop the app.
        }
    }
}
