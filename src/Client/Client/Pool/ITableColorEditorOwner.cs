using YPool.Client.Drawing;

namespace YPool.Client.Pool;

/// <summary>What <see cref="TableColorEditor"/> calls on its owner.</summary>
public interface ITableColorEditorOwner
{
    /// <summary>The close box hides the panel (false).</summary>
    void SetCustomTableColorPanelVisible(bool visible);

    /// <summary>A slider changed the colour.</summary>
    void HandleCustomTableColorChange(RgbColor color);
}
