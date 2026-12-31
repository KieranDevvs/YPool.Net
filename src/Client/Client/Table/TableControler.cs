using YPool.Client.Toolkit;

namespace YPool.Client.Table;

/// <summary>
/// With popup tables on (the table shown inside the applet page), shows the
/// table's window content in the applet, and the room again when leaving.
/// </summary>
public class TableControler : ITableShell
{
    private IGamesTable? _table;

    public TableControler(IGamesTable table) => _table = table;

    public void HandleHide() => _table?.Applet.AddComponent(null);

    public void HandleAddId(Id id)
    {
    }

    public void HandleClose()
    {
        _table?.Applet.AddComponent(null);
        _table = null;
    }

    public void HandleCreateFrame() => _table!.Applet.AddComponent(_table.GetTableControlContainer());

    public void HandleUpdateTitle(string text)
    {
    }
}
