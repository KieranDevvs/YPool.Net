namespace YPool.Client.Toolkit;

/// <summary>What a container is drawn on (its canvas): repaint requests and focus.</summary>
public interface ICanvasHost
{
    void Repaint(int x, int y, int width, int height);

    void RequestFocus();

    /// <summary>The preferred size may have changed.</summary>
    void InvalidateLayout();
}
