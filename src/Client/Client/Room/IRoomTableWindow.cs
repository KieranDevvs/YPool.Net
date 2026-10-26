using System.Collections.Generic;
using YPool.Client.Toolkit;

namespace YPool.Client.Room;

/// <summary>A table window as the room drives it (Java <c>YahooTable</c>'s room-facing methods).</summary>
public interface IRoomTableWindow
{
    RoomTable Table { get; }

    /// <summary>Java <c>addId</c>.</summary>
    void AddId(Id id);

    /// <summary>Java <c>jq</c>.</summary>
    void RemoveId(Id id);

    /// <summary>Java <c>addToList</c>: a player's rating changed.</summary>
    void AddToList(Id id);

    /// <summary>Java <c>ar</c>.</summary>
    void OnPublicFlagsChanged(Id id, int oldFlags, int newFlags);

    void NotifyChangePrivacy(int privacy);

    void NotifyChangeProperties(IReadOnlyDictionary<string, string> properties);

    void NotifyInvited();

    /// <summary>Java <c>close</c>.</summary>
    void CloseWindow();
}
