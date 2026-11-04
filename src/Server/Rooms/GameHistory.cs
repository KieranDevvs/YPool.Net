using System;
using YPool.Common.Protocol.Wire;

namespace YPool.Server.Rooms;

/// <summary>
/// Port of <c>common.yutils.GameHistory</c> as the pool server uses it: who started a game, when, and the rating
/// changes. Its move buffer (<c>IOBuffer</c>) is never written by pool, so it serialises as an empty 16-byte buffer.
/// </summary>
public sealed class GameHistory : IWireSerializable
{
    private const int BufferSize = 16;

    public GameHistory(long timeMilliseconds, string?[] players, long flags)
    {
        TimeMilliseconds = timeMilliseconds;
        Players = players;
        Flags = flags;
        OldRatings = new int[players.Length];
        NewRatings = new int[players.Length];
    }

    public long TimeMilliseconds { get; }

    public string?[] Players { get; }

    public long Flags { get; }

    public int[] OldRatings { get; }

    public int[] NewRatings { get; }

    public int[]? Result { get; set; }

    public void Write(WireWriter output)
    {
        output.WriteLong(TimeMilliseconds);
        output.WriteLong(Flags);
        output.WriteInt(Players.Length);

        for (var i = 0; i < Players.Length; i++)
        {
            output.WriteString(Players[i] ?? "");
            output.WriteInt(OldRatings[i]);
            output.WriteInt(NewRatings[i]);
            output.WriteInt(Result is not null && i < Result.Length ? Result[i] : 0);
        }

        // IOBuffer.write: length, readPos, writePos, bytes.
        output.WriteInt(BufferSize);
        output.WriteInt(0);
        output.WriteInt(0);
        output.Write(stackalloc byte[BufferSize]);
    }

    public void Read(WireReader input) => throw new NotSupportedException("The server only writes game histories.");
}
