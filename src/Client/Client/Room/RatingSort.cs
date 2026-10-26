using YPool.Client.Toolkit;

namespace YPool.Client.Room;

/// <summary><c>y.yutils.RatingSort</c>: the player list's order (rating colour, rating, name; or a column).</summary>
public sealed class RatingSort(bool reverse, bool useProvisionalColor, RoomApplet applet) : ListItemSort
{
    public override int Compare(ListItem item, ListItem item1)
    {
        var id = (Id)item.Data!;
        var otherId = (Id)item1.Data!;
        var column = item.GetSortColumn();
        int result;

        if (column == 0)
        {
            result = RoomApplet.CompareIdsByRating(id, otherId, item, item1);
        }
        else
        {
            var rating = StringToRating(item.Cells[column]);
            var otherRating = StringToRating(item1.Cells[column]);
            result = rating != otherRating ? (rating <= otherRating ? -1 : 1) : 0;
        }

        if (reverse && column == 1 && !useProvisionalColor)
        {
            result *= -1;
        }

        if (result == 0)
        {
            if (item.Index == item1.Index)
            {
                return 0;
            }

            return item.Index <= item1.Index ? -1 : 1;
        }

        return result;
    }

    public override void SetValue(ListItem item, int value, object? obj) => item.Rating = value;

    private int StringToRating(string? ratingText)
    {
        if (string.IsNullOrEmpty(ratingText) || ratingText == applet.Provisional)
        {
            return useProvisionalColor ? int.MaxValue : -1;
        }

        return int.Parse(ratingText, System.Globalization.CultureInfo.InvariantCulture);
    }
}
