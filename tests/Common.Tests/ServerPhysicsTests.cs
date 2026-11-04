using System;
using System.IO;
using System.Linq;
using Xunit;
using static YPool.Common.Tests.TestData;

namespace YPool.Common.Tests;

/// <summary>
/// The physics in the server's own configuration, bit for bit: <see cref="ServerShotWorkload"/>'s shots, with every
/// tick's state (the hidden vector caches included) and the rules after every shot, pinned by digest in
/// baselines/physics/server-physics.txt. The golden traces check the physics against the original; this checks
/// that the C# physics doesn't change, over many more shots (YPOOL_RECORD_BASELINES=1 rewrites it, only when a
/// change is meant).
/// </summary>
public class ServerPhysicsTests
{
    public const int ShotsPerRun = 400;

    private static readonly string BaselinePath = PathOf("physics", "server-physics.txt");

    [Theory]
    [InlineData("8ball", 1)]
    [InlineData("8ball", 2)]
    [InlineData("8ball", 3)]
    [InlineData("9ball", 4)]
    [InlineData("9ball", 5)]
    [InlineData("training", 6)]
    [InlineData("9training", 7)]
    public void PhysicsMatchesTheRecording(string game, int seed)
    {
        var workload = new ServerShotWorkload(game, seed, digest: true);
        workload.Play(ShotsPerRun);
        var key = $"{game} {seed} ";
        var line = $"{key}{workload.Shots} {workload.Ticks} {workload.IdleTicks} {workload.Racks} {workload.Digest}";

        if (Environment.GetEnvironmentVariable("YPOOL_RECORD_BASELINES") == "1")
        {
            lock (typeof(ServerPhysicsTests))
            {
                var lines = File.Exists(BaselinePath) ? File.ReadAllLines(BaselinePath).Where(existing => !existing.StartsWith(key, StringComparison.Ordinal)).ToList() : [];
                lines.Add(line);
                File.WriteAllLines(BaselinePath, lines.OrderBy(existing => existing, StringComparer.Ordinal));
            }

            return;
        }

        Assert.Equal(File.ReadAllLines(BaselinePath).Single(existing => existing.StartsWith(key, StringComparison.Ordinal)), line);
    }

    /// <summary>
    /// No two balls on the table pass into each other: their centres stay at least 15 px apart (two radii are 20; the
    /// fixed-point steps let them touch a little inside that). Before balls already touching collided, 3 of these
    /// shots passed 5 to 15 px into each other.
    /// </summary>
    [Theory]
    [InlineData("8ball", 1)]
    [InlineData("8ball", 2)]
    [InlineData("8ball", 3)]
    [InlineData("9ball", 4)]
    [InlineData("9ball", 5)]
    [InlineData("training", 6)]
    [InlineData("9training", 7)]
    public void BallsNeverPassThroughEachOther(string game, int seed)
    {
        var workload = new ServerShotWorkload(game, seed, digest: false);
        var closest = double.MaxValue;
        workload.AfterShotTick = pool =>
        {
            var balls = pool.Engine.BallsInPlayArea;

            for (var i = 0; i < balls.Count; i++)
            {
                for (var j = i + 1; j < balls.Count; j++)
                {
                    var deltaX = (balls[i].X - balls[j].X).ToDouble();
                    var deltaY = (balls[i].Y - balls[j].Y).ToDouble();
                    closest = Math.Min(closest, Math.Sqrt(deltaX * deltaX + deltaY * deltaY));
                }
            }
        };

        workload.Play(ShotsPerRun);

        Assert.True(closest >= 15, $"two balls came {closest:F2} px apart");
    }
}
