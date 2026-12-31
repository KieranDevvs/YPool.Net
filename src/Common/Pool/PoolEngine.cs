using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using YPool.Common.Numerics;
using YPool.Common.Pool.Kernel;

namespace YPool.Common.Pool;

/// <summary>
/// The balls of one table, for whoever runs or shows it. All that happens to them is the proved code's doing
/// (<see cref="TablePlay"/>, <see cref="Rail"/>; docs/physics-verification-plan.md). This keeps the
/// table from one tick to the next, copies it to the <see cref="PoolBall"/>s that the rules and the screens read, and tells
/// the game what happened.
/// </summary>
public sealed class PoolEngine(IPoolEngineHandler handler)
{
    private static readonly Fixed RailY = Fixed.FromInt(317);

    /// <summary>The turn of a ball that rolls along the rail, as it is drawn: half a radian a tick, the other way.</summary>
    private const int RailSpin = -32768;

    private readonly Lock _sync = new();
    private TableBalls _table;
    private RailState _rail;

    /// <summary>
    /// The same before the last tick, if a tick is how the balls came to be where they are. Whatever else changes them
    /// (<see cref="PutThere"/>) is done at once.
    /// </summary>
    private Balls _ballsBefore;
    private RailState _railBefore;

    private ContactLog _log;
    private int _logged;

    /// <summary>The balls on the table still move.</summary>
    private bool _rolling;

    public PoolBall[] Balls { get; private set; } = [];

    /// <summary>Off, a tick does nothing.</summary>
    public bool Active { get; set; }

    /// <summary>A shot is being played: struck, and its stop not told yet, for which the potted balls must lie on the rail too.</summary>
    public bool Moving { get; private set; }

    /// <summary>The balls on the table still move. (Potted ones may roll along the rail for longer: <see cref="Moving"/>.)</summary>
    public bool IsRolling => _rolling;

    /// <summary>The balls as the proved code has them.</summary>
    public ref readonly TableBalls Now => ref _table;

    /// <summary>What has happened in the shot so far.</summary>
    public Report Report => _table.Stroke.Report;

    /// <summary>What happened in the last tick, in order.</summary>
    public ReadOnlySpan<Contact> LastContacts => ((ReadOnlySpan<Contact>)_log)[.._logged];

    /// <summary>The balls on the rail and those that wait for it.</summary>
    public RailState RailState => _rail;

    /// <summary>
    /// Where a ball is drawn when <paramref name="part"/> of <see cref="BallView.Whole"/> of the time to the next tick has gone by:
    /// as it was before the last tick at first, and as it is now at the end. Theorem T47 is about this.
    /// </summary>
    public DrawnBall Drawn(int ball, int part = BallView.Whole) => BallView.InTick(_ballsBefore, _railBefore, _table.Balls, _rail, ball, part);

    /// <summary>Nothing is on its way: every ball is drawn where it is now.</summary>
    private void PutThere()
    {
        _ballsBefore = _table.Balls;
        _railBefore = _rail;
    }

    /// <summary>Held while the balls change.</summary>
    internal Lock SyncRoot => _sync;

    public void Close()
    {
        Active = false;
        Moving = false;
        _rolling = false;
        Balls = [];
    }

    /// <summary>Takes the table as <paramref name="balls"/> have it, at rest.</summary>
    public void Initialize(PoolBall[] balls)
    {
        lock (_sync)
        {
            Balls = balls;
            Load();
            Active = true;
        }
    }

    /// <summary>The balls have been changed from outside: the table is as they are now, at rest.</summary>
    internal void Load()
    {
        var table = default(Balls);

        for (var index = 0; index < Table.Count; index++)
        {
            table[index] = index < Balls.Length ? StateOf(Balls[index]) : Missing();
        }

        foreach (var ball in Balls)
        {
            ball.Motion = default;
        }

        _table = new TableBalls(table, table, default, new Stroke(new Boost(false, false, Fix.One), Reports.Nothing(), 0, 0));
        _logged = 0;
        _rolling = false;
        Moving = false;
        LayRail();
        PutThere();
    }

