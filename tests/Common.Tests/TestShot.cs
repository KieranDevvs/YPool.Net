using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using YPool.Common.Numerics;
using YPool.Common.Pool;
using YPool.Common.Pool.Kernel;

namespace YPool.Common.Tests;

/// <summary>
/// A shot of the cue ball on a table with only the balls a test needs, and where they were after each tick. Places are raw
/// 1/65536 pixels, so a shot that once went wrong is played again to the last bit.
/// </summary>
internal sealed class TestShot
{
    private const double Pixel = 65536;
    private const int MostTicks = 5_000;

    private readonly ShownGame _game;
    private readonly List<(double X, double Y, int Pocket)[]> _frames = [];

    private TestShot(ShownGame game) => _game = game;

    /// <summary>The first ball the cue ball is said to have hit, or -1.</summary>
    public int FirstHit => _game.Engine.Report.FirstHit;

    /// <summary>The ball said to be ahead of the cue ball before the strike, or -1.</summary>
    public int Ahead { get; private init; } = -1;

    /// <summary>The last tick, once every ball is still. (Tick 0 is before the strike.)</summary>
    public int LastTick => _frames.Count - 1;

    /// <summary>The balls that were on the table to begin with.</summary>
    public IReadOnlyList<int> Balls { get; private init; } = [];

    /// <summary>Plays a shot to its end.</summary>
    /// <param name="balls">Each ball's number and place, such as <c>0:9830400,2949120 1:29491200,2949120</c>.</param>
    /// <param name="tip">Where the cue's tip is, from the cue ball's centre.</param>
    /// <param name="spin">Where on the ball it strikes, in pixels from the middle.</param>
    /// <param name="hint">The ball the shooter's screen names, or -1.</param>
    public static TestShot Play(string balls, (int X, int Y) tip, (int X, int Y) spin = default, int hint = -1)
    {
        var places = balls.Split(' ').Select(Place).ToDictionary(ball => ball.Number, ball => (ball.X, ball.Y));
        var game = new ShownGame(PlayedGame.SettingsOf("8ball"), new NullEngineHandler());

        game.Engine.Settle([.. game.Balls.Select(ball => places.TryGetValue(ball.Index, out var place)
            ? new BallPosition(ball.Index, Fixed.FromRaw(place.X), Fixed.FromRaw(place.Y), -1)
            : new BallPosition(ball.Index, Fixed.FromInt(470 - 20 * ball.Index), Fixed.FromInt(317), 0))]);

        var shot = new TestShot(game) { Balls = [.. places.Keys], Ahead = game.Engine.Ahead(0, new Vec(tip.X, tip.Y)).Ball };
        shot.AddFrame();
        game.Engine.Strike(0, new Aim(new Vec(tip.X, tip.Y), new Vec(spin.X << 16, spin.Y << 16), hint, default), draw: 0);

        do
        {
            shot.Tick();
        }
        while (game.Engine.Moving && shot.LastTick < MostTicks);

        return shot;
    }

    private static (int Number, int X, int Y) Place(string ball)
    {
        var parts = ball.Split(':', ',').Select(part => int.Parse(part, CultureInfo.InvariantCulture)).ToArray();

        return (parts[0], parts[1], parts[2]);
    }

    /// <summary>One more tick.</summary>
    public void Tick()
    {
        _game.Engine.Tick();
        AddFrame();
    }

    private void AddFrame() => _frames.Add([.. _game.Balls.Select(ball => (ball.X.Raw / Pixel, ball.Y.Raw / Pixel, (int)ball.PocketIndex))]);

    /// <summary>Where a ball is after a tick, in pixels.</summary>
    public (double X, double Y) At(int tick, int ball) => (_frames[tick][ball].X, _frames[tick][ball].Y);

    /// <summary>The pocket a ball is in after a tick, or -1.</summary>
    public int PocketAt(int tick, int ball) => _frames[tick][ball].Pocket;

    /// <summary>How far a ball has gone in a tick.</summary>
    public double Moved(int tick, int ball) => Distance(At(tick - 1, ball), At(tick, ball));

    /// <summary>The closest two balls on the table have come, centre to centre.</summary>
    public double Closest()
    {
        var closest = double.MaxValue;

        for (var tick = 0; tick <= LastTick; tick++)
        {
            foreach (var first in Balls)
            {
                foreach (var second in Balls)
                {
                    if (first < second && PocketAt(tick, first) < 0 && PocketAt(tick, second) < 0)
                    {
                        closest = Math.Min(closest, Distance(At(tick, first), At(tick, second)));
                    }
                }
            }
        }

        return closest;
    }

    public static double Distance((double X, double Y) first, (double X, double Y) second) =>
        Math.Sqrt((first.X - second.X) * (first.X - second.X) + (first.Y - second.Y) * (first.Y - second.Y));
}
