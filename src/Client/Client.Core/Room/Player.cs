using System.Collections.Generic;

namespace YPool.Client.Core.Room;

/// <summary>A player in the room (Java <c>y.utils.Id</c>).</summary>
public sealed class Player
{
    public const short ProvisionalRating = short.MinValue;

    internal Player(string name, string caption)
    {
        Name = name;
        Caption = caption;
    }

    public string Name { get; }

    /// <summary>Display name (the server sends the name twice; Yahoo used it for nicknames).</summary>
    public string Caption { get; }

    /// <summary>Rating, or <see cref="ProvisionalRating"/> for fewer than 20 games.</summary>
    public int Rating { get; internal set; } = ProvisionalRating;

    public bool IsProvisional => Rating == ProvisionalRating;

    public int Avatar { get; internal set; }

    /// <summary>Public flags; bits 0–3 select the status icons, bit 2/1 mark staff (see <see cref="AdminLevel"/>).</summary>
    public int PublicFlags { get; internal set; }

    /// <summary>Java <c>Id.getAdminFlags</c>: 1 for admins, -1 for bit 3, else 0.</summary>
    public int AdminLevel => (PublicFlags & 4) != 0 || (PublicFlags & 2) != 0 ? 1 : (PublicFlags & 8) == 0 ? 0 : -1;

    /// <summary>The tables this player is at (watching or seated).</summary>
    public List<TableInfo> Tables { get; } = [];

    /// <summary>We sent this player an invitation (so a decline is reported).</summary>
    public bool HasSentInvitation { get; internal set; }

    public override string ToString() => Name;
}
