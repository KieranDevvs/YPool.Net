using System.Collections.Generic;
using YPool.Client.Drawing;

namespace YPool.Client.Toolkit;

/// <summary>
/// <c>y.controls.ListItem</c>: a row of a <see cref="YahooListBox"/>: a text per column, up to six small
/// components per column drawn before the text (slot 4 holds the rating square, slot 5 the avatar), a colour,
/// and the caller's object.
/// </summary>
public class ListItem
{
    /// <summary>The text colour (null: the list box's foreground).</summary>
    public RgbColor? Color;

    /// <summary>Java <c>componentTable</c>: [column][slot], six slots per column.</summary>
    public readonly YahooComponent?[][] Components;

    /// <summary>Java <c>colls</c>: the text of each column.</summary>
    public readonly string[] Cells;

    /// <summary>Java <c>obj</c>: the caller's object (the room's player list keeps the <see cref="Id"/>).</summary>
    public object? Data;

    /// <summary>A sort key set through the list box's sorter (<see cref="ListItemSort.SetValue"/>).</summary>
    public int Rating;

    /// <summary>Java <c>g</c> / <c>h</c> / <c>colors</c>: highlighted ranges of the first column's text
    /// (start, end, background colour). Nothing in the applet ever adds one.</summary>
    internal readonly List<int> HighlightStarts = [];
    internal readonly List<int> HighlightEnds = [];
    internal readonly List<RgbColor> HighlightColors = [];

    /// <summary>Creation order in the list box (breaks ties when sorting).</summary>
    public int Index;

    /// <summary>Java <c>list</c>.</summary>
    internal readonly YahooListBox List;

    internal ListItem(YahooListBox list, object? obj)
    {
        List = list;
        Components = new YahooComponent?[list.ColumnCount][];
        Cells = new string[list.ColumnCount];

        for (var i = 0; i < list.ColumnCount; i++)
        {
            Cells[i] = "";
            Components[i] = new YahooComponent?[6];
        }

        Index = list.CreatedItems;
        list.CreatedItems++;
        Data = obj;
    }

    /// <summary>Java <c>ay</c>: the list box's sort column.</summary>
    public int GetSortColumn() => List.SortColumn;
}
