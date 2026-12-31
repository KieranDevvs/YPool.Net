using YPool.Client.Drawing;
using YPool.Client.Toolkit.Input;

namespace YPool.Client.Toolkit.Dialogs;

/// <summary>
/// A <see cref="YahooCustomDialog"/> with a navy title bar, a bevel, and an inner
/// area that receives everything added to it. Dragging the border or title moves it.
/// </summary>
public class YahooDialog : YahooCustomDialog
{
    protected readonly YahooControl Content = new();

    /// <summary>The title.</summary>
    protected readonly YahooLabel TitleLabel;

    /// <summary>What is in it, under the title.</summary>
    internal YahooControl Body => Content;

    /// <summary>The title bar's text.</summary>
    public string Title => TitleLabel.Caption;

    public YahooDialog(YahooControl owner)
        : this(owner, "")
    {
    }

    public YahooDialog(YahooControl owner, string title)
        : base(owner)
    {
        Owner = owner;
        AddChild(TitleLabel = new YahooLabel(title), 10, 1, 0, 1, 1, 0, 0, 4, 4, 0, 4, false, false);
        TitleLabel.SetBackColor(DefaultColor);
        TitleLabel.SetFont(0, FontStyle.Bold, 12);
        TitleLabel.SetForeColor(RgbColor.White);
        AddChild(Content, 10, 0, 1, 1, 1, 0, 1, 4, 4, 4, 4, false, false);
        SetColors(RgbColor.Black, RgbColor.LightGray, RgbColor.LightGray, RgbColor.Black, RgbColor.White, RgbColor.DarkGray);
    }

    /// <summary>Everything added to the dialog goes into its inner area.</summary>
    public override void Add(YahooComponent c, int align, int fill, int grow, int colSpan, int rowSpan, int col, int row,
        int marginTop, int marginLeft, int marginBottom, int marginRight, bool absolute, bool overlay) =>
        Content.Add(c, align, fill, grow, colSpan, rowSpan, col, row, marginTop, marginLeft, marginBottom, marginRight, absolute, overlay);

    public override bool OnMouseDown(MouseEvent e)
    {
        var x = e.X;
        var y = e.Y;

        if (y >= Height - 4 || y < 4 || x < 4 || x >= Width - 4 || e.Target == TitleLabel)
        {
            Dragging = true;
            DragStartX = x;
            DragStartY = y;
        }

        return true;
    }

    public override bool OnMouseDrag(MouseEvent e)
    {
        var x = e.X;
        var y = e.Y;

        if (Dragging)
        {
            var newX = GetWorldLeft(Owner) + x - DragStartX;
            var newY = GetWorldTop(Owner) + y - DragStartY;

            if (newX + Width < 4)
            {
                newX = -Width + 4;
            }

            if (newY + Height < 4)
            {
                newY = -Height + 4;
            }

            if (newX + 4 >= Owner.Width)
            {
                newX = Owner.Width - 4;
            }

            if (newY + 4 >= Owner.Height)
            {
                newY = Owner.Height - 4;
            }

            SetLocation(newX, newY);
            Moved = true;
            Owner.RequestUpdate();
        }

        return true;
    }

    public override bool OnMouseUp(MouseEvent e)
    {
        Dragging = false;
        return true;
    }

    public override void Paint(YahooGraphics g)
    {
        base.Paint(g);
        g.DrawBevel(0, 0, Width, Height, false);
    }
}
