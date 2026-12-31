namespace YPool.Data;

/// <summary>
/// How many times a player has come into a room by their own doing. A screen that comes back by itself is refused if the player has come
/// in on another one since.
/// </summary>
public sealed class RoomLogin
{
    /// <summary>The account.</summary>
    public string Name { get; set; } = "";

    /// <summary>The room's port name (<c>yport</c>).</summary>
    public string Room { get; set; } = "";

    public long Number { get; set; }

    public Account? Account { get; set; }
}
