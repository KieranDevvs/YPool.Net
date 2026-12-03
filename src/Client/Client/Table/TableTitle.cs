using System.Collections.Generic;
using System.Text;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;
using YPool.Common.Protocol.Wire;

namespace YPool.Client.Table;

/// <summary>
/// With popup tables off (the usual case), opens the table's own window
/// (<see cref="YahooTableFrame"/>: the window content with the <see cref="TableBanner"/> over its top)
/// and keeps its title ("Game: … - Room: … - Table: n - Host: …") up to date.
/// </summary>
public class TableTitle : IYahooGamesTableListener
{
    private IGamesTable? _table;

    private YahooTableFrame? _frame;

    public TableTitle(IGamesTable table) => _table = table;

    /// <summary>The window, once created.</summary>
    public YahooTableFrame? Frame => _frame;

    public void HandleHide() => _frame?.SetVisible(false);

    public void HandleAddId(Id id)
    {
        if (_table is not null && id.Name == _table.MyId)
        {
            SetTitle(null);
        }
    }

    /// <remarks>The original slept 100 ms before hiding and before disposing the frame; this doesn't block.</remarks>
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

    /// <remarks>The original added the banner only for pool tables; every table here is a pool table.</remarks>
    public void HandleCreateFrame()
    {
        _frame = new YahooTableFrame(_table!);
        _frame.Container!.Add(_table!.GetTableControlContainer(), 1, 1, 0, 0, true);
        _frame.Container.Add(new TableBanner(_table.GetTableControlContainer(), TableBanner.Image.Height), 0, 0, true);
        _frame.SetDefaultAction(_table.DefaultButton);
        _frame.Pack();
        _frame.SetVisible(true);
    }

    public bool HandleEvent(UiEvent e) => false;

    public void HandleIterate()
    {
    }

    public bool HandleParseData(byte code, JavaDataReader input) => false;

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

    /// <summary>The window title, with the host's caption if given.</summary>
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

            title.Append(" - Table: ").Append(_table.Number);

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
