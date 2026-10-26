using System;
using YPool.Client.Awt;

namespace YPool.Client.Toolkit;

/// <summary>
/// Java <c>_cls1</c>: the toolkit's scroll bar: two 15-pixel arrow buttons and a hatched track with a thumb.
/// Clicking an arrow moves by the line increment, clicking the track by a page, and dragging the thumb moves
/// proportionally. Every change sends a <see cref="ScrollAbsolute"/> event with the new value up the tree.
/// </summary>
public class YahooScrollBar : YahooComponent
{
    /// <summary><c>Event.SCROLL_ABSOLUTE</c> (605): sent with the new value (an <c>int</c>) as the argument.</summary>
    public const int ScrollAbsolute = 605;

    /// <summary>Orientation 0.</summary>
    public const int Horizontal = 0;

    /// <summary>Orientation 1.</summary>
    public const int Vertical = 1;

    /// <summary>Java <c>e</c>: the value, relative to the minimum.</summary>
    private int _value;

    /// <summary>Java <c>f1</c>: the thumb position when the drag started.</summary>
    private int _dragStartThumb;

    /// <summary>Java <c>g1</c>: the visible amount (a page).</summary>
    private int _visible;

    /// <summary>Java <c>h</c>.</summary>
    private int _minimum;

    /// <summary>Java <c>i</c>: maximum − minimum.</summary>
    private int _range;

    /// <summary>Java <c>j</c>: <see cref="Horizontal"/> or <see cref="Vertical"/>.</summary>
    private readonly int _orientation;

    /// <summary>Java <c>k</c>: the length along the bar.</summary>
    private int _length;

    /// <summary>Java <c>l</c>: the track length (the length less both arrows).</summary>
    private int _trackLength;

    /// <summary>Java <c>m</c>: the thumb length.</summary>
    private int _thumbSize;

    /// <summary>Java <c>n1</c>: the thumb position along the track.</summary>
    private int _thumbPosition;

    /// <summary>Java <c>o1</c>: how far the thumb has been dragged.</summary>
    private int _dragDelta;

    /// <summary>Java <c>p1</c>: what an arrow click scrolls by.</summary>
    private int _lineIncrement = 1;

    /// <summary>Java <c>q1</c>: the arrow held down (0 the first, 1 the second, -1 none).</summary>
    private int _pressedArrow = -1;

    /// <summary>Java <c>r1</c>: where the thumb drag started on the track (-1: not dragging).</summary>
    private int _dragStart = -1;

    public YahooScrollBar(int orientation)
    {
        _orientation = orientation;
        SetForeColor(JColor.LightGray);
    }

    public int Orientation => _orientation;

    /// <summary>Java <c>a</c>: keeps the value within 0 … range − visible.</summary>
    private void Clamp()
    {
        if (_value > _range - _visible)
        {
            _value = _range - _visible;
        }

        if (_value < 0)
        {
            _value = 0;
        }
    }

    /// <summary>Java <c>b</c>.</summary>
    private JEvent CreateScrollEvent() => new(this, ScrollAbsolute, _value);

    /// <summary>Java <c>c</c>: both arrow buttons and their black triangles.</summary>
    private void PaintArrows(YahooGraphics graphics)
    {
        PaintButton(graphics, 0, 15, _pressedArrow == 0);
        PaintButton(graphics, _length - 15, 15, _pressedArrow == 1);

        for (var i = 0; i < 2; i++)
        {
            graphics.SetColor(JColor.Black);

            for (var j = 0; j < 4; j++)
            {
                var x = 5 + j;
                graphics.MirrorLine(0, 0, x, 7 - j, x, 7 + j, _length, 15, _orientation + 2 * i);
            }
        }
    }

    /// <summary>Java <c>d</c>: a black-outlined box with a one-pixel bevel (sunken when <paramref name="pressed"/>).</summary>
    public void DrawBox(YahooGraphics graphics, int x, int y, int width, int height, bool pressed)
    {
        graphics.SetColor(JColor.Black);
        graphics.DrawRectangle(x, y, width - 1, height - 1);

        for (var i = 0; i < 2; i++)
        {
            graphics.SetColor(pressed ^ i % 2 == 0 ? JColor.White : GetShadowColor());
            graphics.MirrorLine(x, y, 1, 1, width - 2, 1, width, height, i * 2);
            graphics.MirrorLine(x, y, 1, 1, 1, height - 2, width, height, i * 2);
        }
    }

    /// <summary>Java <c>e</c>: a button face (arrow or thumb) at <paramref name="position"/> along the bar.</summary>
    private void PaintButton(YahooGraphics graphics, int position, int length, bool pressed)
    {
        graphics.SetColor(GetFaceColor());

        if (_orientation == Horizontal)
        {
            graphics.FillRectangle(position, 0, length, 15);
            DrawBox(graphics, position, 0, length, 15, pressed);
        }
        else
        {
            graphics.FillRectangle(0, position, 15, length);
            DrawBox(graphics, 0, position, 15, length, pressed);
        }
    }

