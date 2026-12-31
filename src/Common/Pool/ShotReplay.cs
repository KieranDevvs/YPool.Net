using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using YPool.Common.Numerics;
using YPool.Common.Pool.Kernel;

namespace YPool.Common.Pool;

/// <summary>
/// Plays a shot again from the table as it was just before it, in a private game: tick by tick positions, the engine's
/// events, and anything that moved a ball further than its velocity allows.
/// </summary>
public sealed class ShotReplay
{
    /// <summary>Longest replay: 90 seconds of engine steps.</summary>
    public const int MaxTicks = 6000;

    private readonly List<int[]> _frames = [];
    private readonly List<ReplayEvent> _events = [];

    private ShotReplay(ShotTable before)
    {
        Game = new ShownGame(before, new NullEngineHandler());
    }

    /// <summary>The replay's game (as the balls came to rest once <see cref="Run"/> returns).</summary>
    public ShownGame Game { get; }

    /// <summary>The strike is one the controls can make.</summary>
    public bool Accepted { get; private set; }

    /// <summary>Engine steps until the balls on the table stopped (or <see cref="MaxTicks"/>).</summary>
    public int Ticks { get; private set; }

    /// <summary>Engine steps until the potted ones lay still too.</summary>
    public int Steps { get; private set; }

    public bool Stopped { get; private set; }

    /// <summary>Per step (index 0 = before the strike): x, y and pocket of every ball, three ints per ball.</summary>
    public IReadOnlyList<int[]> Frames => _frames;

    public IReadOnlyList<ReplayEvent> Events => _events;

    public IEnumerable<ReplayEvent> Suspicious => _events.Where(replayEvent => replayEvent.IsSuspicious);

    /// <summary>How the shot ended.</summary>
    public ShotOutcome? Outcome { get; private set; }

    /// <summary>The balls that the rules then put back on their spots, as a <see cref="BallSet"/>.</summary>
    public uint PutBack { get; private set; }

    /// <summary>The game by its own rules once the shot has been judged, if it came to an end.</summary>
    public RulesState? RulesAfter { get; private set; }

    /// <summary>Plays <paramref name="strike"/> from <paramref name="before"/>.</summary>
    public static ShotReplay Run(ShotTable before, StrikeInfo strike, bool recordFrames = true)
    {
        var replay = new ShotReplay(before);
        replay.Play(before, strike, recordFrames);

        return replay;
    }

    private void Play(ShotTable before, StrikeInfo strike, bool recordFrames)
    {
        var engine = Game.Engine;
        var previous = Frame(Game);

        if (recordFrames)
        {
            _frames.Add(previous);
        }

        Accepted = engine.IsFair(strike.Index, strike.Tip, strike.Offset, strike.Hint);

        if (!Accepted)
        {
            return;
        }

        engine.Strike(strike.Index, new Aim(strike.Tip, strike.Offset, strike.Hint, default));
        var speedBefore = Speeds(Game);

        while (Steps < MaxTicks && engine.Moving)
        {
            Steps++;
            engine.Tick();
            AddEvents();
            var frame = Frame(Game);
            var speedAfter = Speeds(Game);
            FindJumps(previous, frame, speedBefore, speedAfter);

            if (recordFrames)
            {
                _frames.Add(frame);
            }

            previous = frame;
            speedBefore = speedAfter;

            if (!Stopped)
            {
                Ticks = Steps;
                Stopped = !engine.IsRolling;
            }
        }

        Outcome = ShotOutcome.Of(Game);

        if (Stopped)
        {
            var judged = before.Judge(strike, engine.Now);
            RulesAfter = judged.State;
            PutBack = judged.Respot;
        }
    }

    /// <summary>
    /// A ball on the table that moved further in one step than any ball's speed could carry it. Velocities are per
    /// step, and in a collision between equal balls none comes out faster than the fastest going in, so a ball can't
    /// travel further in a step than the fastest ball on the table was moving at its start (or itself at its end).
    /// The margin covers the opening-break boost and rounding.
    /// </summary>
    private void FindJumps(int[] before, int[] after, long[] speedBefore, long[] speedAfter)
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

            if (moved > allowed && moved > 2.0)
            {
                _events.Add(new ReplayEvent(Steps, i, "jump", Fixed.FromRaw(before[3 * i]), Fixed.FromRaw(before[3 * i + 1]), moved));
            }
        }
    }

    /// <summary>What happened in the last tick.</summary>
    private void AddEvents()
    {
        foreach (var contact in Game.Engine.LastContacts)
        {
            var ball = Game.Balls[contact.Ball];
            var what = contact.Kind switch
            {
                ContactKind.Ball => $"collision with ball {contact.Other.ToString(CultureInfo.InvariantCulture)}",
                ContactKind.Cushion => "cushion",
                _ => "pocketed",
            };
            _events.Add(new ReplayEvent(Steps, contact.Ball, what, ball.X, ball.Y));
        }
    }

    private static int[] Frame(ShownGame game)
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

    private static long[] Speeds(ShownGame game)
    {
        var speeds = new long[game.Balls.Length];

        foreach (var ball in game.Balls)
        {
            speeds[ball.Index] = Vectors.Length(ball.Motion.Velocity);
        }

        return speeds;
    }

    private static double Pixels(long deltaX, long deltaY) =>
        Math.Sqrt((double)deltaX * deltaX + (double)deltaY * deltaY) / Fixed.One.Raw;

    /// <summary>The rules' state, one line.</summary>
    public static string Describe(RulesState rules)
    {
        var line = string.Create(CultureInfo.InvariantCulture,
            $"{rules.Phase}, seat {rules.Turn + 1}'s shot, groups {rules.Group0}/{PoolRules.OtherGroup(rules.Group0)}, ball in hand {rules.BallInHand}, pocket called {rules.CalledPocket}");

        var fouls = rules.Kind == GameKind.NineBall ? $", fouls in a row {rules.Fouls0}/{rules.Fouls1}" : "";
        var winner = rules.Winner >= 0 ? $", won by seat {rules.Winner + 1}" : "";

        return $"{line}{fouls}{winner}";
    }
}
