using YPool.Client.Drawing;

namespace YPool.Client.Pool;

/// <summary>What <see cref="TableColorEditor"/> calls on its owner (Java: <c>YahooPoolTable</c>).</summary>
public interface ITableColorEditorOwner
{
    /// <summary>Java <c>setCustomTableColorPanelVisible</c>: the close box hides the panel (false).</summary>
    void SetCustomTableColorPanelVisible(bool visible);

    /// <summary>Java <c>handleCustomTableColorChange</c>: a slider changed the colour.</summary>
    void HandleCustomTableColorChange(RgbColor color);
}
