namespace YPool.Client.Toolkit;

/// <summary>Creates platform windows for frames.</summary>
public interface IWindowSystem
{
    INativeWindow CreateWindow(YahooFrame frame, CanvasSurface surface);

    /// <summary>The logical screen size.</summary>
    (int Width, int Height) ScreenSize { get; }

    /// <summary>A table's window fills the screen with the game alone, as on a phone.</summary>
    bool ShowsGamesAlone => false;

    /// <summary>
    /// The page itself shows the room, every question and what is round a table's game (<see cref="Phone.PhoneScreen"/>). Only the table
    /// with its balls is drawn.
    /// </summary>
    bool HasPhoneScreen => false;
}
