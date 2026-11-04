using System.IO;
using System.Linq;
using Xunit;
using YPool.Client.Core.Room;
using YPool.Common.Pool;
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
            game.Engine.Active = true;

            for (var i = 0; i < idle; i++)
            {
                game.Engine.HandleTimer(15);
            }

            Strike(game, capture);

            return RunToStop(game);
        }).Distinct().ToList();

        Assert.Equal([capture.Replay(false).Ticks], stops);
    }

    [Fact]
    public void AResultArrivingBeforeTheBallReachesTheRailPutsItThere()
    {
        var (server, client) = PlayShotFour(legacy: false);

        Assert.Empty(client.Engine.PendingRailBalls);
        Assert.Empty(client.Engine.RollingRailBalls);
        Assert.Equal(Rail(server), Rail(client));
        Assert.False(client.Engine.MovingExist());

        // The next pocketed ball lines up behind it, on both.
        PlayShotFive(server, client);
        Assert.Equal(Rail(server), Rail(client));
    }

    [Fact]
    public void TheOriginalLeftItOnItsWayAndStackedTheNextBallOnIt()
    {
        var (server, client) = PlayShotFour(legacy: true);

        Assert.NotEmpty(client.Engine.PendingRailBalls.Concat(client.Engine.RollingRailBalls));
        PlayShotFive(server, client);
        Assert.NotEqual(Rail(server), Rail(client));
    }

    /// <summary>Shot 4 to the end on the server, and on a client that gets the server's result 20 ticks before its own end.</summary>
    private static (PoolGame Server, PoolGame Client) PlayShotFour(bool legacy)
    {
        var capture = Shot(4);
        var server = capture.RestoreBefore();
        var client = capture.RestoreBefore();
        client.Context.LegacyRailTiming = legacy;
        server.Engine.Active = true;
        client.Engine.Active = true;
        Strike(server, capture);
        Strike(client, capture);
        var ticks = RunToStop(server);
        server.DoNotifyTStat(server.BuildShotResult(), false);

        for (var tick = 0; tick < ticks - 20; tick++)
        {
            client.Engine.HandleTimer(15);
        }

        Assert.True(client.Engine.PendingRailBalls.Count + client.Engine.RollingRailBalls.Count > 0, "the client's ball has already reached the rail");
        client.DoNotifyTStat(server.BuildShotResult(), false);

        return (server, client);
    }

    /// <summary>Shot 5 on both, the client applying the server's result once it has stopped too.</summary>
    private static void PlayShotFive(PoolGame server, PoolGame client)
    {
        var capture = Shot(5);
        Strike(server, capture);
        Strike(client, capture);
        RunToStop(server);
        RunToStop(client);
        var result = server.BuildShotResult();
        server.DoNotifyTStat(result, false);
        client.DoNotifyTStat(result, false);
    }

    private static void Strike(PoolGame game, ShotCapture capture)
    {
        var strike = capture.Strike;
        Assert.True(game.DoStrike(strike.Turn, strike.Index, strike.CueTip.NewCopy(), strike.EnglishOffset.NewCopy(),
            strike.FirstContact.NewCopy(), strike.HintBall));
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
    private static string Rail(PoolGame game) =>
        $"{string.Join(" ", game.Engine.RailBalls.Select(ball => $"{ball.Index}@{ball.X.Raw}"))} | "
        + $"{string.Join(" ", game.Balls.Where(ball => ball.InSlot).OrderBy(ball => ball.Index).Select(ball => $"{ball.Index}@{ball.X.Raw}"))}";
}