    /// <summary>
    /// Takes the table as the server has it. The balls on the rail roll on as they were here, unless others are there by now.
    /// </summary>
    /// <param name="table">The balls.</param>
    /// <param name="rail">The potted ones.</param>
    /// <param name="kind">How the balls came to be where they are.</param>
    /// <param name="isRolling">A shot is on, which goes on from here. Otherwise the balls are at rest.</param>
    public void Load(in TableBalls table, in RailState rail, BallPositionKind kind, bool isRolling)
    {
        lock (_sync)
        {
            _table = table;
            _logged = 0;
            _rolling = isRolling;
            Active = true;

            if (BallsOn(_rail) != BallsOn(rail))
            {
                _rail = rail;
            }

            foreach (var ball in Balls)
            {
                var now = table.Balls[ball.Index];
                var spot = table.Racked[ball.Index].Place;
                ball.X0 = Fixed.FromRaw(spot.X);
                ball.Y0 = Fixed.FromRaw(spot.Y);
                ball.PocketIndex = (sbyte)(Table.IsInPlay(now) ? -1 : now.Pocket);
                ball.Motion = now.Motion;
                ball.SetCoordinates(Fixed.FromRaw(now.Place.X), Fixed.FromRaw(now.Place.Y));
            }

            for (var number = 0; number < _rail.Out; number++)
            {
                Balls[_rail.Line[number].Ball].SetCoordinates(Fixed.FromInt(_rail.Line[number].X), RailY);
            }

            Moving = isRolling || !IsRailSettled();
            PutThere();

            foreach (var ball in Balls)
            {
                // One that waits for the rail isn't seen.
                if (!ball.InSlot || PlaceOnRail(_rail, ball.Index) >= 0)
                {
                    handler.HandleSetPosition(ball.Index, kind, ball.X, ball.Y, default, 0);
                }
            }
        }
    }

    /// <summary>The balls on the rail and those that wait for it, as a <see cref="BallSet"/>.</summary>
    private static uint BallsOn(in RailState rail)
    {
        uint balls = 0;

        for (var number = 0; number < rail.Out; number++)
        {
            balls |= 1u << rail.Line[number].Ball;
        }

        for (var number = 0; number < rail.Waiting; number++)
        {
            balls |= 1u << rail.Queue[number];
        }

        return balls;
    }

    /// <summary>A ball at rest where it is.</summary>
    private static Ball StateOf(PoolBall ball) => ball.InSlot
        ? WholeShot.Resting(Pockets.Centre(ball.PocketIndex)) with { Pocket = ball.PocketIndex }
        : WholeShot.Resting(new Vec(ball.X.Raw, ball.Y.Raw));

    /// <summary>A ball this game doesn't have.</summary>
    private static Ball Missing() => WholeShot.Resting(default) with { Pocket = Table.Absent };

    /// <summary>The table with every ball where it is racked.</summary>
    private Balls Racked()
    {
        var racked = _table.Balls;

        foreach (var ball in Balls)
        {
            racked[ball.Index] = WholeShot.Resting(new Vec(ball.X0.Raw, ball.Y0.Raw));
        }

        return racked;
    }

    /// <summary>The potted balls lie on the rail, one against the other, in the order their places give.</summary>
    private void LayRail()
    {
        var line = default(RailLine);
        var count = 0;

        foreach (var ball in Balls.Where(ball => ball.InSlot).OrderByDescending(ball => ball.X.Raw).ToList())
        {
            line[count] = new RailBall(ball.Index, Rail.PlaceOf(count));
            ball.SetCoordinates(Fixed.FromInt(line[count].X), RailY);
            count++;
        }

        _rail = new RailState(line, count, default, 0, 0);
    }

    /// <summary>Every ball stops, and those in <paramref name="places"/> lie where it has them.</summary>
    public void Settle(IReadOnlyList<BallPosition> places)
    {
        lock (_sync)
        {
            foreach (var (index, x, y, slot) in places)
            {
                Balls[index].PocketIndex = (sbyte)slot;
                Balls[index].SetCoordinates(x, y);
            }

            Load();

            foreach (var (index, _, _, _) in places)
            {
                handler.HandleSetPosition(index, BallPositionKind.Moved, Balls[index].X, Balls[index].Y, default, 0);
            }
        }
    }

    /// <summary>Puts a ball at (x, y), at rest.</summary>
    public void SetPosition(int index, Fixed x, Fixed y)
    {
        lock (_sync)
        {
            var ball = Balls[index];
            var wasPotted = ball.InSlot;
            ball.PocketIndex = -1;
            ball.SetCoordinates(x, y);
            ball.Motion = default;
            var balls = _table.Balls;
            Placing.Put(ref balls, index, new Vec(x.Raw, y.Raw));
            _table = _table with { Balls = balls };

            if (wasPotted)
            {
                var before = _rail;
                _rail = Rail.Take(_rail, index);
                PutThere();
                ShowRail(before);
            }

            PutThere();
            handler.HandleSetPosition(index, BallPositionKind.Moved, x, y, default, 0);
        }
    }

    // ---- a shot ----

    /// <summary>What a ball would come to if a cue with its tip at <paramref name="tip"/>, from the ball's centre, sent it off.</summary>
    public Sight Ahead(int index, Vec tip) => Aiming.Ahead(_table.Balls, index, tip);

    /// <summary>The strike would get the break's extra power.</summary>
    public bool IsBoosted(int index, int hint) => Aiming.IsBoosted(_table.Balls, Racked(), index, hint);

    /// <summary>A strike of a ball on the table that a player's controls can make, and that names the ball it leads to.</summary>
    public bool IsFair(int index, Vec tip, Vec offset, int hint) =>
        index >= 0 && index < Balls.Length && Table.IsInPlay(_table.Balls[index]) && Aiming.IsFair(_table.Balls, index, tip, offset, hint);

