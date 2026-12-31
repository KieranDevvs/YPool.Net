using System;
using YPool.Client.Drawing;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Table;

/// <summary>
/// A seat's player name: a fixed number of text lines in the seat font, clipped
/// to a fixed width; a click (press and release on it) fires an action event, and it turns red while pressed.
/// </summary>
public class SeatNameLabel : YahooComponent
{
    private readonly string[] _lines;

    /// <summary>The preferred width.</summary>
    private readonly int _width;

    /// <summary>The number of lines.</summary>
    private readonly int _lineCount;

    /// <summary>The mouse went down on it.</summary>
    private bool _pressed;

    /// <summary>The text colour while pressed. (The constructor's colour argument is unused, as in the original.)</summary>
    private readonly RgbColor _pressedColor;

    private readonly Font _font;

    /// <summary>Set when realised.</summary>
    private FontMetrics? _fontMetrics;

    public SeatNameLabel(RgbColor color, int width, int lineCount, IGamesTable table, int seat)
        : base(true)
    {
        _pressedColor = RgbColor.Red;
        _width = width;
        _font = table.GetSeatFont(seat);
        _lineCount = lineCount;
        _lines = new string[lineCount];

        for (var i = 0; i < lineCount; i++)
        {
            _lines[i] = "";
        }
    }

    public override bool OnMouseDown(MouseEvent e)
    {
        var x = e.X;
        var y = e.Y;

        if (IsInside(x, y))
        {
            _pressed = true;
            Invalidate();
        }

        return true;
    }

    public override bool OnMouseUp(MouseEvent e)
    {
        var x = e.X;
        var y = e.Y;

        if (_pressed && IsInside(x, y))
        {
            DoEvent(new ActionEvent(this));
        }

        _pressed = false;
        Invalidate();

        return true;
    }

    public override string? WholeTextAt(int x, int y) =>
        IsInside(x, y) && _lines[Math.Min(y / _fontMetrics!.Height, _lineCount - 1)] is var text && _fontMetrics.StringWidth(text) > Width ? text : null;

    public override int GetPreferredHeight() => _lineCount * _fontMetrics!.Height;

    public override int GetPreferredWidth() => _width;

    /// <summary>(x, y) is on the label (and it is realised).</summary>
    private bool IsInside(int x, int y) => _fontMetrics is not null && x >= 0 && y >= 0 && x < Width && y < Height;

    /// <summary>Sets line <paramref name="line"/>.</summary>
    public void SetLine(int line, string text)
    {
        _lines[line] = text;
        Invalidate();
    }

    /// <summary>The text of line <paramref name="line"/>.</summary>
    public string GetLine(int line) => _lines[line];

    public override void Paint(YahooGraphics g)
    {
        PaintBackground(g);
        g.SetFont(_font);
        g.SetColor(_pressed ? _pressedColor : GetForeColor());

        for (var i = 0; i < _lineCount; i++)
        {
            g.DrawString(_lines[i], 0, _fontMetrics!.Height * i + _fontMetrics.Ascent);
        }
    }

    public override void Attach()
    {
        base.Attach();
        _fontMetrics = GetFontMetrics(_font);
    }
}
