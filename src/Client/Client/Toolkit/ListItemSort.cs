namespace YPool.Client.Toolkit;

/// <summary><c>y.utils.ListItemSort</c>: the order of a <see cref="YahooListBox"/>'s items.</summary>
public abstract class ListItemSort : Sort<ListItem>
{
    /// <summary>Java <c>setValue</c>: stores a sort key on the item (see <see cref="YahooListBox.Update(ListItem, int, object?)"/>).</summary>
    public abstract void SetValue(ListItem item, int value, object? obj);
}
