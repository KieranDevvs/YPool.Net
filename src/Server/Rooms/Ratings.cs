using System;

namespace YPool.Server.Rooms;

/// <summary>The rating calculation for a finished game, and its constants.</summary>
public static class Ratings
{
    /// <summary>Shown instead of a rating until 20 games are played.</summary>
    public const short Provisional = short.MinValue;

    /// <summary>What a seat's game came to, as it is kept.</summary>
    public const int Won = 1;
    public const int Lost = 2;

    /// <summary>
    /// New ratings after a game. <paramref name="turnResult"/> per seat: 1 won, 2 lost, anything else drew.
    /// Integer arithmetic (including truncating division and <c>(int)</c> casts) follows the original exactly.
    /// </summary>
    public static int[] Compute(int[] oldRating, int[] turnResult)
    {
        var newRating = (int[])oldRating.Clone();
        var winnerSum = 0;
        var winnerCount = 0;
        var loserSum = 0;
        var loserCount = 0;
        var drawAverage = 0;
        var drawCount = 0;

        for (var i = 0; i < turnResult.Length; i++)
        {
            if (turnResult[i] == Won)
            {
                winnerSum += oldRating[i];
                winnerCount++;
            }
            else if (turnResult[i] == Lost)
            {
                loserSum += oldRating[i];
                loserCount++;
            }
            else
            {
                drawAverage += oldRating[i];
                drawCount++;
            }
        }

        var noDrawCount = winnerCount + loserCount;
        var noDrawAverage = noDrawCount > 0 ? (winnerSum + loserSum) / noDrawCount : 0;

        if (drawCount > 0)
        {
            drawAverage /= drawCount;
        }

        long drawSd = 0;
        long noDrawSd = 0;

        for (var i = 0; i < turnResult.Length; i++)
        {
            if (turnResult[i] == Won || turnResult[i] == Lost)
            {
                var delta = oldRating[i] - noDrawAverage;
                noDrawSd += delta * delta; // int multiply, as in the original
            }
            else
            {
                var delta = oldRating[i] - drawAverage;
                drawSd += delta * delta;
            }
        }

        if (noDrawCount > 0)
        {
            noDrawSd /= noDrawCount;
            noDrawSd = (int)Math.Sqrt(noDrawSd);
        }

        if (drawCount > 0)
        {
            drawSd /= drawCount;
            drawSd = (int)Math.Sqrt(drawSd);
        }

        var signal = (sbyte)(winnerSum >= loserSum ? 1 : -1);
        var delta1 = (int)(20 - 40 * Math.Atan(signal * noDrawSd / 300D) / Math.PI);
        var delta2 = (int)(5 - 10 * Math.Atan(drawSd / 300D) / Math.PI);

        for (var i = 0; i < oldRating.Length; i++)
        {
            if (turnResult[i] == Won)
            {
                newRating[i] += delta1;
            }
            else if (turnResult[i] == Lost)
            {
                newRating[i] -= delta1;
            }
            else if (newRating[i] > drawAverage)
            {
                newRating[i] -= delta2;
            }
            else
            {
                newRating[i] += delta2;
            }
        }

        return newRating;
    }
}
