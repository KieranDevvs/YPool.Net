using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using YPool.Original.Numerics;

namespace YPool.Original.Pool;

/// <summary>
/// Plays a captured shot again from its exact starting state, in a private game: tick by tick positions, the engine's
/// events, and anything that moved a ball further than its velocity allows.
/// </summary>
public sealed class ShotReplay
{
    /// <summary>Longest replay: 90 seconds of engine steps.</summary>
    public const int MaxTicks = 6000;

    private readonly List<int[]> _frames = [];
    private readonly List<ReplayEvent> _events = [];

    private ShotReplay(PoolGame game)
    {
        Game = game;
    }

    /// <summary>The replay's game (at the end of the shot once <see cref="Run"/> returns).</summary>
    public PoolGame Game { get; }

    public bool Accepted { get; private set; }

    /// <summary>Engine steps until the balls stopped (or <see cref="MaxTicks"/>).</summary>
    public int Ticks { get; private set; }

    public bool Stopped { get; private set; }

    /// <summary>Per tick (index 0 = before the strike): x, y and pocket of every ball, three ints per ball.</summary>
    public IReadOnlyList<int[]> Frames => _frames;

    public IReadOnlyList<ReplayEvent> Events => _events;

    public IEnumerable<ReplayEvent> Suspicious => _events.Where(replayEvent => replayEvent.IsSuspicious);

    /// <summary>The outcome as the client reports it when the balls stop.</summary>
    public ShotOutcome? Outcome { get; private set; }

    /// <summary>The complete state when the balls stopped (before the rules are applied).</summary>
    public PoolSnapshot? After { get; private set; }

    /// <summary>The rules' decision on this outcome (turn, groups, target ball, fouls).</summary>
    public string? Rules { get; private set; }

    /// <summary>A fresh game in the state of <paramref name="snapshot"/> (to show it, or to replay from it).</summary>
    public static PoolGame Restore(IReadOnlyDictionary<string, string> properties, int seats, PoolSnapshot snapshot, IPoolHandler? handler = null)
    {
        var game = new PoolGame(new PoolContext(() => 0.0));
        game.Initialize(properties, handler ?? new NullPoolHandler(), seats);
        game.Setup();
        game.Engine.LogMessages = false;
        snapshot.RestoreInto(game);

        return game;
    }

    /// <summary>Replays <paramref name="strike"/> from <paramref name="before"/>.</summary>
    public static ShotReplay Run(IReadOnlyDictionary<string, string> properties, int seats, PoolSnapshot before, StrikeInfo strike,
        bool recordFrames = true, bool applyRules = true)
    {
        var handler = new StopHandler();
        var replay = new ShotReplay(Restore(properties, seats, before, handler));
        replay.Play(handler, strike, recordFrames, applyRules);

        return replay;
    }

    private void Play(StopHandler handler, StrikeInfo strike, bool recordFrames, bool applyRules)
    {
        var game = Game;
        var tick = 0;
        game.Context.Diagnostic = (ball, what, x, y) =>
        {
            var moved = ReplayEvent.IsFixUp(what) ? Pixels(ball.X.Raw - (long)x.Raw, ball.Y.Raw - (long)y.Raw) : 0;
            _events.Add(new ReplayEvent(tick, ball.Index, what, x, y, moved));
        };
        var previous = Frame(game);

        if (recordFrames)
        {
            _frames.Add(previous);
        }

        Accepted = game.DoStrike(strike.Turn, strike.Index, strike.CueTip.NewCopy(), strike.EnglishOffset.NewCopy(),
            strike.FirstContact.NewCopy(), strike.HintBall);

        if (!Accepted)
        {
            return;
        }

        // A client plays its own strike with the engine paused and switches it back on straight after (the capture
        // happens inside, while it is off); remote strikes and the server run with it on.
        game.Engine.Active = true;
        var speedBefore = Speeds(game);

        while (tick < MaxTicks && !handler.Stopped)
        {
            tick++;
            game.Engine.HandleTimer(15);
            var frame = Frame(game);
            var speedAfter = Speeds(game);
            FindJumps(tick, previous, frame, speedBefore, speedAfter);

            if (recordFrames)
            {
                _frames.Add(frame);
            }

            previous = frame;
            speedBefore = speedAfter;
        }

        game.Context.Diagnostic = null;
        Ticks = tick;
        Stopped = handler.Stopped;
        Outcome = ShotOutcome.From(game.BuildShotResult());
        After = PoolSnapshot.Capture(game);

        if (applyRules && Stopped)
        {
            game.DoNotifyTStat(game.BuildShotResult(), false);
            Rules = RulesSummary(game);
        }
    }

