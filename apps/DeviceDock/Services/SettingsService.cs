using System;
using System.IO;
using System.Text.Json;

namespace DeviceDock.Services;

public enum ThemeChoice
{
    /// <summary>Follow Windows' light/dark setting (the default).</summary>
    MatchWindows,
    Light,
    Dark,
}

/// <summary>DeviceDock's own preferences, saved in %AppData%\DeviceDock\settings.json.</summary>
public sealed class AppSettings
{
    public ThemeChoice Theme { get; set; } = ThemeChoice.MatchWindows;

    /// <summary>Whether the "Windows will ask for permission, click Yes" note has been shown.</summary>
    public bool HasSeenPermissionNote { get; set; }

    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DeviceDock", "settings.json");

    public static AppSettings Load()
    {
        try
        {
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
