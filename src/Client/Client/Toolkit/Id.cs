using System.Collections.Generic;
using YPool.Client.Drawing;

namespace YPool.Client.Toolkit;

/// <summary>A player in the room, as the client knows them.</summary>
public class Id
{
    /// <summary>The rating of a player with too few games.</summary>
    public const int Provisional = short.MinValue;

    /// <summary>1 for an administrator (flag 4 or 2), -1 for flag 8, else 0.</summary>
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

    /// <summary>The rating as shown (a number or the "provisional" text).</summary>
    public string RatingText = "";

    public RgbColor? Color;

    /// <summary>The player's row in the room's player list.</summary>
    public ListItem? IdListItem;

    /// <summary>The player's row in the invite list.</summary>
    public ListItem? InviteListItem;

    /// <summary>The tables the player is at (<see cref="YPool.Client.Room.RoomTable"/> objects, kept untyped).</summary>
    public readonly List<object> Tables = [];

    public bool HasSentInvitation;

    /// <summary>Index into the avatar images.</summary>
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
