namespace YPool.Client.Toolkit.Dialogs;

/// <summary>
/// A panel shown on top of a container (absolutely placed), centred until the
/// user drags it.
/// </summary>
public class YahooCustomDialog : YahooControl
{
    /// <summary>What the dialog is shown over.</summary>
    protected YahooControl Owner;

    /// <summary>A drag in progress, and where it started.</summary>
    protected int DragStartX;
    protected int DragStartY;
    protected bool Dragging;

    /// <summary>Moved by the user (no longer re-centred).</summary>
    protected bool Moved;

    public YahooCustomDialog(YahooControl owner)
        : base(true)
    {
        Owner = owner;
    }

    /// <summary>Takes the dialog away (nothing if it has gone already).</summary>
    public virtual void Close()
    {
        if (Owner.Children.Contains(this))
        {
            Owner.Remove(this);
        }
    }

    public override void Layout()
    {
        base.Layout();

        if (!Moved)
        {
            var x = (Owner.Width - Width) / 2;
            var y = (Owner.Height - Height) / 2;

            if (x != Left || y != Top)
            {
                SetBounds(x, y, Width, Height);
            }
        }
    }

    /// <summary>It is there for the page to show, which it does in its own way.</summary>
    private static bool IsOnPhone => YahooFrame.WindowSystem is { HasPhoneScreen: true };

    /// <summary>What isn't seen isn't hit either.</summary>
    public override bool Contains(int x, int y) => !IsOnPhone && base.Contains(x, y);

    protected internal override void PaintOverlays(YahooGraphics graphics, int left, int top, int right, int bottom)
    {
        if (!IsOnPhone)
        {
            base.PaintOverlays(graphics, left, top, right, bottom);
        }
    }

    /// <summary>Centre again on the next layout.</summary>
    public void Recentre() => Moved = false;

    public virtual void Show() => Owner.Add(this, 0, 0, true);
}
