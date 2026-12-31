using System;
using System.Linq;
using Xunit;
using YPool.Original;
using YPool.Original.Pool;

namespace YPool.Client.Core.Tests.Original;

/// <summary>What the original did with the recorded shots whose mistakes were fixed first (docs/divergences.md rows 44, 45 and 54).</summary>
public class OriginalMistakeTests
{
    [Fact]
    public void ItLetABallPassThroughAnother()
    {
        var shot = OriginalShot.Load("ypool-shots-pass-through-repro.json").Values.Single();
        var game = shot.Before();
        game.Context.LegacyOverlapPassThrough = true;
        Assert.True(shot.Strike(game));
        var closest = double.MaxValue;

        for (var tick = 0; tick < 100; tick++)
        {
            game.Engine.HandleTimer(15);
            closest = Math.Min(closest, game.Balls[2].Distance(game.Balls[15]).ToDouble());
        }

        Assert.InRange(closest, 5, 6);
    }

    [Fact]
    public void ItPushedABallThroughAnotherOffACushion()
    {
        var shot = OriginalShot.Load("ypool-shots-cushion-teleport-repro.json").Values.Single();
        var game = shot.Before();
        RecordedPhysics.BeforeFuzzing(game.Context);
        Assert.True(shot.Strike(game));
        var longest = 0.0;

        for (var tick = 0; tick < 100; tick++)
        {
            var place = game.Balls[4].NewCopy();
            game.Engine.HandleTimer(15);
            longest = Math.Max(longest, game.Balls[4].Distance(place).ToDouble());
        }

        Assert.InRange(longest, 39, 41);
    }

    /// <summary>
    /// The server's result arrives 20 ticks before the end, with the client's potted ball still on its way to the rail: the next potted
    /// ball stopped on top of it.
    /// </summary>
    [Fact]
    public void ItStackedOneBallOnAnotherOnTheRail()
    {
        var shots = OriginalShot.Load("ypool-shots-rail-repro.json");
        var server = shots[4].Before();
        var client = shots[4].Before();
        client.Context.LegacyRailTiming = true;
        server.Engine.Active = true;
        client.Engine.Active = true;
        Assert.True(shots[4].Strike(server) && shots[4].Strike(client));
        var ticks = RunToStop(server);

        for (var tick = 0; tick < ticks - 20; tick++)
        {
            client.Engine.HandleTimer(15);
        }

        EndShot(server, client);
        Assert.NotEmpty(client.Engine.PendingRailBalls.Concat(client.Engine.RollingRailBalls));
        Assert.True(shots[5].Strike(server) && shots[5].Strike(client));
        RunToStop(server);
        RunToStop(client);
        EndShot(server, client);
        Assert.NotEqual(Rail(server), Rail(client));
    }

    private static void EndShot(PoolGame server, PoolGame client)
    {
        var result = server.BuildShotResult();
        server.DoNotifyTStat(result, false);
        client.DoNotifyTStat(result, false);
    }

    private static int RunToStop(PoolGame game)
    {
        var ticks = 0;

        do
        {
            ticks++;
            game.Engine.HandleTimer(15);
        }
        while (game.Engine.MovingExist() && ticks < ShotReplay.MaxTicks);

        return ticks;
    }

    /// <summary>The rail from its end: each ball and where it rests.</summary>
    private static string Rail(PoolGame game) => string.Join(" ", game.Engine.RailBalls.Select(ball => $"{ball.Index}@{ball.X.Raw}"));
}
