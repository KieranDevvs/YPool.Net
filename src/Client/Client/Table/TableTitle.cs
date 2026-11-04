using System.Collections.Generic;
using System.Text;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;
using YPool.Common.Protocol.Wire;

namespace YPool.Client.Table;

/// <summary>
/// Java <c>y.ycontrols.TableTitle</c>: with popup tables off (the usual case), opens the table's own window
/// (<see cref="YahooTableFrame"/>: the window content with the <see cref="PoolTopMessageOverlay"/> over its top)
/// and keeps its title ("Game: … - Room: … - Table: n - Host: …") up to date.
/// </summary>
public class TableTitle : IYahooGamesTableListener
{
    /// <summary>Java <c>table</c>.</summary>
    private IGamesTable? _table;

    /// <summary>Java <c>frame</c>.</summary>
    private YahooTableFrame? _frame;

    public TableTitle(IGamesTable table) => _table = table;

    /// <summary>The window (Java <c>frame</c>), once created.</summary>
    public YahooTableFrame? Frame => _frame;

    public void HandleHide() => _frame?.SetVisible(false);

    public void HandleAddId(Id id)
    {
        if (_table is not null && id.Name == _table.GetMyId())
        {
            SetTitle(null);
        }
    }

    /// <remarks>Java slept 100 ms before hiding and before disposing the frame; the port doesn't block.</remarks>
    public void HandleClose()
    {
        if (_frame is not null)
        {
            _frame.SetVisible(false);
            _frame.Dispose();
            _frame = null;
        }

        _table = null;
    }

    /// <remarks>Java adds the overlay only for <c>y.po.YahooPoolTable</c> / <c>y.po2.YahooPoolTable</c>; every C# table is a pool table.</remarks>
    public void HandleCreateFrame()
    {
        _frame = new YahooTableFrame(_table!);
        _frame.Container!.Add(_table!.GetTableControlContainer(), 1, 1, 0, 0, true);
        _frame.Container.Add(new PoolTopMessageOverlay(_table.GetTableControlContainer(), 64), 0, 0, true);
        _frame.SetDefaultAction(_table.GetDefaultButton());
        _frame.Pack();
        _frame.SetVisible(true);
    }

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
        if (_table is null)
        {
            return;
        }

        var id = _table.GetId(text)!;
        SetTitle(id.Caption);
    }

    public void Initialize()
    {
    }

    public void HandleTick(int remainingMs)
    {
    }

    /// <summary>Java <c>setTitle</c>: the window title, with the host's caption if given.</summary>
    internal void SetTitle(string? hostName)
    {
        if (_frame is not null)
        {
            var roomLabel = _table!.Applet.Label;

            if (roomLabel is null || roomLabel.Length == 0)
            {
                roomLabel = _table.Applet.PageTitle;
            }

            var title = new StringBuilder();
            title.Append("Game: ").Append(_table.Applet.PageTitle);

            if (roomLabel is not null && roomLabel.Length > 0)
            {
                title.Append(" - Room: ").Append(roomLabel);
            }

            title.Append(" - Table: ").Append(_table.GetNumber());

            if (hostName is not null && hostName.Length > 0)
            {
                title.Append(" - Host: ").Append(hostName);
            }

            _frame.Title = title.ToString();
        }
    }

    public bool CanExit() => true;

    public bool CanStand() => true;
}
