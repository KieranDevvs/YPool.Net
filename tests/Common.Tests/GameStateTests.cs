using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Xunit;
using YPool.Common.Numerics;
using YPool.Common.Pool;
using YPool.Common.Protocol.Wire;
using static YPool.Common.Tests.TestData;

namespace YPool.Common.Tests;

/// <summary>
/// Byte-for-byte checks of the serialised game state (<c>Pool.write</c>, sent to joining clients) and the
/// shot result (<c>PoolData.write</c>) against values recorded from the original, plus read/write round trips.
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

    [Theory]
    [MemberData(nameof(Games))]
    public void StateRoundTripsThroughReadAndWrite(string game)
    {
        var original = Convert.FromHexString(Record(game, "after"));
        var props = new Dictionary<string, string>();

        if (game is "9ball" or "9training")
        {
            props["nineBallGame"] = "1";
        }

        if (game is "training" or "9training")
        {
            props["training"] = "1";
        }

        var pool = new PoolGame(new PoolContext(new Lcg48Random(1).NextDouble));
        pool.Initialize(props, new NullPoolHandler(), 2);
        pool.Read(new JavaDataReader(original));
        Assert.Equal(Convert.ToHexStringLower(original), Bytes(pool.Write));
    }

    [Fact]
    public void ShotResultRoundTrips()
    {
        var original = Convert.FromHexString(Record("8ball", "result"));
        var result = new ShotResult();
        result.Read(new JavaDataReader(original));
        Assert.Equal(Convert.ToHexStringLower(original), Bytes(result.Write));
        Assert.False(result.Cleared);
    }
}