    /// <summary>
    /// A ball on the table that moved further in one step than any ball's speed could carry it. Velocities are per
    /// step, and in a collision between equal balls none comes out faster than the fastest going in, so a ball can't
    /// travel further in a step than the fastest ball on the table was moving at its start (or itself at its end).
    /// The margin covers the opening-break boost and rounding; the engine's own fix-ups are reported separately.
    /// </summary>
    private void FindJumps(int tick, int[] before, int[] after, long[] speedBefore, long[] speedAfter)
    {
        var fastest = speedBefore.Max();

        for (var i = 0; i < speedBefore.Length; i++)
        {
            if (before[3 * i + 2] >= 0 || after[3 * i + 2] >= 0)
            {
                continue; // in (or dropping into) a pocket
            }

            var moved = Pixels(after[3 * i] - (long)before[3 * i], after[3 * i + 1] - (long)before[3 * i + 1]);
            var allowed = 1.5 * Math.Max(fastest, speedAfter[i]) / Fixed.One.Raw + 2.0;

            if (moved > allowed && moved > 2.0 && !HasSuspiciousEvent(tick, i))
            {
                _events.Add(new ReplayEvent(tick, i, "jump", Fixed.FromRaw(before[3 * i]), Fixed.FromRaw(before[3 * i + 1]), moved));
            }
        }
    }

    // A loop rather than LINQ: a lambda capturing tick and the loop variable allocated a closure on every tick.
    private bool HasSuspiciousEvent(int tick, int ball)
    {
        foreach (var replayEvent in _events)
        {
            if (replayEvent.Tick == tick && replayEvent.Ball == ball && replayEvent.IsSuspicious)
            {
                return true;
            }
        }

        return false;
    }

    private static int[] Frame(PoolGame game)
    {
        var frame = new int[game.Balls.Length * 3];

        foreach (var ball in game.Balls)
        {
            frame[3 * ball.Index] = ball.X.Raw;
            frame[3 * ball.Index + 1] = ball.Y.Raw;
            frame[3 * ball.Index + 2] = ball.PocketIndex;
        }

        return frame;
    }

    /// <summary>Speeds from the raw velocity components (a vector's own Abs() would touch its cache).</summary>
    private static long[] Speeds(PoolGame game)
    {
        var speeds = new long[game.Balls.Length];

        foreach (var ball in game.Balls)
        {
            var velocity = ball.Velocity;
            speeds[ball.Index] = (long)Math.Sqrt((double)velocity.X.Raw * velocity.X.Raw + (double)velocity.Y.Raw * velocity.Y.Raw);
        }

        return speeds;
    }

    private static double Pixels(long deltaX, long deltaY) =>
        Math.Sqrt((double)deltaX * deltaX + (double)deltaY * deltaY) / Fixed.One.Raw;

    /// <summary>The rules' state, one line.</summary>
    public static string RulesSummary(PoolGame game)
    {
        var builder = new StringBuilder();
        builder.Append(CultureInfo.InvariantCulture,
            $"running={game.Running} turn={game.Turn} turnNum={game.TurnNumber} turnChanged={game.Rules.IsTurnChanged} groups={(int)game.Group0}/{(int)game.Group1} ");
        builder.Append(CultureInfo.InvariantCulture, $"targetBall={game.Rules.GetTargetBall()} calledPocket={game.SelectedSlotIndex}");

        if (game.Rules is NineBallSetup nine)
        {
            builder.Append(CultureInfo.InvariantCulture, $" fouls={nine.Fouls0}/{nine.Fouls1}");
        }

        return builder.ToString();
    }

    private sealed class StopHandler : NullPoolHandler
    {
        public bool Stopped { get; private set; }

        public override void HandleStopMoving() => Stopped = true;
    }
}
