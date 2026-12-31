using YPool.Client.Toolkit;

namespace YPool.Client.Table;

/// <summary>What a table's content is shown in: a window of its own (<see cref="TableTitle"/>), or the room's page (<see cref="TableControler"/>).</summary>
public interface ITableShell
{
    /// <summary>The content exists: show it.</summary>
    void HandleCreateFrame();

    /// <summary>The player is leaving the table.</summary>
    void HandleHide();

    /// <summary>The table has closed.</summary>
    void HandleClose();

    /// <summary>A player joined the table.</summary>
    void HandleAddId(Id id);

    /// <summary>The host changed (the host's name).</summary>
    void HandleUpdateTitle(string text);
}
