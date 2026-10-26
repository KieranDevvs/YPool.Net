namespace YPool.Client.Toolkit;

/// <summary>A top-level window as the platform shows it (an Avalonia window on desktop, a panel in a browser).</summary>
public interface INativeWindow
{
    string Title { get; set; }

    /// <summary>Shows the window with its canvas at the given logical size.</summary>
    void Show();

    void Hide();

    /// <summary>Closes and releases the window.</summary>
    void Close();

    void ToFront();

    /// <summary>The canvas's logical size changed (Java <c>pack</c> / <c>setSize</c>).</summary>
    void SetCanvasSize(int width, int height);

    void SetLocation(int x, int y);

    (int X, int Y) Location { get; }

    bool IsVisible { get; }
}
