using System.Text;
using YPool.Client.Core.Text;
using YPool.Common.Pool.Kernel;

namespace YPool.Client.Room;

/// <summary>How a table's settings read in the list of tables and in an invitation.</summary>
public static class PoolTableOptions
{
    /// <summary>The seats of a table, not counting practice tables, which have one.</summary>
    public const int SeatCount = 2;

    /// <summary>The settings, then what the table's maker says of it.</summary>
    public static string Describe(TableSettings settings, string description, RoomApplet applet)
    {
        var text = new StringBuilder(applet.LookupString(settings.Kind == GameKind.NineBall ? TextId.NineBallOption : TextId.EightBallOption));

        if (!settings.Training)
        {
            text.Append(' ').Append(settings.Timer > 0 ? $"{settings.Timer}{applet.LookupString(TextId.SecondsPerMove)}" : applet.LookupString(TextId.NoTimer));

            if (settings.Rated)
            {
                text.Append(applet.LookupString(TextId.Rated));
            }

            if (!settings.Forfeits)
            {
                text.Append(' ').Append(applet.UiText("option_no_forfeits", "nobody can be made to forfeit."));
            }
        }

        return description.Length > 0 ? text.Append(' ').Append(description).ToString() : text.ToString();
    }
}
