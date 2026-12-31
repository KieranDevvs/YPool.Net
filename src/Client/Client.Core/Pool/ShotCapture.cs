using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using YPool.Common.Pool;
using YPool.Common.Pool.Kernel;

namespace YPool.Client.Core.Room;

/// <summary>
/// One recorded shot: the game's exact state just before the strike, the strike itself, and what came of it, both
/// in this client's own simulation and in the server's (authoritative) result.
/// </summary>
public sealed class ShotCapture
{
    /// <param name="number">Its number in this session.</param>
    /// <param name="timeUtc">When it was struck.</param>
    /// <param name="table">The number of its table.</param>
    /// <param name="before">The table just before it.</param>
    /// <param name="strike">The strike.</param>
    internal ShotCapture(long number, DateTime timeUtc, int table, ShotTable before, StrikeInfo strike)
    {
        Number = number;
        TimeUtc = timeUtc;
        Table = table;
        Before = before;
        Strike = strike;
    }

    /// <summary>
    /// A shot that wasn't played at a table (one made up to test the physics, say): the table just before it and the strike, to
    /// save and replay as a recorded shot.
    /// </summary>
    public static ShotCapture Made(long number, ShotTable before, StrikeInfo strike) => new(number, DateTime.UtcNow, 0, before, strike);

    /// <summary>Sequence number: 1 for the first shot recorded in this session.</summary>
    public long Number { get; }

    public DateTime TimeUtc { get; }

    public int Table { get; }

    /// <summary>"8-ball", "9-ball", "training" or "9-ball training".</summary>
    public string GameType => Before.GameType;

    public StrikeInfo Strike { get; }

    /// <summary>The table just before the strike.</summary>
    public ShotTable Before { get; }

    /// <summary>Who shot (null when unknown).</summary>
    public string? Shooter { get; internal set; }

    /// <summary>This client took the shot.</summary>
    public bool Mine { get; internal set; }

    /// <summary>Smooth motion (drawing between engine steps) was on in this client.</summary>
    public bool SmoothMotion { get; internal set; }

    /// <summary>Engine steps this client's simulation ran until the balls stopped or the server's result arrived.</summary>
    public int? LocalTicks { get; internal set; }

    /// <summary>The outcome of this client's own simulation (null: not stopped yet).</summary>
    public ShotOutcome? Local { get; internal set; }

    /// <summary>The balls that this client's rules then put back on their spots, as a <see cref="BallSet"/>.</summary>
    public uint PutBack { get; internal set; }

    /// <summary>Where the server then had the balls (null: not received).</summary>
    public IReadOnlyList<BallPosition>? Server { get; internal set; }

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
    /// all agree. Nothing is known to cause it now; files recorded before the physics was proved may have some.
    /// </summary>
    public IReadOnlyList<string> MovedSinceLastResult { get; internal set; } = [];

    /// <summary>Where the server's balls differ from this client's (empty: they agree, or not both known).</summary>
    public IReadOnlyList<string> ServerDifferences => Local is null ? [] : DifferencesFromServer(Local, PutBack);

    /// <summary>
    /// The balls that the server had somewhere else than <paramref name="outcome"/> did (empty: none, or the server's aren't known).
    /// </summary>
    /// <param name="outcome">How the shot ended here.</param>
    /// <param name="putBack">The balls that went back to their spots after that: they are passed over.</param>
    public IReadOnlyList<string> DifferencesFromServer(ShotOutcome outcome, uint putBack) =>
        Server is null ? [] : BallPosition.Differences(outcome.Balls, Server, putBack);

    /// <summary>Approximate memory held by this capture, in bytes.</summary>
    public int SizeBytes => 400 + Unsafe.SizeOf<TableBalls>() + Unsafe.SizeOf<RailState>() + ((Local?.Balls.Length ?? 0) + (Server?.Count ?? 0)) * Unsafe.SizeOf<BallPosition>();

    /// <summary>Plays the shot again from <see cref="Before"/> (see <see cref="ShotReplay"/>).</summary>
    public ShotReplay Replay(bool recordFrames = true) => ShotReplay.Run(Before, Strike, recordFrames);

    /// <summary>A game as it was before the shot.</summary>
    public ShownGame RestoreBefore() => new(Before, new NullEngineHandler());
}
