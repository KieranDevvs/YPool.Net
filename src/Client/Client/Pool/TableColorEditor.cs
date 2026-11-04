using System;
using YPool.Client.Drawing;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Pool;

/// <summary>
/// The "Custom RGB" popup of the table colour chooser: three sliders, a preview
/// with the hex value, and a close box.
/// </summary>
/// <remarks>
/// Like the original, it uses the toolkit's <see cref="YahooComponent.Clipped"/> flag as "shown"
/// and <see cref="YahooComponent.HitTestDisabled"/> to ignore clicks while hidden; the owner sets
/// both to show it.
/// </remarks>
public class TableColorEditor : YahooComponent
{
    private const int PopupWidth = 236;
    private const int PopupHeight = 128;
    private const int CloseSize = 14;
    private const int SliderLeft = 54;
    private const int SliderWidth = 124;
    private const int SliderHeight = 8;
    private static readonly int[] RowY = [34, 60, 86];
    private static readonly string[] RowLabels = ["Red", "Green", "Blue"];

    private readonly ITableColorEditorOwner? _owner;
    private readonly int[] _values;
    private int _activeRow;

    public TableColorEditor(ITableColorEditorOwner? owner)
        : base(true, PopupWidth, PopupHeight)
    {
        _owner = owner;
        _values = [45, 109, 43];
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
            _owner!.SetCustomTableColorPanelVisible(false);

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

    public RgbColor GetColor() => new(_values[0], _values[1], _values[2]);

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
        g.DrawString("Custom RGB", 76, 18);

        g.DrawRectangle(PopupWidth - CloseSize - 6, 6, CloseSize, CloseSize);
        g.DrawLine(PopupWidth - CloseSize - 3, 9, PopupWidth - 9, 6 + CloseSize - 3);
        g.DrawLine(PopupWidth - 9, 9, PopupWidth - CloseSize - 3, 6 + CloseSize - 3);

        for (var i = 0; i < RowLabels.Length; i++)
        {
            PaintRow(g, i);
        }

        var preview = GetColor();
        g.SetColor(preview);
        g.FillRectangle(144, 102, 78, 18);
        g.SetColor(RgbColor.White);
        g.DrawRectangle(144, 102, 78, 18);
        g.DrawString(ToHex(preview), 150, 116);
    }

    public void SetColor(RgbColor? color)
    {
        if (color is null)
        {
            return;
        }

        _values[0] = color.RedChannel;
        _values[1] = color.GreenChannel;
        _values[2] = color.BlueChannel;
        Invalidate();
    }

    private static int Clamp(int value)
    {
        if (value < 0)
        {
            return 0;
        }

        if (value > 255)
        {
            return 255;
        }

        return value;
    }

    private void NotifyOwner() => _owner?.HandleCustomTableColorChange(GetColor());

    private void PaintRow(YahooGraphics graphics, int row)
    {
        var y = RowY[row];
        graphics.SetColor(RgbColor.Black);
        graphics.DrawString(RowLabels[row], 8, y + 8);
        graphics.SetColor(new RgbColor(45, 45, 45));
        graphics.FillRectangle(SliderLeft, y, SliderWidth, SliderHeight);
        graphics.SetColor(RgbColor.LightGray);
        graphics.DrawRectangle(SliderLeft, y, SliderWidth, SliderHeight);
        var fillWidth = _values[row] * SliderWidth / 255;

        if (fillWidth > 0)
        {
            graphics.SetColor(row == 0 ? new RgbColor(204, 60, 60) : row == 1 ? new RgbColor(74, 170, 82) : new RgbColor(66, 132, 224));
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
        graphics.DrawString(_values[row].ToString(System.Globalization.CultureInfo.InvariantCulture), 188, y + 8);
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

    private static string ToHex(RgbColor color) => $"#{color.RedChannel:X2}{color.GreenChannel:X2}{color.BlueChannel:X2}";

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

        var value = Clamp((relative * 255 + SliderWidth / 2) / SliderWidth);

        if (_values[row] != value)
        {
            _values[row] = value;
            Invalidate();
            NotifyOwner();
        }
    }
}
