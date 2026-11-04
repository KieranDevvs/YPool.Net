using System.Collections.Generic;
using YPool.Client.Drawing;

namespace YPool.Client.Toolkit;

/// <summary><c>y.utils.Id</c>: a player in the room, as the client knows them.</summary>
public class Id
{
    /// <summary>Java <c>YahooUtils.provisional</c>: the rating of a player with too few games.</summary>
    public const int Provisional = short.MinValue;

    /// <summary>Java <c>getAdminFlags</c>: 1 for an administrator (flag 4 or 2), -1 for flag 8, else 0.</summary>
    public static int GetAdminFlags(int flags)
    {
        if ((flags & 4) != 0 || (flags & 2) != 0)
        {
            return 1;
        }

        return (flags & 8) == 0 ? 0 : -1;
    }

    public string Name;
    public int PublicFlags;
    public int AdminFlags;
    public string Caption;
    public int Rating = Provisional;

    /// <summary>Java <c>str</c>: the rating as shown (a number or the "provisional" text).</summary>
    public string RatingText = "";

    public RgbColor? Color;

    /// <summary>Java <c>idListItem</c>: the player's row in the room's player list.</summary>
    public ListItem? IdListItem;

    /// <summary>Java <c>inviteListItem</c>: the player's row in the invite list.</summary>
    public ListItem? InviteListItem;

    /// <summary>Java <c>tables</c> (a <c>Vector&lt;y.yutils.Table&gt;</c>; that class isn't ported yet).</summary>
    public readonly List<object> Tables = [];

    /// <summary>Java <c>hasSentInviation</c>.</summary>
    public bool HasSentInvitation;

    /// <summary>Java <c>avatar</c>: index into the avatar images.</summary>
    public int Avatar;

    public Id(string name, string caption)
    {
        Name = name;
        Caption = caption;
    }

    public void SetPublicFlags(int value)
    {
        PublicFlags = value;
        AdminFlags = GetAdminFlags(value);
    }
}
