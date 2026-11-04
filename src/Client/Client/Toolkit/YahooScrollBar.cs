using System;
using YPool.Client.Drawing;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Toolkit;

/// <summary>
/// The toolkit's scroll bar: two 15-pixel arrow buttons and a hatched track with a thumb.
/// Clicking an arrow moves by the line increment, clicking the track by a page, and dragging the thumb moves
/// proportionally. Every change sends a <see cref="Input.ScrollEvent"/> with the new value up the tree.
/// </summary>
public class YahooScrollBar : YahooComponent
{


    /// <summary>The value, relative to the minimum.</summary>
    private int _value;

    /// <summary>The thumb position when the drag started.</summary>
    private int _dragStartThumb;

    /// <summary>The visible amount (a page).</summary>
    private int _visible;

    private int _minimum;

    /// <summary>Maximum − minimum.</summary>
    private int _range;

    /// <summary>Horizontal or vertical (<see cref="ScrollBarOrientation"/>).</summary>
    private readonly ScrollBarOrientation _orientation;

    /// <summary>The length along the bar.</summary>
    private int _length;

    /// <summary>The track length (the length less both arrows).</summary>
    private int _trackLength;

    /// <summary>The thumb length.</summary>
    private int _thumbSize;

    /// <summary>The thumb position along the track.</summary>
    private int _thumbPosition;

    /// <summary>How far the thumb has been dragged.</summary>
    private int _dragDelta;

    /// <summary>What an arrow click scrolls by.</summary>
    private int _lineIncrement = 1;

    /// <summary>The arrow held down (0 the first, 1 the second, -1 none).</summary>
    private int _pressedArrow = -1;

    /// <summary>Where the thumb drag started on the track (-1: not dragging).</summary>
    private int _dragStart = -1;

    public YahooScrollBar(ScrollBarOrientation orientation)
    {
        _orientation = orientation;
        SetForeColor(RgbColor.LightGray);
    }

    public ScrollBarOrientation Orientation => _orientation;

    /// <summary>Keeps the value within 0 … range − visible.</summary>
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

    private ScrollEvent CreateScrollEvent() => new(this, _value);

    /// <summary>Both arrow buttons and their black triangles.</summary>
    private void PaintArrows(YahooGraphics graphics)
    {
        PaintButton(graphics, 0, 15, _pressedArrow == 0);
        PaintButton(graphics, _length - 15, 15, _pressedArrow == 1);

        for (var i = 0; i < 2; i++)
        {
            graphics.SetColor(RgbColor.Black);

            for (var j = 0; j < 4; j++)
            {
                var x = 5 + j;
                graphics.MirrorLine(0, 0, x, 7 - j, x, 7 + j, _length, 15, (int)_orientation + 2 * i);
            }
        }
    }

    /// <summary>A black-outlined box with a one-pixel bevel (sunken when <paramref name="pressed"/>).</summary>
    public void DrawBox(YahooGraphics graphics, int x, int y, int width, int height, bool pressed)
    {
        graphics.SetColor(RgbColor.Black);
        graphics.DrawRectangle(x, y, width - 1, height - 1);

        for (var i = 0; i < 2; i++)
        {
            graphics.SetColor(pressed ^ i % 2 == 0 ? RgbColor.White : GetShadowColor());
            graphics.MirrorLine(x, y, 1, 1, width - 2, 1, width, height, i * 2);
            graphics.MirrorLine(x, y, 1, 1, 1, height - 2, width, height, i * 2);
        }
    }

    /// <summary>A button face (arrow or thumb) at <paramref name="position"/> along the bar.</summary>
    private void PaintButton(YahooGraphics graphics, int position, int length, bool pressed)
    {
        graphics.SetColor(GetFaceColor());

        if (_orientation == ScrollBarOrientation.Horizontal)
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

    public override bool OnMouseDown(MouseEvent e) => PressAt((_orientation != 0 ? e.Y : e.X) - 15);

    public override bool OnMouseDrag(MouseEvent e) => DragTo((_orientation != 0 ? e.Y : e.X) - 15);

    public override bool OnMouseUp(MouseEvent e)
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

    /// <summary>The hatched track and the thumb.</summary>
    private void PaintTrack(YahooGraphics graphics)
    {
        graphics.SetColor(GetForeColor());

        if (_orientation == ScrollBarOrientation.Vertical)
        {
            YahooButton.DrawHatch(graphics, 0, 14, 14, _trackLength + 1);
            graphics.SetColor(RgbColor.Black);
            graphics.DrawRectangle(0, 14, 14, _trackLength + 1);
        }
        else
        {
            YahooButton.DrawHatch(graphics, 14, 0, _trackLength + 1, 14);
            graphics.SetColor(RgbColor.Black);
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

    /// <summary>The value (minimum-based).</summary>
    public int Value => _value + _minimum;

    public override int GetPreferredHeight() => _orientation != 0 ? 38 : 15;

    public override int GetPreferredWidth() => _orientation != ScrollBarOrientation.Vertical ? 38 : 15;

    /// <summary>
    /// A press at <paramref name="position"/> along the track (negative: on the first arrow). Starts a
    /// thumb drag, or scrolls by a line or a page.
    /// </summary>
    public bool PressAt(int position)
    {
        UiEvent? uiEvent = null;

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

    /// <summary>The pointer moved to <paramref name="position"/> during a press: drags the thumb.</summary>
    public bool DragTo(int position)
    {
        UiEvent? uiEvent = null;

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
        g.SetColor(RgbColor.Black);
        PaintTrack(g);
        PaintArrows(g);
    }

    public void SetLineIncrement(int increment) => _lineIncrement = increment;

    /// <summary>Sets the value, the visible amount and the range.</summary>
    public void SetValues(int value, int visible, int minimum, int maximum)
    {
        _value = value + minimum;
        _visible = visible;
        _minimum = minimum;
        _range = maximum - minimum;
        Invalidate();
    }
}
