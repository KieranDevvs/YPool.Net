using System;
using System.IO;
using System.Text.Json;

namespace YPool.Client.Desktop;

/// <summary>Client settings saved between runs: <c>%APPDATA%/YPool/settings.json</c> (or the platform's equivalent).</summary>
internal sealed class DesktopSettings
{
    public bool SmoothMotion { get; set; }

    /// <summary>The shot recorder (the table window's Options) records shots.</summary>
    public bool ShotRecording { get; set; } = true;

    private static string FilePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "YPool", "settings.json");

    /// <summary>The servers remembered by their fingerprint (<c>--fingerprint remember</c>).</summary>
    internal static string KnownServersPath => Path.Combine(Path.GetDirectoryName(FilePath)!, "known-servers.txt");

    public static DesktopSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                return JsonSerializer.Deserialize(File.ReadAllText(FilePath), DesktopSettingsJson.Default.DesktopSettings) ?? new();
            }
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"cannot read {FilePath}: {exception.Message}");
        }

        return new();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, DesktopSettingsJson.Default.DesktopSettings));
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"cannot write {FilePath}: {exception.Message}");
        }
    }
}
