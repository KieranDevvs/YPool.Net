using System;
using System.Globalization;
using System.Linq;
using Xunit;
using YPool.Common.Protocol.Wire;
using YPool.Original.Numerics;
using YPool.Original.Pool;
using static YPool.Common.Tests.TestData;

namespace YPool.Common.Tests.Original;

/// <summary>
/// Byte-for-byte checks of the serialised game state (<c>Pool.write</c>, sent to joining clients) and the
/// shot result (<c>PoolData.write</c>) against values recorded from the original, on the physics as ported from it.
/// </summary>
public class GameStateTests
{
    private static readonly string[] Golden = ReadLines(PathOf("java-compat", "golden.txt")).ToArray();

    public static TheoryData<string> Games() => new() { "8ball", "9ball", "training", "9training" };

    private static string Record(string game, string what) =>
        Golden.Single(line => line.StartsWith($"game {game} {what} = ", StringComparison.Ordinal)).Split(" = ", 2)[1];

    private static string Bytes(Action<JavaDataWriter> write)
    {
        var writer = new JavaDataWriter();
        write(writer);

        return Convert.ToHexStringLower(writer.WrittenSpan);
    }

    [Theory]
    [MemberData(nameof(Games))]
    public void SerialisedStateMatchesBaseline(string game)
    {
        var sim = new PoolSim();
        sim.NewGame(game);
        Assert.Equal(Record(game, "setup"), Bytes(sim.Pool.Write));

        var fields = Record(game, "input").Split(' ').Select(token => token.Split('=', 2)).ToDictionary(pair => pair[0], pair => pair[1]);

        YIPoint ReadPoint(string key)
        {
            var xy = fields[key].Split(',');
            return new YIPoint(Fixed.FromRaw(Hex32(xy[0])), Fixed.FromRaw(Hex32(xy[1])));
        }

        Assert.True(sim.Strike(int.Parse(fields["turn"], CultureInfo.InvariantCulture), int.Parse(fields["index"], CultureInfo.InvariantCulture),
            ReadPoint("cueDist"), ReadPoint("english"), ReadPoint("firstColl"), int.Parse(fields["collBall"], CultureInfo.InvariantCulture)));
        var ticks = 0;

        do
        {
            sim.Tick();
            ticks++;
        }
        while (sim.Moving() && ticks < 40000);

        Assert.Equal(Record(game, "result"), Bytes(sim.Pool.BuildShotResult().Write));
        sim.ApplyRules();
        Assert.Equal(Record(game, "after"), Bytes(sim.Pool.Write));
    }
}