    /// <summary>The cue strikes ball <paramref name="index"/> on a table made up here, not dealt; <paramref name="draw"/> varies a break.</summary>
    internal void Strike(int index, Aim aim, int draw)
    {
        lock (_sync)
        {
            _table = _table with { Racked = Racked(), Deal = _table.Deal with { Power = draw } };
            Strike(index, aim);
        }
    }

    /// <summary>The cue strikes ball <paramref name="index"/>, at the table as it was dealt.</summary>
    public void Strike(int index, Aim aim)
    {
        lock (_sync)
        {
            _table = TablePlay.Struck(_table, index, aim);
            _rail = Rail.Strike(_rail);
            _logged = 0;
            _rolling = true;
            Moving = true;
            Balls[index].Motion = _table.Balls[index].Motion;
        }
    }

    /// <summary>One tick, 15 ms (<see cref="WholeShot.TickTime"/>).</summary>
    public void Tick()
    {
        PutThere();

        if (!Active || !Moving)
        {
            return;
        }

        var changed = false;
        var stopped = false;

        lock (_sync)
        {
            // Stopped meanwhile.
            if (!Moving)
            {
                return;
            }

            if (_rolling)
            {
                Roll();
                changed = true;
            }
            else
            {
                _logged = 0;
            }

            var before = _rail;
            _rail = Rail.Tick(_rail);
            changed |= ShowRail(before);

            if (!_rolling && IsRailSettled())
            {
                Moving = false;
                stopped = true;
            }
        }

        if (changed)
        {
            handler.HandleIterate();
        }

        if (stopped)
        {
            handler.HandleStop();
        }
    }

    private void Roll()
    {
        var before = _table.Balls;
        _rolling = TablePlay.Roll(ref _table, ref _log, ref _logged);
        var after = _table.Balls;
        _rail = Rail.Follow(_rail, before, after);
        Show(before, after);

        foreach (var contact in LastContacts)
        {
            handler.HandleContact(contact, contact.Kind == ContactKind.Ball
                ? Fix.Most(FastestOf(before, contact.Ball), FastestOf(before, contact.Other))
                : FastestOf(before, contact.Ball));
        }
    }

    /// <summary>A ball's speed before the tick or after it, whichever is more.</summary>
    private int FastestOf(in Balls before, int index) =>
        Fix.Most(Vectors.Length(before[index].Motion.Velocity), Vectors.Length(_table.Balls[index].Motion.Velocity));

    /// <summary>Copies what the tick did to the balls. Each is drawn turning as it went into the tick.</summary>
    private void Show(in Balls before, in Balls after)
    {
        foreach (var ball in Balls)
        {
            ref readonly var was = ref before[ball.Index];

            if (!Table.IsInPlay(was))
            {
                continue;
            }

            ref readonly var now = ref after[ball.Index];
            ball.SetCoordinates(Fixed.FromRaw(now.Place.X), Fixed.FromRaw(now.Place.Y));
            ball.PocketIndex = (sbyte)now.Pocket;
            ball.Motion = now.Motion;

            if (!Table.IsInPlay(now))
            {
                handler.HandleSetPosition(ball.Index, BallPositionKind.Pocketed, ball.X, ball.Y, default, 0);
            }
            else if (was.Place != now.Place || Friction.IsGoing(was.Motion))
            {
                handler.HandleSetPosition(ball.Index, BallPositionKind.Moved, ball.X, ball.Y, was.Motion.Roll, was.Motion.Spin);
            }
        }
    }

    /// <summary>Copies where the balls on the rail are; gives whether any moved.</summary>
    private bool ShowRail(in RailState before)
    {
        var moved = false;

        for (var number = 0; number < _rail.Out; number++)
        {
            var (index, x) = _rail.Line[number];
            var ball = Balls[index];

            if (ball.X == Fixed.FromInt(x) && ball.Y == RailY)
            {
                continue;
            }

            ball.SetCoordinates(Fixed.FromInt(x), RailY);
            moved = true;

            // One just let out is first drawn once it has rolled.
            if (PlaceOnRail(before, index) >= 0)
            {
                handler.HandleSetPosition(index, BallPositionKind.Moved, ball.X, ball.Y, default, RailSpin);
            }
        }

        return moved;
    }

    /// <summary>How far along the rail a ball is, or -1 if it isn't there.</summary>
    private static int PlaceOnRail(in RailState rail, int index)
    {
        for (var number = 0; number < rail.Out; number++)
        {
            if (rail.Line[number].Ball == index)
            {
                return rail.Line[number].X;
            }
        }

        return -1;
    }

    /// <summary>No ball waits for the rail or rolls along it.</summary>
    private bool IsRailSettled()
    {
        for (var number = 0; number < _rail.Out; number++)
        {
            if (_rail.Line[number].X != Rail.PlaceOf(number))
            {
                return false;
            }
        }

        return _rail.Waiting == 0;
    }
}
