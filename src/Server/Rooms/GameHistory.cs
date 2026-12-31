using System;
using YPool.Common.Protocol.Wire;
using YPool.Data;

namespace YPool.Server.Rooms;

/// <summary>What the database keeps of a rated game, in the original's encoding.</summary>
public static class GameHistory
{
    /// <summary>The record of a game.</summary>
    /// <param name="game">The game.</param>
    /// <param name="before">The two players' ratings before it, by seat.</param>
    /// <param name="after">The same after it.</param>
    /// <param name="results"><see cref="Ratings.Won"/> or <see cref="Ratings.Lost"/>, by seat.</param>
    public static PoolGameRecord RecordOf(RatedGame game, int[] before, int[] after, int[] results) => new()
    {
        PlayedAt = game.Started.UtcDateTime,
        Players = Blob(writer =>
        {
            writer.WriteShort(2);
            writer.WriteString(game.Player0);
            writer.WriteString(game.Player1);
        }),
        OldRatings = Blob(writer => WriteRatings(writer, before)),
        NewRatings = Blob(writer => WriteRatings(writer, after)),
        GameData = null,
        Flags = 1L << (int)game.Kind,
        Result = Blob(writer =>
        {
            foreach (var result in results)
            {
                writer.WriteInt(result);
            }
        }),
    };

    private static void WriteRatings(JavaDataWriter writer, int[] ratings)
    {
        writer.WriteShort(ratings.Length);

        foreach (var rating in ratings)
        {
            writer.WriteInt(rating);
        }
    }

    private static byte[] Blob(Action<JavaDataWriter> write)
    {
        var writer = new JavaDataWriter();
        write(writer);

        return writer.ToArray();
    }
}
