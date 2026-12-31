using System.Collections.Generic;

namespace YPool.Client.Core.Room;

/// <summary>
/// The results of games that this program has shown. The server sends a result until it knows that it was heard, so one can come
/// again after the connection was lost.
/// </summary>
public sealed class HeardResults
{
    private readonly HashSet<(string Player, string Room, long Epoch, long Number)> _heard = [];

    /// <summary>Notes that a result has come. Gives whether it is new.</summary>
    /// <param name="player">Whom it was sent to.</param>
    /// <param name="room">The room.</param>
    /// <param name="epoch">Which run of the server numbered it.</param>
    /// <param name="number">Its number.</param>
    public bool Add(string player, string room, long epoch, long number) => _heard.Add((player, room, epoch, number));
}
