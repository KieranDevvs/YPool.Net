namespace YPool.Client.Toolkit;

/// <summary>
/// By the text of the list box's sort column (compared ordinally, by UTF-16 code
/// unit), then by insertion order.
/// </summary>
public class NameSort : ListItemSort
{
    public override int Compare(ListItem a, ListItem b)
    {
        var column = a.SortColumn;
        var result = string.CompareOrdinal(a.Cells[column], b.Cells[column]);

        if (result == 0)
        {
            if (a.Index == b.Index)
            {
                return 0;
            }

            return a.Index <= b.Index ? -1 : 1;
        }

        return result;
    }

    public override void SetValue(ListItem item, int value, object? obj)
    {
    }
}
