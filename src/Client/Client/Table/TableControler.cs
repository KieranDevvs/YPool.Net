using System.Collections.Generic;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;
using YPool.Common.Protocol.Wire;

namespace YPool.Client.Table;

/// <summary>
/// Java <c>y.yutils.TableControler</c>: with popup tables on (the table shown inside the applet page), shows the
/// table's window content in the applet, and the room again when leaving.
/// </summary>
public class TableControler : IYahooGamesTableListener
{
    /// <summary>Java <c>table</c>.</summary>
    private IGamesTable? _table;

    public TableControler(IGamesTable table) => _table = table;

    public void HandleHide() => _table!.Applet.AddComponent(null);

    public void HandleAddId(Id id)
    {
    }

    public void HandleClose() => _table = null;

    public void HandleCreateFrame() => _table!.Applet.AddComponent(_table.GetTableControlContainer());

    public bool HandleEvent(UiEvent e) => false;

    public void HandleIterate()
    {
    }

    public bool HandleParseData(byte code, WireReader input) => false;

    public void HandleSetProperties(IReadOnlyDictionary<string, string> properties)
    {
    }

    public void HandleStand(int index)
    {
    }

    public void HandleStart()
    {
    }

    public void HandleStop(IWireSerializable? data)
    {
    }

    public void HandleUpdateTitle(string text)
    {
    }

    public void Initialize()
    {
    }

    public void HandleTick(int remainingMs)
    {
    }

    public bool CanExit() => true;

    public bool CanStand() => true;
}
