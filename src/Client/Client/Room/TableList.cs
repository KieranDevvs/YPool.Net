using System;
using System.Collections.Generic;
using System.Linq;
using YPool.Client.Core.Text;
using YPool.Client.Drawing;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;
using YPool.Common.Pool.Kernel;

namespace YPool.Client.Room;

/// <summary>
/// The room's list of tables. Each table is a framed block: its number, a cell per
/// seat (a JOIN button, or who sits there), the Watch button, who is watching, and an options line. The open
/// tables come first. A click on JOIN or Watch sends an action event with a <see cref="TableListAction"/>; a click
/// on a seated player's name sends a <see cref="ListSelectEvent"/> event with the name as its argument.
/// </summary>
public class TableList : YahooList
{
    /// <summary>The cells' grey.</summary>
    private static readonly RgbColor CellColor = new(0xdcdcdc);

    /// <summary>The lines between cells.</summary>
    private static readonly RgbColor LineColor = new(0x999999);

    /// <summary>Where the options line starts.</summary>
    private const int OptionsLeft = 36;

    private readonly RoomApplet _applet;

    /// <summary>The tables in display order.</summary>
    private readonly List<RoomTable> _tables = [];

    /// <summary>The seats' columns in the header.</summary>
    private readonly YahooLabel?[] _seatLabels;

    /// <summary>The Watch button's face, a caption (<see cref="string"/>) or a <see cref="PixelImage"/>.</summary>
    private readonly object _watchFace;

    /// <summary>The row of the table the mouse went down on, or -1.</summary>
    private int _pressedRow;

    /// <summary>The seat the mouse went down on (-1: Watch).</summary>
    private int _pressedSeat;

    /// <summary>The options line's height.</summary>
    private int _optionsHeight;

    /// <summary>A seat row's height.</summary>
    private int _rowHeight;

    /// <summary>The options line's font (8 point).</summary>
    private Font _optionsFont = DefaultFont;

    private FontMetrics _metrics = null!;

    private FontMetrics _optionsMetrics = null!;

    /// <param name="applet">The room.</param>
    /// <param name="watchFace">The Watch button's caption (<see cref="string"/>) or image (<see cref="PixelImage"/>).</param>
    /// <param name="watchersCaption">The header over the watchers column.</param>
    public TableList(RoomApplet applet, object watchFace, string watchersCaption)
    {
        _pressedRow = -1;
        SetBackColor(RgbColor.White);
        _watchFace = watchFace;
        _applet = applet;
        _seatLabels = new YahooLabel?[PoolTableOptions.SeatCount];

        var header = new YahooControl();
        Add(header, 2, 1, 0, 0, false);
        var color = applet.GetYahooColor("yahoo.games.tablelist_bg", 0xffffcc);
        var color1 = applet.GetYahooColor("yahoo.games.tablelist_fg", 0);
        header.SetBackColor(color);
        header.SetForeColor(color1);

        var tableLabel = new YahooLabel(applet.LookupString(TextId.TableColumn), TextAlignment.Left, 32);
        header.Add(tableLabel, 1, 1, 0, 0);
        var watchLabel = new YahooLabel("", TextAlignment.Left, 40);
        header.Add(watchLabel, 1, 1, 1, 0);

        const int seatColumnCount = PoolTableOptions.SeatCount;

        for (var k = 0; k < seatColumnCount; k++)
        {
            _seatLabels[k] = new YahooLabel("", TextAlignment.Center, 78);
            header.Add(_seatLabels[k]!, 1, 1, 2 + k, 0);
        }

        var watchersLabel = new YahooLabel(watchersCaption, TextAlignment.Left, 1);
        header.Add(watchersLabel, 1, 1, 2 + seatColumnCount, 0, true);
    }

    /// <summary>The tables in display order (open tables first, then by number).</summary>
    public IReadOnlyList<RoomTable> Tables => _tables;

    /// <summary>A seat row's height (known once attached).</summary>
    public int RowHeight => _rowHeight;

