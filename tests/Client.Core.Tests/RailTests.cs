using System.IO;
using System.Linq;
using Xunit;
using YPool.Client.Core.Room;
using YPool.Common.Pool;
using YPool.Common.Pool.Kernel;
using YPool.Server.Tests;

namespace YPool.Client.Core.Tests;

/// <summary>
/// The rail (pocketed balls rolling onto it) the same on every table (docs/divergences.md row 45), from
/// baselines/shots/ypool-shots-rail-repro.json: two training shots that each pocketed a ball, where the server's
/// result arrived while the client's ball was still on its way to the rail. Afterwards the client's next pocketed
/// ball stopped on top of it, and the rail differed from the server's by a ball's width.
/// </summary>
public class RailTests
{
    private static ShotCapture Shot(int number)
    {
        var path = Path.Combine(TestData.BaselinesDirectory, "shots", "ypool-shots-rail-repro.json");

        return ShotCaptureFile.Read(File.ReadAllBytes(path)).Single(capture => capture.Number == number);
    }

    /// <summary>The server ticks a table while its players aim; a client from when it opened the table.</summary>
    [Fact]
    public void AShotEndsOnTheSameTickHoweverLongTheTableRanBefore()
    {
        var capture = Shot(5);
        var stops = Enumerable.Range(0, 41).Select(idle =>
        {
            var game = capture.RestoreBefore();

            for (var i = 0; i < idle; i++)
            {
                game.Engine.Tick();
            }

            Strike(game, capture);

            return RunToStop(game);
        }).Distinct().ToList();

        Assert.Equal([capture.Replay(false).Ticks], stops);
    }

    /// <summary>The ball goes on to the rail as it would have, and comes to rest there where the server's does.</summary>
    [Fact]
    public void AResultArrivingBeforeTheBallReachesTheRailLeavesItOnItsWay()
    {
        var (server, client) = PlayShotFour();
        RollOut(server);
        RollOut(client);

        Assert.Equal(Rail(server), Rail(client));

        // The next pocketed ball lines up behind it, on both.
        PlayShotFive(server, client);
        RollOut(server);
        RollOut(client);
        Assert.Equal(Rail(server), Rail(client));
    }

    /// <summary>Until the rail is still too.</summary>
    private static void RollOut(ShownGame game)
    {
        for (var tick = 0; tick < ShotReplay.MaxTicks && game.Engine.Moving; tick++)
        {
            game.Engine.Tick();
        }

        Assert.False(game.Engine.Moving);
    }

    /// <summary>Shot 4 to the end on the server, and on a client that gets the server's balls 20 ticks before its own end.</summary>
    private static (ShownGame Server, ShownGame Client) PlayShotFour()
    {
        var capture = Shot(4);
        var server = capture.RestoreBefore();
        var client = capture.RestoreBefore();
        Strike(server, capture);
        Strike(client, capture);
        var ticks = RunToStop(server);

        for (var tick = 0; tick < ticks - 20; tick++)
        {
            client.Engine.Tick();
        }

        Assert.NotEqual(Rail(server), Rail(client)); // the client's ball hasn't reached the rail yet
        Take(server, client);

        return (server, client);
    }

    /// <summary>Shot 5 on both, the client taking the server's balls once it has stopped too.</summary>
    private static void PlayShotFive(ShownGame server, ShownGame client)
    {
        var capture = Shot(5);
        Strike(server, capture);
        Strike(client, capture);
        RunToStop(server);
        RunToStop(client);
        Take(server, client);
    }

    private static void Take(ShownGame server, ShownGame client) =>
        client.Engine.Load(server.Engine.Now, server.Engine.RailState, BallPositionKind.Moved, false);

    private static void Strike(ShownGame game, ShotCapture capture)
    {
        var strike = capture.Strike;
        Assert.True(game.Engine.IsFair(strike.Index, strike.Tip, strike.Offset, strike.Hint));
        game.Engine.Strike(strike.Index, new Aim(strike.Tip, strike.Offset, strike.Hint, default));
    }

    private static int RunToStop(ShownGame game)
    {
        var ticks = 0;

        do
        {
            ticks++;
            game.Engine.Tick();
        }
        while (game.Engine.IsRolling && ticks < ShotReplay.MaxTicks);

        return ticks;
    }

    /// <summary>How many balls are on the rail and how many wait for it, and where each potted ball is.</summary>
    private static string Rail(ShownGame game) =>
        $"{game.Engine.RailState.Out}, {game.Engine.RailState.Waiting}: {string.Join(" ", game.Balls.Where(ball => ball.InSlot).Select(ball => $"{ball.Index}@{ball.X.Raw}"))}";
}
