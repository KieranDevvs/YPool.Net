using System.Collections.Generic;

namespace YPool.Client.Phone;

/// <summary>The room.</summary>
/// <param name="Name">What the room is called.</param>
/// <param name="Status">How the connection is.</param>
/// <param name="IsConnected">We are in the room.</param>
/// <param name="Tables">Its tables, in the order of the room's list.</param>
/// <param name="Players">Who is here, in the order of the room's list.</param>
/// <param name="Chat">What has been said.</param>
/// <param name="PlayNow">The button that finds a table.</param>
/// <param name="CreateTable">The button that opens one.</param>
/// <param name="Reconnect">The way back into the room, while we are out of it.</param>
/// <param name="Menu">The room's other buttons.</param>
public sealed record PhoneRoom(
    string Name,
    string Status,
    bool IsConnected,
    IReadOnlyList<PhoneTableCard> Tables,
    IReadOnlyList<PhonePlayer> Players,
    PhoneChat Chat,
    PhoneItem PlayNow,
    PhoneItem CreateTable,
    PhoneItem? Reconnect,
    IReadOnlyList<PhoneItem> Menu);
