namespace YPool.Client.Toolkit;

/// <summary>The order of a <see cref="YahooListBox"/>'s items.</summary>
public abstract class ListItemSort : Sort<ListItem>
{
    /// <summary>Stores a sort key on the item (see <see cref="YahooListBox.Update(ListItem, int, object?)"/>).</summary>
    public abstract void SetValue(ListItem item, int value, object? obj);
}
