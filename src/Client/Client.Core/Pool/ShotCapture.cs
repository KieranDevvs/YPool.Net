using System;
using System.Collections.Generic;
using YPool.Common.Pool;

namespace YPool.Client.Core.Room;

/// <summary>
/// One recorded shot: the game's exact state just before the strike, the strike itself, and what came of it, both
/// in this client's own simulation and in the server's (authoritative) result.
/// </summary>
public sealed class ShotCapture
{
    internal ShotCapture(long number, DateTime timeUtc, int table, IReadOnlyDictionary<string, string> properties, int seats,
        StrikeInfo strike, PoolSnapshot before, string rulesBefore)
    {
        Number = number;
        TimeUtc = timeUtc;
        Table = table;
        Properties = properties;
        Seats = seats;
        Strike = strike;
        Before = before;
        RulesBefore = rulesBefore;
    }

    /// <summary>
    /// A shot that wasn't played at a table (one made up to test the physics, say): the table's state just before it
    /// (<paramref name="table"/>, ready for the strike) and the strike, to save and replay as a recorded shot.
    /// </summary>
    public static ShotCapture Made(long number, IReadOnlyDictionary<string, string> properties, int seats, PoolGame table, StrikeInfo strike) =>
        new(number, DateTime.UtcNow, 0, properties, seats, strike, PoolSnapshot.Capture(table), ShotReplay.RulesSummary(table));

    /// <summary>Sequence number: 1 for the first shot recorded in this session.</summary>
    public long Number { get; }

    public DateTime TimeUtc { get; }

    public int Table { get; }

    /// <summary>The table's properties (game type, rated, timer...), needed to rebuild the game.</summary>
    public IReadOnlyDictionary<string, string> Properties { get; }

    public int Seats { get; }

    /// <summary>"8-ball", "9-ball", "training" or "9-ball training".</summary>
    public string GameType => DescribeGame(Properties);

    public StrikeInfo Strike { get; }

    /// <summary>The complete state just before the strike (positions, spins, hidden caches, rules, called pocket).</summary>
    public PoolSnapshot Before { get; }

    /// <summary>The rules' state before the strike (see <see cref="ShotReplay.RulesSummary"/>).</summary>
    public string RulesBefore { get; }

    /// <summary>Who shot (null when unknown).</summary>
    public string? Shooter { get; internal set; }

    /// <summary>This client took the shot.</summary>
    public bool Mine { get; internal set; }

    /// <summary>For our own shots: the shot as aimed, before the client's break adjustments (power is the cue pull).</summary>
    public ShotRequest? Requested { get; internal set; }

    /// <summary>Smooth motion (drawing between engine steps) was on in this client.</summary>
    public bool SmoothMotion { get; internal set; }

    /// <summary>Engine steps this client's simulation ran until the balls stopped or the server's result arrived.</summary>
    public int? LocalTicks { get; internal set; }

    /// <summary>The outcome of this client's own simulation (null: not stopped yet).</summary>
    public ShotOutcome? Local { get; internal set; }

    /// <summary>The complete state when this client's balls stopped.</summary>
    public PoolSnapshot? After { get; internal set; }

    /// <summary>The server's result, which replaces the local positions when they differ (null: not received).</summary>
    public ShotOutcome? Server { get; internal set; }

    /// <summary>The rules' state once the server's result was applied.</summary>
    public string? RulesAfter { get; internal set; }

    /// <summary>The game state was reloaded (or another shot started) before this client's balls stopped.</summary>
    public bool Interrupted { get; internal set; }

    /// <summary>
    /// The server's result arrived (and was applied) before this client's balls stopped, cutting its own simulation
    /// short after <see cref="LocalTicks"/> steps (usual for watchers): <see cref="Local"/> is then null.
    /// <see cref="Replay"/> always plays the shot to the end.
    /// </summary>
    public bool ServerBeforeLocalStop { get; internal set; }

    /// <summary>
    /// Balls that moved on this client's table between the server's result for the previous shot at this table and
    /// this strike, other than by ball in hand: <c>"ball 3 moved 40.8 px, from (424.114,134.508) to (383.303,138.447)"</c>.
    /// The server's result should be where every ball stays, so anything here means the tables and the server no longer
    /// all agree. The known cause: a result that leaves balls overlapping, which each engine (the server's included)
    /// then separates at a different moment ("shift from intersect"), or not at all.
    /// </summary>
    public IReadOnlyList<string> MovedSinceLastResult { get; internal set; } = [];

    /// <summary>Where the server's result differs from this client's (empty: they agree, or not both known).</summary>
    public IReadOnlyList<string> ServerDifferences => Local is not null && Server is not null ? Local.Differences(Server) : [];

    /// <summary>Approximate memory held by this capture, in bytes.</summary>
    public int SizeBytes => 400 + Before.SizeBytes + (After?.SizeBytes ?? 0)
        + ((Local?.Balls.Length ?? 0) + (Server?.Balls.Length ?? 0)) * 24 + Properties.Count * 64;

    /// <summary>Plays the shot again from <see cref="Before"/> (see <see cref="ShotReplay"/>).</summary>
    public ShotReplay Replay(bool recordFrames = true) => ShotReplay.Run(Properties, Seats, Before, Strike, recordFrames);

    /// <summary>A fresh game in the state before the shot.</summary>
    public PoolGame RestoreBefore(IPoolHandler? handler = null) => ShotReplay.Restore(Properties, Seats, Before, handler);

    public static string DescribeGame(IReadOnlyDictionary<string, string> properties)
    {
        var nine = PoolGame.IsNineBallGame(properties);
        var training = PoolGame.IsTraining(properties);

        return (nine, training) switch
        {
            (true, true) => "9-ball training",
            (false, true) => "training",
            (true, false) => "9-ball",
            _ => "8-ball",
        };
    }
}
