namespace YPool.Client.Hosting;

/// <summary>How a window is shown on a page that fills a small screen (<see cref="PageWindowSystem.FillScreen"/>).</summary>
public enum PageWindowRole
{
    /// <summary>A window over the screens: centred, and zoomed to fit.</summary>
    Dialog,

    /// <summary>Covers the screen at its own size, zoomed to fit (a table: its game, until asked for the whole window).</summary>
    FixedScreen,

    /// <summary>Covers the screen, laid out for its size (the room).</summary>
    ResizableScreen,
}
