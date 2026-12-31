using System;
using System.Threading.Tasks;
using YPool.Client.Drawing;

namespace YPool.Client.Room;

/// <summary>Things the original applet asked its browser or runtime to do, which the platform provides.</summary>
public static class ClientPlatform
{
    /// <summary>Open a web page.</summary>
    public static Action<string>? OpenUrl { get; set; }

    /// <summary>Plays a bundled sound by name (e.g. "cue").</summary>
    public static Action<string>? PlaySound { get; set; }

    /// <summary>The logical screen size.</summary>
    public static Func<(int Width, int Height)>? ScreenSize { get; set; }

    /// <summary>
    /// The room was closed (its window's close button, or Exit Games). In the browser the page went away with the
    /// applet; a desktop host ends the program.
    /// </summary>
    public static Action? Exit { get; set; }

    /// <summary>Loads the page again, and with it the newest client. Unset: there is no page.</summary>
    public static Action? Reload { get; set; }

    /// <summary>
    /// Whether the player is to be asked before the page is closed or loaded again: that would leave a rated game of theirs. Called when it
    /// changes. Unset: there is no page.
    /// </summary>
    public static Action<bool>? AskBeforeLeaving { get; set; }

    /// <summary>
    /// Starts loading an image and calls the callback with it once loaded (at once, if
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
