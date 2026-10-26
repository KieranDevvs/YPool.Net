using YPool.Client.Toolkit;

namespace YPool.Client.Table;

/// <summary>
/// Java <c>y.ycontrols.YahooTableFrame</c>: the table's window (with popup tables off, TableTitle opens one per
/// table). Closing it leaves the table; focus changes are reported to the table ('0' got, '1' lost).
/// </summary>
public class YahooTableFrame : YahooFrame
{
    /// <summary>Java <c>table</c>.</summary>
    private IGamesTable? _table;

    public YahooTableFrame(IGamesTable table)
        : base(table.Applet.Processor)
    {
        _table = table;
    }

    protected override void Close()
    {
        if (_table is not null)
        {
            _table.Exit();
            _table = null;
        }
    }

    protected override void DoGotFocus() => _table?.Send('0');

    protected override void DoLostFocus() => _table?.Send('1');
}
