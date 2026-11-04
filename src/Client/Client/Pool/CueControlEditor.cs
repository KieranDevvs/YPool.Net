using System;
using System.Globalization;
using YPool.Client.Drawing;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;
using YPool.Common.Numerics;

namespace YPool.Client.Pool;

/// <summary>
/// The "Cue Control" popup: sliders for the arrow-key turning (tap and maximum
/// step in degrees, acceleration delay and ramp in seconds), a Default button and a close box.
/// </summary>
/// <remarks>Shown and hidden through <see cref="YahooComponent.Clipped"/> / <see cref="YahooComponent.HitTestDisabled"/>, as <see cref="TableColorEditor"/>.</remarks>
public class CueControlEditor : YahooComponent
{
    private const int PopupWidth = 252;
    private const int PopupHeight = 150;
    private const int CloseSize = 14;
    private const int DefaultLeft = 176;
    private const int DefaultTop = 130;
    private const int DefaultWidth = 66;
    private const int DefaultHeight = 14;
    private const int SliderLeft = 70;
    private const int SliderWidth = 108;
    private const int SliderHeight = 8;
    private static readonly int[] RowY = [34, 60, 86, 112];
    private static readonly string[] RowLabels = ["Tap", "Max", "Delay", "Ramp"];
    private static readonly int[] RowMin = [1, 1, 0, 100];
    private static readonly int[] RowMax = [40, 140, 3000, 5000];
    private const double DirectionStepUnit = 0.00025D;

    private readonly ICueControlEditorOwner? _owner;
    private readonly int[] _values;
    private int _activeRow;

    public CueControlEditor(ICueControlEditorOwner? owner)
        : base(true, PopupWidth, PopupHeight)
    {
        _owner = owner;
        _values = [PoolTableDefaults.CueTapUnits, PoolTableDefaults.CueMaxUnits, PoolTableDefaults.CueAccelerationDelayMilliseconds, PoolTableDefaults.CueAccelerationRampMilliseconds];
        _activeRow = -1;
        Clipped = false;
        HitTestDisabled = true;
    }

    public override bool OnMouseDown(MouseEvent e)
    {
        var x = e.X;
        var y = e.Y;

        if (!Clipped)
        {
            return false;
        }

        if (x >= PopupWidth - CloseSize - 6 && x <= PopupWidth - 6 && y >= 6 && y <= 6 + CloseSize)
        {
            _activeRow = -1;
            _owner!.SetCueControlPanelVisible(false);

            return true;
        }

        if (x >= DefaultLeft && x <= DefaultLeft + DefaultWidth && y >= DefaultTop && y <= DefaultTop + DefaultHeight)
        {
            _activeRow = -1;
            ResetToDefaults();

            return true;
        }

        _activeRow = NearestRow(y);
        UpdateValue(_activeRow, x);

        return true;
    }

    public override bool OnMouseDrag(MouseEvent e)
    {
        var x = e.X;
        var y = e.Y;

        if (!Clipped)
        {
            return false;
        }

        if (_activeRow == -1)
        {
            _activeRow = NearestRow(y);
        }

        UpdateValue(_activeRow, x);

        return true;
    }

    public override bool OnMouseUp(MouseEvent e)
    {
        if (!Clipped)
        {
            return false;
        }

        _activeRow = -1;

        return true;
    }

    public int AccelerationDelayMilliseconds => _values[2];

    public int AccelerationRampMilliseconds => _values[3];

    public int MaxUnits => _values[1];

    public int TapUnits => _values[0];

    public override void Paint(YahooGraphics g)
    {
        if (!Clipped)
        {
            return;
        }

        base.Paint(g);

        // Its own font (see PowerBar.CaptionFont): the graphics carry whichever font was set last. The graphics'
        // own, which the editor has always been drawn in (as in the original).
        g.SetFont(Graphics.DefaultFont);

        g.SetColor(new RgbColor(0x88aeb2));
        g.FillRectangle(0, 0, Width, Height);
        g.SetColor(new RgbColor(0xbfd7d9));
        g.DrawRectangle(0, 0, Width - 1, Height - 1);

        g.SetColor(RgbColor.Black);
        g.DrawString("Cue Control", 76, 18);

        g.DrawRectangle(PopupWidth - CloseSize - 6, 6, CloseSize, CloseSize);
        g.DrawLine(PopupWidth - CloseSize - 3, 9, PopupWidth - 9, 6 + CloseSize - 3);
        g.DrawLine(PopupWidth - 9, 9, PopupWidth - CloseSize - 3, 6 + CloseSize - 3);

        for (var i = 0; i < RowLabels.Length; i++)
        {
            PaintRow(g, i);
        }

        g.SetColor(RgbColor.Black);
        g.DrawString("Default = original", 14, 140);
        g.SetColor(new RgbColor(0xbfd7d9));
        g.FillRectangle(DefaultLeft, DefaultTop, DefaultWidth, DefaultHeight);
        g.SetColor(RgbColor.Black);
        g.DrawRectangle(DefaultLeft, DefaultTop, DefaultWidth, DefaultHeight);
        g.DrawString("Default", DefaultLeft + 10, DefaultTop + 11);
    }