    /// <summary>A new table (or one to place again).</summary>
    public virtual void Add(RoomTable table)
    {
        table.ListGroup = SortGroup(table);
        var index = FindInsertIndex(table);
        _tables.Insert(index, table);
        LayoutTables();

        if (_pressedRow != -1 && _pressedRow >= index)
        {
            _pressedRow++;
        }

        InsertSpace(table.ListTop, table.ListHeight);
    }

    public override void CanvasMouseDown(MouseEvent e, int x, int y)
    {
        if (HitTest(x, y) is { } hit)
        {
            _pressedRow = hit.Row;
            _pressedSeat = hit.Seat;
            Invalidate();
        }
    }

    public override void CanvasMouseUp(MouseEvent e, int x, int y)
    {
        UiEvent? event1 = null;

        if (HitTest(x, y) is { } hit && hit.Row == _pressedRow && hit.Seat == _pressedSeat)
        {
            var table = _tables[_pressedRow];

            if (_pressedSeat == -1 ? _applet.MayWatch(table) : table.Sit[_pressedSeat] is null && _applet.MayPlay(table, _pressedSeat))
            {
                event1 = new ActionEvent(this, new TableListAction(_tables[_pressedRow], _pressedSeat));
            }
            else if (_pressedSeat != -1 && table.Sit[_pressedSeat] is { } id)
            {
                event1 = new ListSelectEvent(this, id.Name);
            }
        }

        _pressedRow = -1;
        Invalidate();

        if (event1 is not null)
        {
            DoEvent(event1);
        }
    }

    public override int CanvasHeight => 10;

    public override int CanvasWidth => 10;

    /// <summary>Clear everything (disconnected).</summary>
    public virtual void ClearAll()
    {
        _tables.Clear();
        _pressedRow = -1;
        ClearContent();
    }

    /// <summary>
    /// Paints seat <paramref name="seat"/> (-1: the Watch button) of the table at
    /// <paramref name="top"/> (<paramref name="row"/> in the list; <paramref name="seatsHeight"/> = its seat rows'
    /// height).
    /// </summary>
    private void PaintSeat(YahooGraphics graphics, int top, RoomTable table, int row, int seat, int seatsHeight)
    {
        if (seat == -1)
        {
            graphics.SetColor(CellColor);
            graphics.FillRectangle(33, top, 39, seatsHeight - 1);
            graphics.SetColor(RgbColor.LightGray);

            if (_applet.MayWatch(table))
            {
                graphics.Fill3DRectangle(33, top, 39, seatsHeight - 1, !(_pressedRow == row && _pressedSeat == -1));
                graphics.SetColor(RgbColor.Black);

                if (_watchFace is PixelImage image)
                {
                    graphics.DrawImage(image, 32 + (40 - image.Width) / 2, top + (seatsHeight - image.Height) / 2);
                }
                else
                {
                    var watchText = (string)_watchFace;
                    graphics.DrawString(watchText, 32 + (40 - _metrics.StringWidth(watchText)) / 2, top + (seatsHeight + _metrics.Ascent) / 2);
                }
            }
        }
        else
        {
            var seatRow = seat / table.ListColumns;
            var seatColumn = seat % table.ListColumns;
            var cellLeft = 72 + seatColumn * 78;

            if (seat < table.SeatCount)
            {
                if (table.Sit[seat] is not null || !_applet.MayPlay(table, seat))
                {
                    graphics.SetColor(CellColor);
                    graphics.FillRectangle(cellLeft + 1, top + seatRow * _rowHeight, 77, _rowHeight - 1);

                    if (table.Sit[seat] is { } id)
                    {
                        var square = SquareWidth(id);
                        var textX = DrawSeatText(graphics, top, seatRow, seatColumn, FitText(id.Caption, _metrics, 78 - square), square,
                            _pressedRow != row || _pressedSeat != seat ? RgbColor.Black : RgbColor.Red);

                        if (id.Color is not null)
                        {
                            graphics.SetColor(id.Color);
                            graphics.FillRectangle(textX - 10, top + seatRow * _rowHeight + _rowHeight / 2 - 4, 8, 8);
                        }
                    }
                }
                else
                {
                    graphics.SetColor(RgbColor.LightGray);
                    graphics.Fill3DRectangle(72 + seatColumn * 78 + 1, top + seatRow * _rowHeight, 77, _rowHeight - 1, !(_pressedRow == row && _pressedSeat == seat));
                    DrawSeatText(graphics, top, seatRow, seatColumn, _applet.LookupString(TextId.Join), 0, RgbColor.Black);
                }
            }
            else
            {
                graphics.SetColor(CellColor);
                graphics.FillRectangle(72 + seatColumn * 78, top + seatRow * _rowHeight, 78, _rowHeight - 1);
            }
        }
    }

