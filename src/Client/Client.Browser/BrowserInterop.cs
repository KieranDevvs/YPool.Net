using System;
using System.Runtime.InteropServices.JavaScript;

namespace YPool.Client.Browser;

/// <summary>The page's side (<c>wwwroot/ypool.js</c>): sound, storage, links and downloads.</summary>
internal static partial class BrowserInterop
{
    public const string Module = "ypool";

    /// <summary>The phone's screens (<c>wwwroot/phone.js</c>).</summary>
    public const string Phone = "phone";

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

    /// <summary>The browser asks before the page is closed or loaded again, while this is on.</summary>
    [JSImport("askBeforeLeaving", Module)]
    public static partial void AskBeforeLeaving(bool on);

    /// <summary>The page is on a touch screen (a phone or a tablet): the windows fill the screen.</summary>
    [JSImport("isTouchScreen", Module)]
    public static partial bool IsTouchScreen();

    /// <summary>The page can be made to fill the screen (it isn't already an installed, full-screen app).</summary>
    [JSImport("canFullscreen", Module)]
    public static partial bool CanFullscreen();

    /// <summary>
    /// Fills the screen now when answering a tap (browsers only allow it then), or else at the next tap; and again at
    /// the next tap whenever it's lost, until the player leaves it by the menu.
    /// </summary>
    [JSImport("enterFullscreen", Module)]
    public static partial void EnterFullscreen();

    /// <summary>Brings up the on-screen keyboard, typing into the page's own text input (see <see cref="PageKeyboard"/>).</summary>
    [JSImport("showKeyboard", Module)]
    public static partial void ShowKeyboard(string text, bool password, double top, double bottom,
        [JSMarshalAs<JSType.Function<JSType.String>>] Action<string> changed,
        [JSMarshalAs<JSType.Function>] Action enter,
        [JSMarshalAs<JSType.Function>] Action closed);

    [JSImport("setKeyboardText", Module)]
    public static partial void SetKeyboardText(string text);

    [JSImport("hideKeyboard", Module)]
    public static partial void HideKeyboard();

    /// <summary>Puts the phone's screens on the page. What the player does there comes back as what, to what, and a value.</summary>
    [JSImport("startPhone", Phone)]
    public static partial void StartPhone(string words, string pictures, [JSMarshalAs<JSType.Function<JSType.String, JSType.String, JSType.String>>] Action<string, string, string> act);

    /// <summary>A font file for the phone's screens.</summary>
    [JSImport("loadFont", Phone)]
    public static partial void LoadFont(string weight, byte[] file);

    [JSImport("showPhone", Phone)]
    public static partial void ShowPhone(string state);

    [JSImport("showCue", Phone)]
    public static partial void ShowCue(int pull, int markX, int markY);
}
