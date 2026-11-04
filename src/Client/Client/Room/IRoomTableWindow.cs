using System.Collections.Generic;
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

    void NotifyChangePrivacy(int privacy);

    void NotifyChangeProperties(IReadOnlyDictionary<string, string> properties);

    void NotifyInvited();

    void CloseWindow();
}