    /// <summary>
    /// Draws <paramref name="text"/> centred in seat cell (<paramref name="seatRow"/>,
    /// <paramref name="seatColumn"/>) after <paramref name="indent"/> pixels; returns the text's x.
    /// </summary>
    private int DrawSeatText(YahooGraphics graphics, int top, int seatRow, int seatColumn, string text, int indent, RgbColor color)
    {
        graphics.SetColor(color);
        var textX = indent + 32 + 40 + 78 * seatColumn + (78 - _metrics.StringWidth(text) - indent) / 2;
        graphics.DrawString(text, textX, top + seatRow * _rowHeight + (_rowHeight + _metrics.Ascent) / 2);

        return textX;
    }

    /// <summary>Where <paramref name="table"/> goes (binary search on group, then number).</summary>
    private int FindInsertIndex(RoomTable table)
    {
        var low = 0;
        var high = _tables.Count;

        if (_tables.Count == 0)
        {
            return 0;
        }

        while (low < high)
        {
            var middle = (low + high) / 2;
            var other = _tables[middle];
            var flag = other.ListGroup == table.ListGroup ? other.Number < table.Number : other.ListGroup > table.ListGroup;

            if (flag)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        return low;
    }

    /// <summary>The (seat, row) at content point (<paramref name="x"/>, <paramref name="y"/>); seat -1 is Watch.</summary>
    private (int Seat, int Row)? HitTest(int x, int y)
    {
        var row = RowAt(y);

        if (row == -1)
        {
            return null;
        }

        var table = _tables[row];
        int seat;

        if (x >= 32 && x < 72)
        {
            seat = -1;
        }
        else
        {
            seat = (x - 72) / 78;

            if (seat >= table.ListColumns || x < 72)
            {
                return null;
            }

            var seatRow = (y - table.ListTop) / _rowHeight;
            seat += seatRow * table.ListColumns;

            if (seat < 0 || seat >= table.SeatCount)
            {
                return null;
            }
        }

        return (seat, row);
    }

    /// <summary>The row of the table at content y, or -1.</summary>
    private int RowAt(int y)
    {
        for (var j = 0; j < _tables.Count; j++)
        {
            var table = _tables[j];

            if (y + 1 >= table.ListTop && y <= table.ListTop + table.ListHeight)
            {
                return j;
            }
        }

        return -1;
    }

    /// <summary>2 an open public table, 1 a full or protected one, 0 a private one.</summary>
    private static int SortGroup(RoomTable table) =>
        table.Info.Privacy == TablePrivacy.Private ? 0 : table.Info.Privacy == TablePrivacy.Public && HasFreeSeat(table) ? 2 : 1;

    private static bool HasFreeSeat(RoomTable table) => Array.IndexOf(table.Sit, null) >= 0;

    /// <summary>Places the tables one under the other.</summary>
    private void LayoutTables()
    {
        var top = 1;

        foreach (var table in _tables)
        {
            table.ListTop = top;
            table.ListColumns = table.SeatCount <= 5 ? table.SeatCount : (table.SeatCount + 1) / 2;
            table.ListRows = table.SeatCount != 0 ? (table.SeatCount + table.ListColumns - 1) / table.ListColumns : 2;
            table.ListHeight = _rowHeight * table.ListRows + (table.OptionsText.Length > 0 ? _optionsHeight : 0) + 1;
            top += table.ListHeight;
        }
    }

    /// <summary>There is news of the table: shows it, at its new place if it has one.</summary>
    public virtual void Follow(RoomTable table)
    {
        if (table.ListGroup == SortGroup(table))
        {
            Refresh(table);
            return;
        }

        NotifyClose(table);
        Add(table);
    }

    /// <summary>The table is gone.</summary>
    public virtual void NotifyClose(RoomTable table)
    {
        var index = _tables.IndexOf(table);
        _tables.RemoveAt(index);
        LayoutTables();
        RemoveSpace(table.ListTop, table.ListHeight);

        if (_pressedRow != -1)
        {
            if (_pressedRow == index)
            {
                _pressedRow = -1;
            }
            else if (_pressedRow > index)
            {
                _pressedRow--;
            }
        }
    }

    public override void PaintArea(YahooGraphics g, int left, int right, int top, int bottom)
    {
        var tableIndex = RowAt(top);
        g.SetColor(GetBackColor());
        g.FillRectangle(left, top, right - left, bottom - top);

        if (tableIndex == -1)
        {
            return;
        }

        for (; tableIndex < _tables.Count; tableIndex++)
        {
            var table = _tables[tableIndex];
            var tableTop = table.ListTop;

            if (tableTop >= bottom)
            {
                break;
            }

            var seatsHeight = table.ListRows * _rowHeight;

            g.SetColor(RgbColor.Black);
            g.DrawLine(0, tableTop - 1, right - 1, tableTop - 1);
            g.DrawLine(0, tableTop, 0, tableTop + table.ListHeight - 2);
            g.DrawLine(right - 1, tableTop, right - 1, tableTop + table.ListHeight - 2);
            g.DrawLine(0, tableTop + table.ListHeight - 2, right - 1, tableTop + table.ListHeight - 2);
            g.DrawLine(32, tableTop, 32, tableTop + table.ListHeight - 2);

            g.SetColor(CellColor);
            g.FillRectangle(1, tableTop, 31, table.ListHeight - 2);

            g.SetColor(RgbColor.Black);
            var numberText = $"#{table.Number.ToString(System.Globalization.CultureInfo.InvariantCulture)}";
            g.DrawString(numberText, (32 - _metrics.StringWidth(numberText)) / 2, tableTop + (table.ListHeight - 1 + _metrics.Ascent) / 2);

            for (var seat = 0; seat < table.SeatCount; seat++)
            {
                PaintSeat(g, tableTop, table, tableIndex, seat, seatsHeight);
            }

            PaintSeat(g, tableTop, table, tableIndex, -1, seatsHeight);
            g.SetColor(CellColor);
            var watchersLeft = 72 + table.ListColumns * 78 + 1;
            var watchersWidth = right - watchersLeft - 1;
            g.FillRectangle(watchersLeft, tableTop, watchersWidth, seatsHeight - 1);
            var watchers = WatcherLines(table);

            g.SetColor(RgbColor.Black);

            for (var watcherRow = 0; watcherRow < table.ListRows; watcherRow++)
            {
                var watchersText = FitText(watchers[watcherRow], _metrics, watchersWidth);
                g.DrawString(watchersText, 72 + table.ListColumns * 78 + 2, tableTop + watcherRow * _rowHeight + (_rowHeight + _metrics.Ascent) / 2);
            }

            if (table.OptionsText.Length > 0)
            {
                g.SetColor(LineColor);
                g.DrawLine(33, tableTop + seatsHeight - 1, right - 2, tableTop + seatsHeight - 1);
                g.SetColor(CellColor);
                g.FillRectangle(33, tableTop + seatsHeight, right - 34, _optionsHeight - 1);
                g.SetColor(LineColor);
                g.DrawLine(33, tableTop + seatsHeight - 1, right - 2, tableTop + seatsHeight - 1);

                g.SetFont(_optionsFont);
                g.SetColor(RgbColor.Black);
                g.DrawString(OptionsLineOf(table), OptionsLeft, tableTop + seatsHeight + (_optionsHeight + _optionsMetrics.Ascent) / 2);
                g.SetFont(DefaultFont);
            }

            g.SetColor(LineColor);

            for (var column = 0; column < table.ListColumns; column++)
            {
                if (column < table.SeatCount)
                {
                    g.DrawLine(72 + column * 78, tableTop, 72 + column * 78, tableTop + seatsHeight - 2);
                }
            }

            g.DrawLine(72 + table.ListColumns * 78, tableTop, 72 + table.ListColumns * 78, tableTop + seatsHeight - 2);

            for (var row = 1; row < table.ListRows; row++)
            {
                g.DrawLine(73, tableTop + _rowHeight * row - 1, 78 * table.ListColumns + 32 + 40 - 1, tableTop + _rowHeight * row - 1);
            }
        }
    }

    /// <summary>Who is watching at the table, on as many lines as it has: in turn on each.</summary>
    private static string[] WatcherLines(RoomTable table)
    {
        var watchers = table.Ids.Where(id => !table.Sit.Contains(id)).Select(id => id.Caption).ToList();

        // Each name but the last is followed by a comma.
        return [.. Enumerable.Range(0, table.ListRows).Select(line => string.Concat(
            watchers.Select((name, index) => index < watchers.Count - 1 ? $"{name}," : name).Where((_, index) => index % table.ListRows == line)))];
    }

    /// <summary>What is cut off: a name in a seat, who is watching, or the options and the host's description.</summary>
    public override string? CanvasTextAt(int x, int y)
    {
        if (RowAt(y) is var row && row == -1)
        {
            return null;
        }

        var table = _tables[row];
        var watchersLeft = 72 + table.ListColumns * 78;

        if (y >= table.ListTop + table.ListRows * _rowHeight)
        {
            var options = OptionsLineOf(table);

            return x > 32 && table.OptionsText.Length > 0 && _optionsMetrics.StringWidth(options) > ViewWidth - OptionsLeft - 1 ? options : null;
        }

        if (x > watchersLeft)
        {
            return Array.Exists(WatcherLines(table), line => IsCut(line, ViewWidth - watchersLeft - 2))
                ? string.Join(", ", table.Ids.Where(id => !table.Sit.Contains(id)).Select(id => id.Caption))
                : null;
        }

        return HitTest(x, y) is { Seat: >= 0 } hit && table.Sit[hit.Seat] is { } sitter && IsCut(sitter.Caption, 78 - SquareWidth(sitter)) ? sitter.Caption : null;
    }

    private bool IsCut(string text, int width) => FitText(text, _metrics, width) != text;

    /// <summary>The room that the square with the colour of a player's rating takes.</summary>
    private static int SquareWidth(Id id) => id.Color is null ? 0 : 12;

    private string OptionsLineOf(RoomTable table) => $"{_applet.LookupString(TextId.TableOptionsPrefix)}{OptionsOf(table)}";

    /// <summary>The options line. It says when a full table is protected, as no seat shows it then.</summary>
    internal string OptionsOf(RoomTable table) => table.Info.Privacy == TablePrivacy.Protected && !HasFreeSeat(table)
        ? $"{_applet.UiText("option_protected", "protected.")} {table.OptionsText}"
        : table.OptionsText;

    public override void Attach()
    {
        base.Attach();
        ClearContent();
        _metrics = GetFontMetrics(DefaultFont);
        _optionsFont = new Font(DefaultFont.Name, 0, 8);
        _optionsMetrics = GetFontMetrics(_optionsFont);
        _optionsHeight = _optionsMetrics.Height + 2;
        _rowHeight = 4 + _metrics.Height;
        SetLineIncrement(_rowHeight);
        LayoutTables();

        if (_tables.Count > 0)
        {
            var table = _tables[^1];
            InsertSpace(0, table.ListTop + table.ListHeight);
        }
    }

    /// <summary>Despite the name, repaints the table's block (who is at it changed).</summary>
    public virtual void Refresh(RoomTable table) => InvalidateRange(table.ListTop, table.ListHeight);

    /// <summary>A player's rating colour changed.</summary>
    public virtual void NotifyRatingColor(Id id, RgbColor color)
    {
        id.Color = color;

        for (var i = 0; i < id.Tables.Count; i++)
        {
            var table = (RoomTable)id.Tables[i];

            foreach (var element in table.Sit)
            {
                if (element == id)
                {
                    Refresh(table);
                }
            }
        }
    }
}
