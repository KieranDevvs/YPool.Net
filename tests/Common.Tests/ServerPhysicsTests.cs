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

}
