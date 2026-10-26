using System;
using System.Runtime.InteropServices.JavaScript;

namespace YPool.Client.Browser;

/// <summary>The page's side (<c>wwwroot/ypool.js</c>): sound, storage, links and downloads.</summary>
internal static partial class BrowserInterop
{
    public const string Module = "ypool";

    [JSImport("globalThis.location.href")]
    public static partial string PageAddress();

    [JSImport("setTitle", Module)]
    public static partial void SetTitle(string title);

    /// <summary>Keeps a decoded sound (16-bit little-endian mono samples) for <see cref="PlaySound"/>.</summary>
    [JSImport("registerSound", Module)]
    public static partial void RegisterSound(string key, [JSMarshalAs<JSType.MemoryView>] Span<byte> samples, int sampleRate);

    /// <summary>Plays a registered sound, restarting it if it's playing.</summary>
    [JSImport("playSound", Module)]
    public static partial void PlaySound(string key);

    [JSImport("getSetting", Module)]
    public static partial string? GetSetting(string key);

    [JSImport("setSetting", Module)]
    public static partial void SetSetting(string key, string value);

    [JSImport("openUrl", Module)]
    public static partial void OpenUrl(string url);

    /// <summary>Saves a file the browser's way: a download.</summary>
    [JSImport("download", Module)]
    public static partial void Download(string name, string contentType, [JSMarshalAs<JSType.MemoryView>] Span<byte> data);

    [JSImport("reload", Module)]
    public static partial void Reload();
}
