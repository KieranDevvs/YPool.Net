using System.Collections.Generic;
using YPool.Common.Tests.Fuzz;
using YPool.Original.Numerics;
using YPool.Original.Pool;

namespace YPool.Common.Tests.Reference;

/// <summary>Plays the fuzzer's shots on the physics as ported from the original (tests/Original).</summary>
internal static class OriginalShots
{
    /// <summary>A fresh training table, ready for any shot.</summary>
    public static PoolGame BlankTable()
    {
        var game = new PoolGame(new PoolContext(() => 0.0));
        game.Initialize(new Dictionary<string, string> { ["training"] = "1" }, new NullPoolHandler(), 1);
        game.Setup();
        game.Engine.LogMessages = false;
        game.Running = true;
        game.Turn = 0;
        game.Phase = GamePhase.Aiming;

        return game;
    }

    /// <summary>A fresh table with the balls where a shot has them.</summary>
    public static PoolGame NewTable(FuzzShot shot)
    {
        var game = BlankTable();
        var pocket = game.Context.Geometry.Pockets[0];

        for (var ball = 0; ball < FuzzShot.BallCount; ball++)
        {
            if (shot.Off[ball])
            {
                game.Engine.SetPosition(ball, pocket.X, pocket.Y, pocket.IndexByte);
            }
            else
            {
                game.Engine.SetPosition(ball, Fixed.FromRaw(shot.X[ball]), Fixed.FromRaw(shot.Y[ball]), -1);
            }
        }

        return game;
    }

    /// <summary>Strikes the cue ball (false: the table wouldn't take the shot).</summary>
    public static bool Strike(FuzzShot shot, PoolGame game) =>
        game.DoStrike(0, 0, Point(shot.CueTip.X, shot.CueTip.Y), Point(shot.English.X, shot.English.Y), new YIPoint(), -1);

    private static YIPoint Point(int x, int y) => new(Fixed.FromRaw(x), Fixed.FromRaw(y));
}