    public void SetValues(int tapUnits, int maxUnits, int accelerationDelayMilliseconds, int accelerationRampMilliseconds)
    {
        _values[0] = Clamp(tapUnits, RowMin[0], RowMax[0]);
        _values[1] = Clamp(maxUnits, RowMin[1], RowMax[1]);
        _values[2] = Clamp(accelerationDelayMilliseconds, RowMin[2], RowMax[2]);
        _values[3] = Clamp(accelerationRampMilliseconds, RowMin[3], RowMax[3]);
        Invalidate();
    }

    private static int Clamp(int value, int min, int max)
    {
        if (value < min)
        {
            return min;
        }

        if (value > max)
        {
            return max;
        }

        return value;
    }

    private void NotifyOwner() => _owner?.HandleCueControlChange(_values[0], _values[1], _values[2], _values[3]);

    private void PaintRow(YahooGraphics graphics, int row)
    {
        var y = RowY[row];
        graphics.SetColor(RgbColor.Black);
        graphics.DrawString(RowLabels[row], 8, y + 8);
        graphics.SetColor(new RgbColor(45, 45, 45));
        graphics.FillRectangle(SliderLeft, y, SliderWidth, SliderHeight);
        graphics.SetColor(RgbColor.LightGray);
        graphics.DrawRectangle(SliderLeft, y, SliderWidth, SliderHeight);
        var fillWidth = ValueToOffset(row);

        if (fillWidth > 0)
        {
            graphics.SetColor(new RgbColor(96, 132, 214));
            graphics.FillRectangle(SliderLeft + 1, y + 1, fillWidth, SliderHeight - 1);
        }

        var knobLeft = SliderLeft + fillWidth - 4;

        if (knobLeft < SliderLeft)
        {
            knobLeft = SliderLeft;
        }

        if (knobLeft > SliderLeft + SliderWidth - 8)
        {
            knobLeft = SliderLeft + SliderWidth - 8;
        }

        graphics.SetColor(RgbColor.White);
        graphics.FillRectangle(knobLeft, y - 3, 8, SliderHeight + 6);
        graphics.SetColor(RgbColor.Black);
        graphics.DrawRectangle(knobLeft, y - 3, 8, SliderHeight + 6);
        graphics.DrawString(FormatValue(row), 184, y + 8);
    }

    private void ResetToDefaults()
    {
        _values[0] = PoolTableDefaults.CueTapUnits;
        _values[1] = PoolTableDefaults.CueMaxUnits;
        _values[2] = PoolTableDefaults.CueAccelerationDelayMilliseconds;
        _values[3] = PoolTableDefaults.CueAccelerationRampMilliseconds;
        Invalidate();
        NotifyOwner();
    }

    private static int NearestRow(int y)
    {
        var bestRow = 0;
        var bestDistance = Math.Abs(y - RowY[0]);

        for (var i = 1; i < RowY.Length; i++)
        {
            var distance = Math.Abs(y - RowY[i]);

            if (distance < bestDistance)
            {
                bestDistance = distance;
                bestRow = i;
            }
        }

        return bestRow;
    }

    /// <summary>The text after a row's slider (for tests).</summary>
    public string FormatValue(int row)
    {
        if (row == 2 || row == 3)
        {
            return FormatSeconds(_values[row]);
        }

        return FormatDegrees(_values[row]);
    }

    private static string FormatDegrees(int units)
    {
        var degrees = units * DirectionStepUnit * 180D / Math.PI;
        var thousandths = (int)WrappingMath.RoundHalfUp(degrees * 1000D);

        return $"{FormatInteger(thousandths / 1000)}.{ThreeDigits(thousandths % 1000)}d";
    }

    private static string FormatSeconds(int millis)
    {
        var hundredths = (int)WrappingMath.RoundHalfUp(millis / 10D);
        return $"{FormatInteger(hundredths / 100)}.{TwoDigits(hundredths % 100)}s";
    }

    private static string FormatInteger(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string TwoDigits(int value)
    {
        if (value < 0)
        {
            value = -value;
        }

        return value < 10 ? $"0{FormatInteger(value)}" : FormatInteger(value);
    }

    private static string ThreeDigits(int value)
    {
        if (value < 0)
        {
            value = -value;
        }

        if (value < 10)
        {
            return $"00{FormatInteger(value)}";
        }

        if (value < 100)
        {
            return $"0{FormatInteger(value)}";
        }

        return FormatInteger(value);
    }

    private void UpdateValue(int row, int x)
    {
        var relative = x - SliderLeft;

        if (relative < 0)
        {
            relative = 0;
        }

        if (relative > SliderWidth)
        {
            relative = SliderWidth;
        }

        var range = RowMax[row] - RowMin[row];
        var value = RowMin[row] + (relative * range + SliderWidth / 2) / SliderWidth;
        value = Clamp(value, RowMin[row], RowMax[row]);

        if (_values[row] != value)
        {
            _values[row] = value;
            Invalidate();
            NotifyOwner();
        }
    }

    private int ValueToOffset(int row)
    {
        var range = RowMax[row] - RowMin[row];

        if (range <= 0)
        {
            return 0;
        }

        return (_values[row] - RowMin[row]) * SliderWidth / range;
    }
}
