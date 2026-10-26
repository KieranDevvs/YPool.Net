namespace YPool.Client.Toolkit;

/// <summary>Creates platform windows for frames.</summary>
public interface IWindowSystem
{
    INativeWindow CreateWindow(YahooFrame frame, CanvasSurface surface);

    /// <summary>The logical screen size (Java <c>Toolkit.getScreenSize</c>).</summary>
    (int Width, int Height) ScreenSize { get; }
}
