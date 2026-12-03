using System;
using System.Collections.Generic;
using System.Linq;
using YPool.Client.Drawing;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Table;

/// <summary>
/// The shot recorder's scrubber: a track over a replayed shot's engine steps, from 0 (just struck) to the step the
/// balls stopped on, with a mark at each step something happened (a collision, a cushion, a pocket) and a thumb at
/// the step shown. Pressing or dragging along it moves to the step under the pointer: it fires an
/// <see cref="ActionEvent"/> whose <see cref="ActionEvent.Amount"/> is that step.
/// </summary>
public sealed class ShotScrubber : YahooComponent
{
    private const int ThumbWidth = 9;
    private const int BarHeight = 16;
    private const int GrooveTop = 7;
    private const int GrooveHeight = 3;

    private static readonly RgbColor GrooveColor = new(0x666633);
    private static readonly RgbColor MarkColor = new(0x996600);

    private readonly int _preferredWidth;
    private int[] _marks = [];
    private bool _dragging;
    private bool _enabled = true;

    /// <param name="preferredWidth">The width it asks for.</param>
    public ShotScrubber(int preferredWidth) => _preferredWidth = preferredWidth;

    /// <summary>Whether it takes presses (it is drawn greyed out otherwise).</summary>
    public bool IsEnabled => _enabled;

    public void SetEnabled(bool enabled)
    {
        if (enabled != _enabled)
        {
            _enabled = enabled;
            _dragging = false;
            Invalidate();
        }
    }

    /// <summary>The last step (0: nothing to scrub).</summary>
    public int Maximum { get; private set; }

    /// <summary>The step shown.</summary>
    public int Value { get; private set; }

    /// <summary>A new shot: steps 0 to <paramref name="maximum"/>, marks at <paramref name="marks"/>, the thumb at 0.</summary>
    public void SetRange(int maximum, IEnumerable<int> marks)
    {
        Maximum = Math.Max(0, maximum);
        _marks = [.. marks.Where(mark => mark >= 0 && mark <= Maximum).Distinct().Order()];
        Value = 0;
        _dragging = false;
        Invalidate();
    }

    /// <summary>Moves the thumb to <paramref name="value"/> (no event: the window shows that step already).</summary>
    public void SetValue(int value)
    {
        value = Math.Clamp(value, 0, Maximum);

        if (value != Value)
        {
            Value = value;
            Invalidate();
        }
    }

    public override int GetPreferredWidth() => _preferredWidth;

    public override int GetPreferredHeight() => BarHeight;

    /// <summary>The track's length in pixels (the thumb's centre travels it).</summary>
    private int TrackLength => Math.Max(1, Width - ThumbWidth);

    /// <summary>Where along the bar step <paramref name="step"/> is (the thumb's left edge).</summary>
    private int PositionOf(int step) => Maximum == 0 ? 0 : (int)((long)step * TrackLength / Maximum);

    /// <summary>The step under <paramref name="x"/>, to the nearest.</summary>
    public int StepAt(int x)
    {
        if (Maximum == 0)
        {
            return 0;
        }

        var along = Math.Clamp(x - ThumbWidth / 2, 0, TrackLength);

        return (int)Math.Round((double)along * Maximum / TrackLength, MidpointRounding.AwayFromZero);
    }

    public override bool OnMouseDown(MouseEvent e)
    {
        if (!_enabled || Maximum == 0)
        {
            return true;
        }

        _dragging = true;
        MoveTo(StepAt(e.X));

        return true;
    }

    public override bool OnMouseDrag(MouseEvent e)
    {
        if (_dragging)
        {
            MoveTo(StepAt(e.X));
        }

        return true;
    }

    public override bool OnMouseUp(MouseEvent e)
    {
        _dragging = false;

        return true;
    }

    private void MoveTo(int step)
    {
        if (step == Value)
        {
            return;
        }

        Value = step;
        Invalidate();
        DoEvent(new ActionEvent(this, step) { Amount = step });
    }

    public override void Paint(YahooGraphics g)
    {
        PaintBackground(g);
        var active = _enabled && Maximum > 0;
        var left = ThumbWidth / 2;

        g.SetColor(active ? GrooveColor : RgbColor.Gray);
        g.FillRectangle(left, GrooveTop, TrackLength, GrooveHeight);

        if (active)
        {
            g.SetColor(MarkColor);

            foreach (var mark in _marks)
            {
                var x = left + PositionOf(mark);
                g.DrawLine(x, GrooveTop - 4, x, GrooveTop - 1);
            }
        }

        if (!active)
        {
            return;
        }

        // The thumb: a raised button face, as the scroll bars' thumbs.
        var thumb = PositionOf(Value);
        g.SetColor(GetFaceColor());
        g.FillRectangle(thumb, 0, ThumbWidth, BarHeight);
        g.SetColor(RgbColor.Black);
        g.DrawRectangle(thumb, 0, ThumbWidth - 1, BarHeight - 1);
        g.SetColor(RgbColor.White);
        g.DrawLine(thumb + 1, 1, thumb + ThumbWidth - 3, 1);
        g.DrawLine(thumb + 1, 1, thumb + 1, BarHeight - 3);
        g.SetColor(GetShadowColor());
        g.DrawLine(thumb + ThumbWidth - 2, 1, thumb + ThumbWidth - 2, BarHeight - 2);
        g.DrawLine(thumb + 1, BarHeight - 2, thumb + ThumbWidth - 2, BarHeight - 2);
    }
}
