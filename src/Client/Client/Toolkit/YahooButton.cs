using System;
using YPool.Client.Drawing;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Toolkit;

/// <summary>
/// A bevelled push button around a caption component. Fires an
/// <see cref="ActionEvent"/> when released over itself.
/// </summary>
public class YahooButton : YahooControl
{
    /// <summary>Diagonal hatching over a w×h area (the "disabled" look).</summary>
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

    /// <summary>Drawn pressed (pressed and the pointer is over it).</summary>
    protected bool PressedLook;

    /// <summary>The mouse went down on it.</summary>
    protected bool MouseIsDown;

    protected bool Enabled = true;
    private int _mouseX;
    private int _mouseY;

    protected YahooComponent CaptionComponent;

    /// <summary>The inner area holding the caption.</summary>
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
        var x = e.X;
        var y = e.Y;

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
        var x = e.X;
        var y = e.Y;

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

    /// <summary>It is no longer pressed, and nothing comes of the press.</summary>
    public override bool OnMouseTakenAway(MouseEvent e)
    {
        MouseIsDown = false;
        UpdatePressed();

        return true;
    }

    /// <summary>Hatches the face, <paramref name="inset"/> pixels in.</summary>
    protected void HatchFace(YahooGraphics graphics, int inset) =>
        DrawHatch(graphics, inset, inset, Width - 2 * inset, Height - 2 * inset);

    /// <summary>The pressed state changed: nudge the caption.</summary>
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
        g.DrawRoundedFrame(0, 0, Width, Height, GetLightColor(), GetDarkColor());

        for (var j = 0; j < 2; j++)
        {
            g.SetColor(GetDarkColor());
            g.MirrorLine(0, 0, 3, 1, Width - 4, 1, Width, Height, j * 2);
            g.MirrorLine(0, 0, 1, 3, 1, Height - 4, Width, Height, j * 2);
            g.SetColor(PressedLook ^ (j % 2 == 0) ? RgbColor.White : GetShadowColor());
            g.MirrorLine(0, 0, 3, 2, Width - 4, 2, Width, Height, j * 2);
            g.MirrorLine(0, 0, 2, 3, 2, Height - 4, Width, Height, j * 2);
        }

        if (!Enabled)
        {
            g.SetColor(GetBackColor());
            HatchFace(g, 3);
        }
    }

    protected void UpdatePressed()
    {
        var was = PressedLook;
        PressedLook = MouseIsDown && _mouseX >= 0 && _mouseX < Width && _mouseY >= 0 && _mouseY < Height;

        if (was != PressedLook)
        {
            OnPressedChanged();
        }
    }

    /// <summary>The caption's text (empty for a button showing something else, an image).</summary>
    public string Caption => CaptionComponent is YahooLabel label ? label.Caption : "";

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
