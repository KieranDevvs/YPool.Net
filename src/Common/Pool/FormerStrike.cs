using System;
using System.Linq;
using YPool.Common.Pool.Kernel;

namespace YPool.Common.Pool;

/// <summary>
/// Strikes as they used to be recorded, in the shot recorder's first files and in the original's sessions: the cue tip is a place on
/// the table, pulled back further already on a break with the extra power, and the ball a strike names is the client's word.
/// </summary>
public static class FormerStrike
{
    /// <summary>The furthest a cue's tip goes from the ball's centre (16.16): the ball's radius and a full pull.</summary>
    private const int LongestTip = (10 << 16) + Aiming.FullPull;

    /// <summary>The strike as it was aimed: the tip from the ball's centre, no further back than the cue goes, and the ball it leads to.</summary>
    /// <param name="before">The table just before the strike.</param>
    /// <param name="turn">The seat that struck.</param>
    /// <param name="index">The ball struck.</param>
    /// <param name="cueTip">Where the cue's tip was on the table (16.16).</param>
    /// <param name="offset">Where on the ball it struck, from the middle: the spin.</param>
    /// <param name="hint">The ball the client named, or -1.</param>
    /// <param name="asAimed">The tip is where the player pulled it, not further back for the extra power.</param>
    public static StrikeInfo Read(ShownGame before, int turn, int index, Vec cueTip, Vec offset, int hint, bool asAimed = false)
    {
        var ball = before.Balls[index];
        var tip = Vectors.Less(cueTip, new Vec(ball.X.Raw, ball.Y.Raw));

        if (!asAimed && before.Engine.IsBoosted(index, hint))
        {
            tip = new Vec(Unstretched(tip.X), Unstretched(tip.Y));
        }

        // It was cut to whole pixels, which could leave it a little further back than the cue goes.
        var over = Vectors.Length(tip) - LongestTip;

        if (over > 0)
        {
            tip = Vectors.Shorten(tip, over + 1);
        }

        return new StrikeInfo(turn, index, tip, offset, before.Engine.Ahead(index, tip).Ball);
    }

    /// <summary>What the game makes into <paramref name="stretched"/> on a break with the extra power (<see cref="Aiming.Stretched"/>).</summary>
    private static int Unstretched(int stretched)
    {
        var near = (int)Math.Round(stretched / 1.4);

        return Enumerable.Range(near - 2, 5).OrderBy(side => Math.Abs((long)Aiming.Stretched(new Vec(side, 0)).X - stretched)).First();
    }
}