    public override bool OnMouseDown(JEvent e, int x, int y) => PressAt((_orientation != 0 ? y : x) - 15);

    public override bool OnMouseDrag(JEvent e, int x, int y) => DragTo((_orientation != 0 ? y : x) - 15);

    public override bool OnMouseUp(JEvent e, int x, int y)
    {
        if (_pressedArrow != -1)
        {
            _pressedArrow = -1;
            Invalidate();
        }
        else if (_dragStart != -1)
        {
            _dragStart = -1;
            Invalidate();
        }

        return true;
    }

    /// <summary>Java <c>f</c>: the hatched track and the thumb.</summary>
    private void PaintTrack(YahooGraphics graphics)
    {
        graphics.SetColor(GetForeColor());

        if (_orientation == Vertical)
        {
            YahooButton.DrawHatch(graphics, 0, 14, 14, _trackLength + 1);
            graphics.SetColor(JColor.Black);
            graphics.DrawRectangle(0, 14, 14, _trackLength + 1);
        }
        else
        {
            YahooButton.DrawHatch(graphics, 14, 0, _trackLength + 1, 14);
            graphics.SetColor(JColor.Black);
            graphics.DrawRectangle(14, 0, _trackLength + 1, 14);
        }

        int position;

        if (_range == 0)
        {
            _thumbSize = _trackLength;
            position = 0;
        }
        else
        {
            _thumbSize = Math.Min(_trackLength, _visible * _trackLength / _range);

            if (_dragStart >= 0)
            {
                position = Math.Min(_thumbPosition + _dragDelta, _trackLength - _thumbSize);
            }
            else
            {
                position = _value * _trackLength / _range;
            }
        }

        if (_thumbSize > _trackLength - position)
        {
            _thumbSize = _trackLength - position;
        }

        if (_thumbSize < 8)
        {
            _thumbSize = 8;
        }

        if (_value + _visible == _range)
        {
            position = _trackLength - _thumbSize;
        }

        if (position < 0)
        {
            position = 0;
        }

        if (_thumbSize + position > _trackLength)
        {
            position = _trackLength - _thumbSize;
        }

        PaintButton(graphics, 15 + position, _thumbSize, false);

        if (_dragStart == -1)
        {
            _thumbPosition = position;
        }
    }

    /// <summary>Java <c>g</c>: the value (minimum-based).</summary>
    public int GetValue() => _value + _minimum;

    public override int GetPreferredHeight() => _orientation != 0 ? 38 : 15;

    public override int GetPreferredWidth() => _orientation != 1 ? 38 : 15;

    /// <summary>
    /// Java <c>h</c>: a press at <paramref name="position"/> along the track (negative: on the first arrow). Starts a
    /// thumb drag, or scrolls by a line or a page.
    /// </summary>
    public bool PressAt(int position)
    {
        JEvent? uiEvent = null;

        if (position > _thumbPosition && position < _thumbPosition + _thumbSize)
        {
            _dragStart = position;
            _dragStartThumb = _thumbPosition;
        }
        else
        {
            _dragStart = -1;

            if (position < 0)
            {
                _pressedArrow = 0;
                _value -= _lineIncrement;
            }
            else if (position > _trackLength)
            {
                _pressedArrow = 1;
                _value += _lineIncrement;
            }
            else if (position < _thumbPosition)
            {
                _value -= _visible;
            }
            else
            {
                _value += _visible;
            }

            Clamp();
            uiEvent = CreateScrollEvent();
            Invalidate();
        }

        if (uiEvent is not null)
        {
            DoEvent(uiEvent);
        }

        return true;
    }

    /// <summary>Java <c>j</c>: the pointer moved to <paramref name="position"/> during a press: drags the thumb.</summary>
    public bool DragTo(int position)
    {
        JEvent? uiEvent = null;

        if (_dragStart != -1 && _trackLength != 0)
        {
            _dragDelta = position - _dragStart;
            _value = (_dragStartThumb + _dragDelta) * _range / _trackLength;
            Clamp();
            uiEvent = CreateScrollEvent();
            Invalidate();
        }

        if (uiEvent is not null)
        {
            DoEvent(uiEvent);
        }

        return true;
    }

    public override void Layout()
    {
        _length = _orientation != 0 ? Height : Width;
        _trackLength = _length - 30;
    }

    public override void Paint(YahooGraphics g)
    {
        PaintBackground(g);
        g.SetColor(JColor.Black);
        PaintTrack(g);
        PaintArrows(g);
    }

    /// <summary>Java <c>q</c>.</summary>
    public void SetLineIncrement(int increment) => _lineIncrement = increment;

    /// <summary>Java <c>r</c>: sets the value, the visible amount and the range.</summary>
    public void SetValues(int value, int visible, int minimum, int maximum)
    {
        _value = value + minimum;
        _visible = visible;
        _minimum = minimum;
        _range = maximum - minimum;
        Invalidate();
    }
}
