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

    public virtual void Close() => Owner.Remove(this);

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

    /// <summary>Centre again on the next layout.</summary>
    public void Recentre() => Moved = false;

    public virtual void Show() => Owner.Add(this, 0, 0, true);
}
