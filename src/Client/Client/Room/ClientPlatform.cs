using System;
using System.Threading.Tasks;
using YPool.Client.Drawing;

namespace YPool.Client.Room;

/// <summary>Things the applet asked its browser or the JVM to do, which the platform provides.</summary>
public static class ClientPlatform
{
    /// <summary>Java <c>showDocument(url, target)</c>: open a web page.</summary>
    public static Action<string>? OpenUrl { get; set; }

    /// <summary>Java <c>playSound</c>: plays a sound by its applet path (e.g. "yog/resource/pool/cue.au").</summary>
    public static Action<string>? PlaySound { get; set; }

    /// <summary>The logical screen size (Java <c>Toolkit.getScreenSize</c>).</summary>
    public static Func<(int Width, int Height)>? ScreenSize { get; set; }

    /// <summary>
    /// The room was closed (its window's close button, or Exit Games). In the browser the page went away with the
    /// applet; a desktop host ends the program.
    /// </summary>
    public static Action? Exit { get; set; }

    /// <summary>
    /// Java <c>getImage(url)</c>: starts loading an image and calls the callback with it once loaded (at once, if
    /// the platform has it already; never, if it fails). Unset: images never load.
    /// </summary>
    public static Action<string, Action<PixelImage>>? LoadImage { get; set; }

    /// <summary>
    /// Offers to save a file (the shot recorder's exports): a suggested name and the contents; returns where it was
    /// saved, or null if the user cancelled. Unset: saving isn't available.
    /// </summary>
    public static Func<string, byte[], Task<string?>>? SaveFile { get; set; }

    /// <summary>Asks for a file to open (the shot recorder's imports); returns its contents, or null if cancelled.</summary>
    public static Func<Task<byte[]?>>? OpenFile { get; set; }
}
