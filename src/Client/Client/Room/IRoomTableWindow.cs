using System;
using YPool.Client.Toolkit;

namespace YPool.Client.Room;

/// <summary>A table window as the room drives it (the table's room-facing methods).</summary>
public interface IRoomTableWindow
{
    RoomTable Table { get; }

    void AddId(Id id);

    void RemoveId(Id id);

    /// <summary>A player's rating changed.</summary>
    void AddToList(Id id);

    void OnPublicFlagsChanged(Id id, int oldFlags, int newFlags);

    /// <summary>
    /// Whether the player may leave the room at once. If that would leave a rated game of theirs, they are asked first, and
    /// <paramref name="leave"/> is done only if they forfeit it.
    /// </summary>
    bool MayLeaveRoom(Action leave);

    /// <summary>Leaving the room now would leave a rated game of ours here, and we haven't said that we forfeit it.</summary>
    bool AsksBeforeLeavingRoom { get; }

    void CloseWindow();
}
