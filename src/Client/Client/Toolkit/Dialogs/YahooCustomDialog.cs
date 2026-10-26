namespace YPool.Client.Toolkit.Dialogs;

/// <summary>
/// <c>y.dialogs.YahooCustomDialog</c>: a panel shown on top of a container (absolutely placed), centred until the
/// user drags it.
/// </summary>
public class YahooCustomDialog : YahooControl
{
    /// <summary>Java <c>container</c>: what the dialog is shown over.</summary>
    protected YahooControl Owner;

    /// <summary>Java <c>ycd_b</c> / <c>ycd_c</c> / <c>ycd_d</c>: a drag in progress, and where it started.</summary>
    protected int DragStartX;
    protected int DragStartY;
    protected bool Dragging;

    /// <summary>Java <c>e</c>: moved by the user (no longer re-centred).</summary>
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
            var x = (Owner.GetWidth() - GetWidth()) / 2;
            var y = (Owner.GetHeight() - GetHeight()) / 2;

            if (x != Left || y != Top)
            {
                SetBounds(x, y, GetWidth(), GetHeight());
            }
        }
    }

    /// <summary>Java <c>Rw</c>: centre again on the next layout.</summary>
    public void Recentre() => Moved = false;

    public virtual void Show() => Owner.Add(this, 0, 0, true);
}
