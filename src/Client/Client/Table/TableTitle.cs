using System.Text;
using YPool.Client.Toolkit;

namespace YPool.Client.Table;

/// <summary>
/// With popup tables off (the usual case), opens the table's own window
/// (<see cref="YahooTableFrame"/>: the window content with the <see cref="TableBanner"/> over its top)
/// and keeps its title ("Game: … - Room: … - Table: n - Host: …") up to date.
/// </summary>
public class TableTitle : ITableShell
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
        var content = _table!.GetTableControlContainer();
        _frame.Container!.Add(content, 1, 1, 0, 0, true);
        content.Add(new TableBanner(content, TableBanner.Image.Height), 0, 0, true);
        _frame.SetDefaultAction(_table.DefaultButton);
        _frame.Pack();
        _frame.SetVisible(true);
    }

    public void HandleUpdateTitle(string text)
    {
        if (_table is null)
        {
            return;
        }

        SetTitle(_table.GetId(text)?.Caption ?? text);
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
}
