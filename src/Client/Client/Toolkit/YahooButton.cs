using System;
using YPool.Client.Drawing;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Toolkit;

/// <summary>
/// <c>y.controls.YahooButton</c>: a bevelled push button around a caption component. Fires an
/// <see cref="ActionEvent"/> when released over itself.
/// </summary>
public class YahooButton : YahooControl
{
    /// <summary>Java <c>setGraphic</c>: diagonal hatching over a w×h area (the "disabled" look).</summary>
    public static void DrawHatch(YahooGraphics graphics, int x, int y, int width, int height)
    {
        for (var i = 0; i < width; i += 2)
        {
            var length = Math.Min(height, width - i) - 1;
            graphics.DrawLine(x + i, y, x + i + length, y + length);
        }

        for (var j = 0; j < height; j += 2)
        {
            var lineLength = Math.Min(width, height - j) - 1;
            graphics.DrawLine(x, y + j, x + lineLength, y + lineLength + j);
        }
    }

    /// <summary>Java <c>yb_c</c>: drawn pressed (pressed and the pointer is over it).</summary>
    protected bool PressedLook;

    /// <summary>Java <c>yb_d</c>: the mouse went down on it.</summary>
    protected bool MouseIsDown;

    protected bool Enabled = true;
    private int _mouseX;
    private int _mouseY;

    protected YahooComponent CaptionComponent;

    /// <summary>Java <c>i</c>: the inner area holding the caption.</summary>
    private readonly YahooControl _inner = new();

    public YahooButton(string caption)
        : this(new YahooLabel(caption))
    {
    }

    public YahooButton(YahooComponent caption)
    {
        CaptionComponent = caption;
        Add(_inner, 10, 1, 1, 1, 1, 0, 0, 3, 3, 3, 3);
        _inner.Add(caption, 10, 0, 1, 1, 1, 0, 0);
    }

    public bool IsEnabled => Enabled;

    public override bool OnMouseDown(MouseEvent e)
    {
        int x = e.X, y = e.Y;

        if (Enabled)
        {
            MouseIsDown = true;
            _mouseX = x;
            _mouseY = y;
            UpdatePressed();
        }

        return true;
    }

    public override bool OnMouseDrag(MouseEvent e)
    {
        int x = e.X, y = e.Y;

        _mouseX = x;
        _mouseY = y;
        UpdatePressed();

        return true;
    }

    public override bool OnMouseUp(MouseEvent e)
    {
        if (PressedLook)
        {
            Parent!.DoEvent(new MouseEvent(this, 0, MouseEventKind.Up, 0, 0));
            DoEvent(new ActionEvent(this));
            MouseIsDown = false;
            UpdatePressed();
        }

        return true;
    }

    /// <summary>Java <c>Je</c>: hatches the face, <paramref name="inset"/> pixels in.</summary>
    protected void HatchFace(YahooGraphics graphics, int inset) =>
        DrawHatch(graphics, inset, inset, GetWidth() - 2 * inset, GetHeight() - 2 * inset);

    /// <summary>Java <c>Oe</c>: the pressed state changed: nudge the caption.</summary>
    protected virtual void OnPressedChanged()
    {
        if (PressedLook)
        {
            CaptionComponent.Left++;
            CaptionComponent.Top++;
        }
        else
        {
            CaptionComponent.Left--;
            CaptionComponent.Top--;
        }

        Invalidate();
    }

    public override void Paint(YahooGraphics g)
    {
        _inner.BackColor = GetFaceColor();
        base.Paint(g);
        g.DrawRoundedFrame(0, 0, GetWidth(), GetHeight(), GetLightColor(), GetDarkColor());

        for (var j = 0; j < 2; j++)
        {
            g.SetColor(GetDarkColor());
            g.MirrorLine(0, 0, 3, 1, GetWidth() - 4, 1, GetWidth(), GetHeight(), j * 2);
            g.MirrorLine(0, 0, 1, 3, 1, GetHeight() - 4, GetWidth(), GetHeight(), j * 2);
            g.SetColor(PressedLook ^ (j % 2 == 0) ? RgbColor.White : GetShadowColor());
            g.MirrorLine(0, 0, 3, 2, GetWidth() - 4, 2, GetWidth(), GetHeight(), j * 2);
            g.MirrorLine(0, 0, 2, 3, 2, GetHeight() - 4, GetWidth(), GetHeight(), j * 2);
        }

        if (!Enabled)
        {
            g.SetColor(GetBackColor());
            HatchFace(g, 3);
        }
    }

    /// <summary>Java <c>Qe</c>.</summary>
    protected void UpdatePressed()
    {
        var was = PressedLook;
        PressedLook = MouseIsDown && _mouseX >= 0 && _mouseX < GetWidth() && _mouseY >= 0 && _mouseY < GetHeight();

        if (was != PressedLook)
        {
            OnPressedChanged();
        }
    }

    public void SetCaption(string caption)
    {
        if (CaptionComponent is YahooLabel label)
        {
            label.SetCaption(caption);
        }
    }

    public void SetEnabled(bool enabled)
    {
        Enabled = enabled;
        Invalidate();
    }
}
