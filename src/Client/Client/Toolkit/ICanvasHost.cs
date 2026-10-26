namespace YPool.Client.Toolkit;

/// <summary>What a container is drawn on (Java's <c>YahooCanvas</c>): repaint requests and focus.</summary>
public interface ICanvasHost
{
    /// <summary>Java <c>canvas.repaint(x, y, w, h)</c>.</summary>
    void Repaint(int x, int y, int width, int height);

    /// <summary>Java <c>canvas.requestFocus()</c>.</summary>
    void RequestFocus();

    /// <summary>Java <c>canvas.invalidate()</c>: the preferred size may have changed.</summary>
    void InvalidateLayout();
}
