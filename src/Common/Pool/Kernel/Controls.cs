using System.Collections.Immutable;

namespace YPool.Common.Pool.Kernel;

/// <summary>
/// The controls of the player whose shot it is: from the cue, the pull, the spin mark, the ball in hand and what a hand, a key or the
/// table does next, to how they stand then and what is sent. Only the player's own hand moves them, but for a cue that is laid
/// afresh as a shot begins or the ball to strike is placed or changed (T29 and T44 in docs/physics-verification-plan.md; the proofs
/// are in the proofs folder). The hand moves them as in the original.
/// </summary>
public static class Controls
{
    public const int NoBall = -1;

    /// <summary>The cue's length, and how far its tip is from the ball's centre when it isn't pulled back.</summary>
    public const int CueLength = 150 << 16;
    public const int TipGap = 10 << 16;

    /// <summary>The furthest the spin mark goes from the centre: 13 px, in half pixels.</summary>
    public const int Reach = 26;

    /// <summary>A finger that moves no more than this taps.</summary>
    private const int TapDistance = 8 << 16;

    /// <summary>How far a drag that starts on the cue goes before it is taken as turning it or pulling it.</summary>
    private const int DecideDistance = 6 << 16;

    /// <summary>Nearer the ball than this, a finger's way round it is too jumpy to follow.</summary>
    private const int SteadyDistance = 14 << 16;

    /// <summary>A finger that lets go of a cue pulled less than this takes the shot back.</summary>
    private const int LeastPull = 4 << 16;

    /// <summary>What an arrow key pulls or pushes the cue by.</summary>
    private const int KeyPull = 2 << 16;

    /// <summary>For a break the cue ball stays to the left of this.</summary>
    private const int BreakLine = 154 << 16;

    /// <summary>An arrow key that has been down this long, in milliseconds, turns the cue on and on.</summary>
    private const long RepeatAfter = 220;

    /// <summary>A pointer further off than this counts as being this far off.</summary>
    private const int FurthestOff = 4096;

    //@ ghost predicate Near(v: Vec) { Within(v.X, 0x1000_0000) && Within(v.Y, 0x1000_0000) }
    //@ ghost predicate NearBall(v: Vec) { Within(v.X, 0x1400_0000) && Within(v.Y, 0x1400_0000) }
    //@ ghost predicate Ready(balls: Balls) { WholeShot.Legal(balls) && forall i :: 0 <= i < Table.Count ==> WholeShot.Still(balls[i]) }
    //@ ghost function Square(v: Vec): int { v.X as int * v.X as int + v.Y as int * v.Y as int }
    //@ ghost predicate IsCue(v: Vec) { (149 * Unit) * (149 * Unit) <= Square(v) <= (151 * Unit) * (151 * Unit) }
    //@ ghost predicate IsMark(v: Vec) { Within(v.X, Reach) && Within(v.Y, Reach) && v.X as int * v.X as int + v.Y as int * v.Y as int <= Reach as int * Reach as int }
    //@ ghost predicate SoundHold(hold: Hold) { Near(hold.From) && NearBall(hold.Last) }
    //@ ghost predicate SoundAim(hold: Hold) { hold.Grip == Grip.None || ((hold.Grip == Grip.Point || hold.Grip == Grip.Turn) && SoundHold(hold) && IsCue(hold.Was)) }
    //@ ghost predicate SoundPull(hold: Hold) { hold.Grip == Grip.None || ((hold.Grip == Grip.Pull || hold.Grip == Grip.Bar) && SoundHold(hold) && 0 <= hold.Pull <= Aiming.FullPull) }
    //@ ghost predicate SoundMark(hold: Hold) { hold.Grip == Grip.None || (hold.Grip == Grip.Spin && SoundHold(hold) && IsMark(hold.Was)) }
    //@ ghost predicate SoundBall(hold: Hold) { hold.Grip == Grip.None || (hold.Grip == Grip.Carry && SoundHold(hold) && Near(hold.Was)) }
    //@ ghost predicate SoundTouch(hold: Hold) { hold.Grip == Grip.None || ((hold.Grip == Grip.OnCue || hold.Grip == Grip.Tap) && SoundHold(hold)) }
    //@ ghost predicate Fit(state: ControlState) { NoBall <= state.Ball < Table.Count && Cushions.Placed(state.Place) && IsCue(state.Cue) && IsMark(state.Mark) && NoBall <= state.Carried < Table.Count && 0 <= state.Since }
    //@ ghost predicate SoundHolds(state: ControlState) { SoundAim(state.OnAim) && SoundPull(state.OnPull) && SoundMark(state.OnMark) && SoundBall(state.OnBall) && SoundTouch(state.OnTouch) }
    //@ ghost predicate OtherHands(a: Hold, b: Hold) { a.Grip == Grip.None || b.Grip == Grip.None || a.Hand != b.Hand }
    //@ ghost predicate HandsApart(state: ControlState) { OtherHands(state.OnAim, state.OnPull) && OtherHands(state.OnAim, state.OnMark) && OtherHands(state.OnAim, state.OnBall) && OtherHands(state.OnAim, state.OnTouch) && OtherHands(state.OnPull, state.OnMark) && OtherHands(state.OnPull, state.OnBall) && OtherHands(state.OnPull, state.OnTouch) && OtherHands(state.OnMark, state.OnBall) && OtherHands(state.OnMark, state.OnTouch) && OtherHands(state.OnBall, state.OnTouch) }
    //@ ghost predicate AtRest(state: ControlState) { state.Pull == 0 && !state.Pulled && state.OnAim.Grip == Grip.None && state.OnPull.Grip == Grip.None && state.Turning == 0 }
    //@ ghost predicate Untouched(state: ControlState) { AtRest(state) && state.OnMark.Grip == Grip.None && state.OnBall.Grip == Grip.None && state.OnTouch.Grip == Grip.None }
    //@ ghost predicate CueLies(state: ControlState) { state.Stage == ControlStage.Aiming && state.Ball != NoBall && state.Carried == NoBall }
    //@ ghost predicate Sound(state: ControlState) { (state.Stage == ControlStage.Off <==> state.Shot == 0) && 0 <= state.Pull <= Aiming.FullPull && (state.Pulled || state.Pull == 0) && -1 <= state.Turning <= 1 && 0 <= state.Since && (state.OnPull.Grip != Grip.None ==> state.Pulled) }
    //@ ghost predicate Carrying(state: ControlState) { (state.Stage == ControlStage.Aiming ==> (state.OnBall.Grip != Grip.None <==> state.Carried != NoBall)) && (state.Stage == ControlStage.Placed <==> state.Stage != ControlStage.Aiming && state.Carried != NoBall) && (state.Carried != NoBall ==> AtRest(state) && state.OnMark.Grip == Grip.None && state.OnTouch.Grip == Grip.None && Within(state.CarriedAt.X, 0x3000_0000) && Within(state.CarriedAt.Y, 0x3000_0000)) }
    //@ ghost predicate Sane(state: ControlState) { Fit(state) && Sound(state) && SoundHolds(state) && HandsApart(state) && Carrying(state) && (state.Stage != ControlStage.Aiming ==> Untouched(state)) && (state.Ball == NoBall ==> AtRest(state) && state.OnTouch.Grip != Grip.OnCue) }
    private static Hold NoHold() => new(Grip.None, 0, false, new Vec(0, 0), new Vec(0, 0), new Vec(0, 0), 0, false, NoBall, NoBall);

    private static CueView NoView() => new(0, NoBall, new Vec(-CueLength, 0), 0, new Vec(0, 0));

    /// <summary>The controls before there has been a shot.</summary>
    //@ ensures Sane(result)
    public static ControlState Start() => new(
        ControlStage.Off,
        0,
        NoBall,
        new Vec(0, 0),
        new Vec(-CueLength, 0),
        0,
        false,
        new Vec(0, 0),
        NoBall,
        new Vec(0, 0),
        NoHold(),
        NoHold(),
        NoHold(),
        NoHold(),
        NoHold(),
        ImmutableHashSet<int>.Empty,
        ImmutableHashSet<int>.Empty,
        0,
        false,
        0,
        NoView());

    // ---- the table ----

    /// <summary>What the controls go by of the table, as <paramref name="viewer"/>'s screen has it <paramref name="elapsed"/> after the last news.</summary>
    /// <param name="seen">The table, as the last news had it.</param>
    /// <param name="viewer">The player at the screen.</param>
    /// <param name="elapsed">The time since that news, in milliseconds.</param>
    /// <param name="balls">The balls as they are.</param>
    /// <param name="racked">The balls as they were racked.</param>
    //@ requires TableRules.Sane(seen) && 0 <= elapsed <= TableRules.LastTime
    public static Lineup LineupOf(TableState seen, int viewer, long elapsed, in Balls balls, in Balls racked) => new(
        IsTheirs(seen, viewer, elapsed) ? seen.Turn : 0,
        seen.Settings.Training,
        PoolRules.Movable(seen.Game),
        !seen.Settings.Training && BetweenShots.IsUntouched(balls, racked, PoolRules.CueBall),
        PoolRules.CallsPocket(seen.Game),
        TargetOf(seen.Game));

    /// <summary>The shot is <paramref name="viewer"/>'s to make, and their clock still runs.</summary>
    //@ requires TableRules.Sane(seen) && 0 <= elapsed <= TableRules.LastTime
    private static bool IsTheirs(TableState seen, int viewer, long elapsed) =>
        viewer != TableRules.Nobody
        && TableRules.SeatOf(seen, viewer) >= 0
        && PoolRules.MayMove(seen.Game, TableRules.SeatOf(seen, viewer), RulesPhase.Aiming)
        && (!TableRules.HasClock(seen) || Screens.TimeShown(seen, elapsed) > 0);

    /// <summary>9-ball: the lowest ball on the table.</summary>
    private static int TargetOf(RulesState game) => game.Kind == GameKind.NineBall ? FirstOn(game.OnTable, 1) : NoBall;

    //@ requires 0 <= from <= Table.Count
    //@ ensures result == NoBall || (from <= result < Table.Count && BallSet.Has(balls, result) && forall i :: from <= i < result ==> !BallSet.Has(balls, i))
    //@ ensures result == NoBall ==> forall i :: from <= i < Table.Count ==> !BallSet.Has(balls, i)
    //@ decreases Table.Count - from
    private static int FirstOn(uint balls, int from) => from == Table.Count ? NoBall : BallSet.Has(balls, from) ? from : FirstOn(balls, from + 1);

    /// <summary>What the controls do next, and what the screen sends.</summary>
    /// <param name="state">The controls as they are.</param>
    /// <param name="lineup">What they go by of the game.</param>
    /// <param name="balls">The balls as the screen shows them. They are at rest.</param>
    /// <param name="input">What happens to them.</param>
    //@ requires Sane(state) && Ready(balls)
    //@ ensures Sane(result.0)
    public static (ControlState State, Sent Sent) Next(ControlState state, Lineup lineup, in Balls balls, Input input)
    {
        var now = Follow(state, lineup, balls);

        return input.Kind switch
        {
            InputKind.Press => Press(now, lineup, balls, input),
            InputKind.Drag => (Drag(now, lineup, input.Hand, PlaceOf(input)), Nothing()),
            InputKind.Release => Release(now, lineup, balls, input.Hand),
            InputKind.TakeAway => (TakeAway(now, input.Hand), Nothing()),
            InputKind.KeyDown => KeyDown(now, balls, input),
            InputKind.KeyUp => (KeyUp(now, (int)input.Key), Nothing()),
            InputKind.LoseKeys => (now with { Down = ImmutableHashSet<int>.Empty, Stale = ImmutableHashSet<int>.Empty, Turning = 0 }, Nothing()),
            InputKind.Tick => (Tick(now, input), Nothing()),
            InputKind.Answer => (Answered(now, lineup, balls), Nothing()),
            _ => Tell(now),
        };
    }

    /// <summary>
    /// The controls after news of the table: put away when the shot isn't theirs any more, and laid afresh when one becomes theirs,
    /// or when the ball to strike has been placed.
    /// </summary>
    //@ requires Sane(state) && Ready(balls)
    //@ ensures Sane(result)
    public static ControlState Follow(ControlState state, Lineup lineup, in Balls balls)
    {
        if (lineup.Shot == 0)
        {
            return state.Stage == ControlStage.Off ? state : PutAway(state);
        }

        if (state.Stage == ControlStage.Off || lineup.Shot != state.Shot)
        {
            return Fresh(state, lineup, balls);
        }

        var ball = BallToStrike(state.Ball, lineup, balls);

        return state.Stage == ControlStage.Struck || (ball == state.Ball && (ball == NoBall || balls[ball].Place == state.Place))
            ? state
            : Laid(state, lineup, balls, ball);
    }

    /// <summary>The shot is over, or isn't theirs any more: whatever they held goes back, and nothing comes of it.</summary>
    //@ requires Sane(state)
    //@ ensures Sane(result)
    private static ControlState PutAway(ControlState state) => LetGo(state) with { Stage = ControlStage.Off, Shot = 0, Stale = state.Down };

    /// <summary>Nothing is held, pulled or carried.</summary>
    //@ requires Fit(state)
    //@ ensures Fit(result) && Untouched(result)
    private static ControlState LetGo(ControlState state) => state with
    {
        Pull = 0,
        Pulled = false,
        Carried = NoBall,
        OnAim = NoHold(),
        OnPull = NoHold(),
        OnMark = NoHold(),
        OnBall = NoHold(),
        OnTouch = NoHold(),
        Turning = 0,
    };

    /// <summary>A shot has become theirs, or they have sat down to one: the cue is laid, and the spin mark is in the centre.</summary>
    //@ requires Sane(state) && Ready(balls) && lineup.Shot != 0
    //@ ensures Sane(result)
    private static ControlState Fresh(ControlState state, Lineup lineup, in Balls balls) =>
        Laid(state with { Shot = lineup.Shot, Mark = new Vec(0, 0), Stale = state.Down, Told = NoView() }, lineup, balls, BallToStrike(state.Ball, lineup, balls));

    /// <summary>The ball the game lays the cue on: in training the one it was on, if that is on the table, or else the cue ball.</summary>
    //@ requires NoBall <= last < Table.Count
    //@ ensures result == NoBall || (0 <= result < Table.Count && Table.IsInPlay(balls[result]))
    private static int BallToStrike(int last, Lineup lineup, in Balls balls) =>
        lineup.AnyBall && last != NoBall && Table.IsInPlay(balls[last]) ? last
        : Table.IsInPlay(balls[PoolRules.CueBall]) ? PoolRules.CueBall
        : NoBall;

    /// <summary>The cue laid on a ball by the game, with nothing pulled, held or carried.</summary>
    //@ requires Ready(balls) && state.Shot != 0 && (ball == NoBall || (0 <= ball < Table.Count && Table.IsInPlay(balls[ball])))
    //@ requires Fit(state)
    //@ ensures Sane(result) && Untouched(result) && result.Stage == ControlStage.Aiming && result.Carried == NoBall
    private static ControlState Laid(ControlState state, Lineup lineup, in Balls balls, int ball) => ball == NoBall
        ? LetGo(state) with { Stage = ControlStage.Aiming, Ball = NoBall, Cue = new Vec(-CueLength, 0) }
        : LaidAt(state, ball, balls[ball].Place, FirstCue(lineup, balls, ball));

    //@ requires Fit(state) && state.Shot != 0 && 0 <= ball < Table.Count && Cushions.Placed(place) && IsCue(cue)
    //@ ensures Sane(result) && Untouched(result) && result.Stage == ControlStage.Aiming && result.Carried == NoBall
    private static ControlState LaidAt(ControlState state, int ball, Vec place, Vec cue) => LetGo(state) with { Stage = ControlStage.Aiming, Ball = ball, Place = place, Cue = cue };

    /// <summary>
    /// How the game lays the cue: to send the ball at the one that must be hit first, or else at the middle of the table, or, from
    /// there, to the right.
    /// </summary>
    //@ requires Ready(balls) && 0 <= ball < Table.Count && Table.IsInPlay(balls[ball])
    //@ ensures IsCue(result)
    public static Vec FirstCue(Lineup lineup, in Balls balls, int ball)
    {
        var place = balls[ball].Place;
        var hasTarget = lineup.Target >= 0 && lineup.Target < Table.Count && lineup.Target != ball && Table.IsInPlay(balls[lineup.Target]);
        var way = Vectors.Less(place, hasTarget ? balls[lineup.Target].Place : new Vec(275 << 16, 148 << 16));

        return CueAlong(way.X, way.Y, new Vec(-CueLength, 0));
    }

    /// <summary>The server's answer: a ball that wasn't placed goes back, and after a strike it refused the cue is laid again.</summary>
    //@ requires Sane(state) && Ready(balls) && (state.Stage != ControlStage.Off ==> lineup.Shot != 0)
    //@ ensures Sane(result)
    private static ControlState Answered(ControlState state, Lineup lineup, in Balls balls) => state.Stage switch
    {
        ControlStage.Placed => state with { Stage = ControlStage.Aiming, Carried = NoBall },
        ControlStage.Struck => Fresh(state, lineup, balls),
        _ => state,
    };

    // ---- hands ----

    //@ ensures Near(result)
    private static Vec PlaceOf(Input input) => new(Kept(input.X) << 16, Kept(input.Y) << 16);

    //@ ensures Within(result, FurthestOff)
    private static int Kept(int pixels) => pixels < -FurthestOff ? -FurthestOff : pixels > FurthestOff ? FurthestOff : pixels;

    private static bool IsFree(Hold hold) => hold.Grip == Grip.None;

    /// <summary>A hand has hold of this.</summary>
    private static bool Has(Hold hold, int hand) => hold.Grip != Grip.None && hold.Hand == hand;

    /// <summary>No hand has hold of anything.</summary>
    private static bool AllFree(ControlState state) =>
        IsFree(state.OnAim) && IsFree(state.OnPull) && IsFree(state.OnMark) && IsFree(state.OnBall) && IsFree(state.OnTouch);

    /// <summary>This hand has hold of something already.</summary>
    private static bool IsBusy(ControlState state, int hand) =>
        Has(state.OnAim, hand) || Has(state.OnPull, hand) || Has(state.OnMark, hand) || Has(state.OnBall, hand) || Has(state.OnTouch, hand);

    /// <summary>A hand's new hold on something.</summary>
    /// <param name="grip">What the hand is going to do.</param>
    /// <param name="input">The press.</param>
    /// <param name="was">Where what it takes hold of is.</param>
    /// <param name="pull">The pull there is.</param>
    /// <param name="ball">The ball that a tap would put the cue on, or -1.</param>
    /// <param name="pocket">The pocket that a click or a tap would call, or -1.</param>
    //@ requires NearBall(was)
    //@ ensures SoundHold(result) && result == Hold(grip, input.Hand, input.With == HandKind.Finger, PlaceOf(input), Vec(0, 0), was, pull, false, ball, pocket)
    private static Hold Take(Grip grip, Input input, Vec was, int pull, int ball, int pocket) =>
        new(grip, input.Hand, input.With == HandKind.Finger, PlaceOf(input), new Vec(0, 0), was, pull, false, ball, pocket);

    /// <summary>A hand goes down. It takes hold of what it is on, if that is there to be taken and nobody has it; a click calls a pocket.</summary>
    //@ requires Sane(state) && Ready(balls)
    //@ ensures Sane(result.0)
    private static (ControlState State, Sent Sent) Press(ControlState state, Lineup lineup, in Balls balls, Input input)
    {
        if (state.Stage != ControlStage.Aiming || state.Carried != NoBall || IsBusy(state, input.Hand))
        {
            return (state, Nothing());
        }

        return input.On switch
        {
            Spot.SpinBall => (PressSpinBall(state, input), Nothing()),
            Spot.PowerBar => (PressPowerBar(state, input), Nothing()),
            _ => input.With switch
            {
                HandKind.Left => PressLeft(state, lineup, balls, input),
                HandKind.Right => (PressRight(state, balls, input), Nothing()),
                _ => (PressFinger(state, lineup, balls, input), Nothing()),
            },
        };
    }

    /// <summary>The mouse puts the mark at the pointer; a finger takes hold of it where it is, and a double tap puts it in the centre.</summary>
    //@ requires Sane(state) && state.Stage == ControlStage.Aiming && state.Carried == NoBall && !IsBusy(state, input.Hand)
    //@ ensures Sane(result)
    private static ControlState PressSpinBall(ControlState state, Input input)
    {
        if (!IsFree(state.OnMark))
        {
            return state;
        }

        if (input.With == HandKind.Finger && input.Again)
        {
            return state with { Mark = new Vec(0, 0) };
        }

        var held = state with { OnMark = Take(Grip.Spin, input, state.Mark, 0, NoBall, NoBall) };

        return input.With == HandKind.Finger ? held : held with { Mark = Reached(Doubled(PlaceOf(input))) };
    }

    /// <summary>A finger on the power bar goes on from the pull there is.</summary>
    //@ requires Sane(state) && state.Stage == ControlStage.Aiming && state.Carried == NoBall && !IsBusy(state, input.Hand)
    //@ ensures Sane(result)
    //@ by CueWithin(state.Cue)
    private static ControlState PressPowerBar(ControlState state, Input input) =>
        input.With == HandKind.Finger && state.Ball != NoBall && IsFree(state.OnPull)
            ? state with { Pulled = true, OnPull = Take(Grip.Bar, input, state.Cue, state.Pull, NoBall, NoBall) }
            : state;

    /// <summary>
    /// The left button takes hold of the cue to aim it. On a ball that may be struck it puts the cue there; one that may be moved it
    /// picks up. On a pocket it calls it.
    /// </summary>
    //@ requires Sane(state) && Ready(balls) && state.Stage == ControlStage.Aiming && state.Carried == NoBall && !IsBusy(state, input.Hand)
    //@ ensures Sane(result.0)
    //@ by CueWithin(state.Cue)
    private static (ControlState State, Sent Sent) PressLeft(ControlState state, Lineup lineup, in Balls balls, Input input)
    {
        if (input.On == Spot.Cue)
        {
            return (state.Ball == NoBall || !IsFree(state.OnAim)
                ? state
                : BackUnlessHeld(state) with { OnAim = Take(Grip.Point, input, state.Cue, 0, NoBall, input.Pocket) }, Nothing());
        }

        var next = MayPutCueOn(state, lineup, balls, input.Ball) ? Laid(state, lineup, balls, input.Ball) : state;

        if (MayPickUp(next, lineup, input.Ball))
        {
            return (PickUp(next, balls, input), Nothing());
        }

        return (next, Call(next, lineup, input.Pocket));
    }

    /// <summary>The right button starts a pull on the cue, and on a ball it points the cue at that.</summary>
    //@ requires Sane(state) && Ready(balls) && state.Stage == ControlStage.Aiming && state.Carried == NoBall && !IsBusy(state, input.Hand)
    //@ ensures Sane(result)
    //@ by CueWithin(state.Cue)
    private static ControlState PressRight(ControlState state, in Balls balls, Input input)
    {
        if (state.Ball == NoBall)
        {
            return state;
        }

        if (input.On == Spot.Cue)
        {
            return IsFree(state.OnPull) ? state with { Pulled = true, OnPull = Take(Grip.Pull, input, state.Cue, state.Pull, NoBall, NoBall) } : state;
        }

        if (!IsBall(input.Ball) || input.Ball == state.Ball || !Table.IsInPlay(balls[input.Ball]) || !IsFree(state.OnAim))
        {
            return state;
        }

        var way = Vectors.Less(state.Place, balls[input.Ball].Place);

        return BackUnlessHeld(state) with { Cue = CueAlong(way.X, way.Y, state.Cue) };
    }

    /// <summary>
    /// A finger picks up the ball the cue is on, or one in a pocket, if it may be moved. On the cue it waits to see which way it goes.
    /// Anywhere else it turns the cue.
    /// </summary>
    //@ requires Sane(state) && Ready(balls) && state.Stage == ControlStage.Aiming && state.Carried == NoBall && !IsBusy(state, input.Hand)
    //@ ensures Sane(result)
    //@ by CueWithin(state.Cue)
    private static ControlState PressFinger(ControlState state, Lineup lineup, in Balls balls, Input input)
    {
        if (MayPickUp(state, lineup, input.Ball) && (input.Ball == state.Ball || !Table.IsInPlay(balls[input.Ball])))
        {
            return PickUp(state, balls, input);
        }

        if (input.On == Spot.Cue && state.Ball != NoBall && IsFree(state.OnTouch))
        {
            return state with { OnTouch = Take(Grip.OnCue, input, state.Cue, 0, NoBall, input.Pocket) };
        }

        if (state.Ball != NoBall && IsFree(state.OnAim))
        {
            return StartTurning(state, Take(Grip.Turn, input, state.Cue, 0, input.Ball, input.Pocket));
        }

        return IsFree(state.OnTouch) ? state with { OnTouch = Take(Grip.Tap, input, state.Cue, 0, input.Ball, input.Pocket) } : state;
    }

    private static bool IsBall(int ball) => ball >= 0 && ball < Table.Count;

    /// <summary>A click or a tap on this ball puts the cue on it: it may be struck, the cue isn't on it, and no hand holds anything.</summary>
    private static bool MayPutCueOn(ControlState state, Lineup lineup, in Balls balls, int ball) =>
        IsBall(ball) && ball != state.Ball && lineup.AnyBall && Table.IsInPlay(balls[ball]) && AllFree(state);

    /// <summary>This ball may be moved, the cue isn't pulled, and no hand holds anything.</summary>
    private static bool MayPickUp(ControlState state, Lineup lineup, int ball) =>
        IsBall(ball) && BallSet.Has(lineup.Movable, ball) && !state.Pulled && AllFree(state);

    /// <summary>A ball in the hand. It is still where it is shown until the hand moves.</summary>
    //@ requires Sane(state) && Ready(balls) && state.Stage == ControlStage.Aiming && state.Carried == NoBall && IsBall(input.Ball) && !state.Pulled && AllFree(state)
    //@ ensures Sane(result)
    private static ControlState PickUp(ControlState state, in Balls balls, Input input)
    {
        var place = Table.IsInPlay(balls[input.Ball]) ? balls[input.Ball].Place : new Vec(Kept(input.BallX) << 16, Kept(input.BallY) << 16);

        return state with { Carried = input.Ball, CarriedAt = place, Turning = 0, OnBall = Take(Grip.Carry, input, place, 0, NoBall, NoBall) };
    }

    /// <summary>A hand that moves moves what it has hold of, and nothing else.</summary>
    //@ requires Sane(state) && Near(at)
    //@ ensures Sane(result)
    private static ControlState Drag(ControlState state, Lineup lineup, int hand, Vec at)
    {
        if (Has(state.OnAim, hand))
        {
            var hold = Dragged(state.OnAim, at);

            return hold.Grip == Grip.Point
                ? state with { OnAim = hold, Cue = CueAlong(at.X - state.Place.X, at.Y - state.Place.Y, state.Cue) }
                : TurnWith(state with { OnAim = hold }, Vectors.Less(at, state.Place));
        }

        if (Has(state.OnPull, hand))
        {
            var hold = Dragged(state.OnPull, at);

            return state with { OnPull = hold, Pull = hold.Grip == Grip.Bar ? BarPull(hold, at) : PullTo(hold, at, state.Cue) };
        }

        if (Has(state.OnMark, hand))
        {
            var hold = Dragged(state.OnMark, at);

            return state with { OnMark = hold, Mark = Reached(hold.Finger ? HalfWay(hold, at) : Doubled(at)) };
        }

        if (Has(state.OnBall, hand))
        {
            var hold = Dragged(state.OnBall, at);

            return state with { OnBall = hold, CarriedAt = Carry(hold, at, lineup.BehindLine) };
        }

        return Has(state.OnTouch, hand) ? DragTouch(state, at) : state;
    }

    /// <summary>The hold once the hand has moved: any move of the mouse is a drag, and more than 8 px of a finger.</summary>
    //@ requires Near(at) && Near(hold.From)
    //@ ensures result == hold.(Moved := result.Moved) && (hold.Moved ==> result.Moved)
    private static Hold Dragged(Hold hold, Vec at) =>
        hold with { Moved = hold.Moved || (hold.Finger ? Vectors.Length(Vectors.Less(at, hold.From)) > TapDistance : at != hold.From) };

    /// <summary>A finger that went down on the cue pulls it if it goes along it, and turns it if it goes across, once it has gone 6 px.</summary>
    //@ requires Sane(state) && Near(at) && state.OnTouch.Grip != Grip.None
    //@ ensures Sane(result)
    private static ControlState DragTouch(ControlState state, Vec at)
    {
        var hold = Dragged(state.OnTouch, at);
        var way = Vectors.Less(at, hold.From);

        if (hold.Grip != Grip.OnCue || Vectors.Length(way) < DecideDistance)
        {
            return state with { OnTouch = hold };
        }

        return GoesAlong(way, state.Cue) ? PullFrom(state, hold, at) : TurnFrom(state, hold, at);
    }

    /// <summary>It goes more along the cue than across it.</summary>
    //@ opaque
    //@ requires IsCue(cue) && Within(way.X, 0x2000_0000) && Within(way.Y, 0x2000_0000)
    //@ by CueWithin(cue)
    private static bool GoesAlong(Vec way, Vec cue) => Abs(Dot(way, cue)) >= Abs(Cross(way, cue));

    /// <summary>It pulls the cue from now on, or can only tap if another hand is doing that.</summary>
    //@ requires Sane(state) && Near(at) && state.OnTouch.Grip == Grip.OnCue && hold == state.OnTouch.(Moved := hold.Moved)
    //@ ensures Sane(result)
    private static ControlState PullFrom(ControlState state, Hold hold, Vec at) => IsFree(state.OnPull)
        ? state with { OnTouch = NoHold(), Pulled = true, OnPull = hold with { Grip = Grip.Pull, Pull = 0 }, Pull = PullTo(hold, at, state.Cue) }
        : state with { OnTouch = hold with { Grip = Grip.Tap } };

    /// <summary>The same for turning it.</summary>
    //@ requires Sane(state) && Near(at) && state.OnTouch.Grip == Grip.OnCue && hold == state.OnTouch.(Moved := hold.Moved)
    //@ ensures Sane(result)
    //@ by CueWithin(state.Cue)
    private static ControlState TurnFrom(ControlState state, Hold hold, Vec at) => IsFree(state.OnAim)
        ? TurnWith(StartTurning(state with { OnTouch = NoHold() }, hold with { Grip = Grip.Turn, Was = state.Cue }), Vectors.Less(at, state.Place))
        : state with { OnTouch = hold with { Grip = Grip.Tap } };

    /// <summary>
    /// A hand comes up. A cue it pulled strikes, a ball it carried is put down, and if it never moved, that was a click or a tap: it
    /// calls the pocket it was on, or puts the cue on the ball.
    /// </summary>
    //@ requires Sane(state) && Ready(balls)
    //@ ensures Sane(result.0)
    private static (ControlState State, Sent Sent) Release(ControlState state, Lineup lineup, in Balls balls, int hand)
    {
        if (Has(state.OnAim, hand))
        {
            return Tap(state with { OnAim = NoHold() }, lineup, balls, state.OnAim);
        }

        if (Has(state.OnPull, hand))
        {
            return state.OnPull.Finger && state.Pull < LeastPull ? (Back(state), Nothing()) : Strike(state, balls);
        }

        if (Has(state.OnMark, hand))
        {
            return (state with { OnMark = NoHold() }, Nothing());
        }

        if (Has(state.OnBall, hand))
        {
            return PutDown(state, lineup, balls);
        }

        return Has(state.OnTouch, hand) ? Tap(state with { OnTouch = NoHold() }, lineup, balls, state.OnTouch) : (state, Nothing());
    }

    //@ requires Sane(state) && Ready(balls) && state.Stage == ControlStage.Aiming && state.Carried == NoBall
    //@ ensures Sane(result.0)
    private static (ControlState State, Sent Sent) Tap(ControlState state, Lineup lineup, in Balls balls, Hold hold)
    {
        if (hold.Moved)
        {
            return (state, Nothing());
        }

        return MayPutCueOn(state, lineup, balls, hold.Ball) ? (Laid(state, lineup, balls, hold.Ball), Nothing()) : (state, Call(state, lineup, hold.Pocket));
    }

    /// <summary>
    /// The ball in the hand is put down: the server is asked, if it was moved and may go there. Otherwise it goes back, and the cue is
    /// as it was.
    /// </summary>
    //@ requires Sane(state) && Ready(balls) && state.OnBall.Grip != Grip.None
    //@ ensures Sane(result.0)
    private static (ControlState State, Sent Sent) PutDown(ControlState state, Lineup lineup, in Balls balls)
    {
        if (!state.OnBall.Moved || state.CarriedAt == state.OnBall.Was || !BallSet.Has(lineup.Movable, state.Carried) || !Placing.IsAllowed(balls, state.Carried, state.CarriedAt, lineup.BehindLine))
        {
            return (state with { Carried = NoBall, OnBall = NoHold() }, Nothing());
        }

        return (state with { Stage = ControlStage.Placed, OnBall = NoHold() },
            Nothing() with { Kind = SentKind.PlaceBall, Shot = state.Shot, Ball = state.Carried, At = state.CarriedAt });
    }

    /// <summary>A hand is taken away: what it held goes back to where it took hold of it, and nothing comes of it.</summary>
    //@ requires Sane(state)
    //@ ensures Sane(result)
    private static ControlState TakeAway(ControlState state, int hand)
    {
        if (Has(state.OnAim, hand))
        {
            return state with { OnAim = NoHold(), Cue = state.OnAim.Was };
        }

        if (Has(state.OnPull, hand))
        {
            return Back(state);
        }

        if (Has(state.OnMark, hand))
        {
            return state with { OnMark = NoHold(), Mark = state.OnMark.Was };
        }

        if (Has(state.OnBall, hand))
        {
            return state with { OnBall = NoHold(), Carried = NoBall };
        }

        return Has(state.OnTouch, hand) ? state with { OnTouch = NoHold() } : state;
    }

    // ---- keys ----

    /// <summary>A key goes down, or repeats. A repeat only pulls the cue on; and a key that was down before the shot does nothing.</summary>
    //@ requires Sane(state) && Ready(balls)
    //@ ensures Sane(result.0)
    private static (ControlState State, Sent Sent) KeyDown(ControlState state, in Balls balls, Input input)
    {
        var key = (int)input.Key;
        var repeats = state.Down.Contains(key);
        var next = state with { Down = state.Down.Add(key) };

        if (state.Stage != ControlStage.Aiming || state.Carried != NoBall || state.Ball == NoBall || state.Stale.Contains(key))
        {
            return (next, Nothing());
        }

        return input.Key switch
        {
            ControlKey.Left or ControlKey.Right => (repeats ? next : state.Pulled ? Back(next) : StartKey(next, input), Nothing()),
            ControlKey.Up => (PushOn(next), Nothing()),
            ControlKey.Down => (PullOn(next), Nothing()),
            ControlKey.Shoot => repeats || !state.Pulled || state.Pull == 0 ? (next, Nothing()) : Strike(next, balls),
            _ => (Back(next), Nothing()),
        };
    }

    //@ requires Sane(state) && CueLies(state)
    //@ ensures Sane(result)
    private static ControlState PullOn(ControlState state) =>
        state.Pull + Fix.One < Aiming.FullPull ? state with { Pulled = true, Pull = Fix.Least(state.Pull + KeyPull, Aiming.FullPull) } : state;

    //@ requires Sane(state) && CueLies(state)
    //@ ensures Sane(result)
    private static ControlState PushOn(ControlState state) =>
        !state.Pulled ? state : state.Pull <= KeyPull ? Back(state) : state with { Pull = state.Pull - KeyPull };

    /// <summary>The left or right arrow turns the cue a step, and then on for as long as it is down.</summary>
    //@ requires Sane(state) && CueLies(state)
    //@ ensures Sane(result)
    private static ControlState StartKey(ControlState state, Input input)
    {
        var way = input.Key == ControlKey.Left ? -1 : 1;

        return state with { Turning = way, Fast = input.Fast, Since = input.Now > 0 ? input.Now : 0, Cue = TurnedBy(state.Cue, way, Angle(input.Speed, 0, input.Fast)) };
    }

    //@ requires Sane(state)
    //@ ensures Sane(result)
    private static ControlState KeyUp(ControlState state, int key) => state with
    {
        Down = state.Down.Remove(key),
        Stale = state.Stale.Remove(key),
        Turning = (key == (int)ControlKey.Left && state.Turning < 0) || (key == (int)ControlKey.Right && state.Turning > 0) ? 0 : state.Turning,
    };

    /// <summary>An arrow key that is still down turns the cue a step further, unless it is pulled back by now.</summary>
    //@ requires Sane(state)
    //@ ensures Sane(result)
    private static ControlState Tick(ControlState state, Input input) =>
        state.Turning == 0 || state.Pulled || state.Carried != NoBall || input.Now < state.Since || input.Now - state.Since < RepeatAfter
            ? state
            : state with { Cue = TurnedBy(state.Cue, state.Turning, Angle(input.Speed, input.Now - state.Since, state.Fast)) };

    // ---- the cue ----

    /// <summary>The cue goes back to rest: nothing is pulled, by hand or by key.</summary>
    //@ requires Sane(state)
    //@ ensures Sane(result)
    private static ControlState Back(ControlState state) => state with { Pull = 0, Pulled = false, OnPull = NoHold(), Turning = 0 };

    /// <summary>As a hand takes hold of the cue to aim it, a pull that no hand is holding goes back.</summary>
    //@ requires Sane(state)
    //@ ensures Sane(result)
    private static ControlState BackUnlessHeld(ControlState state) => state.Pulled && IsFree(state.OnPull) ? Back(state) : state;

    //@ requires Sane(state) && CueLies(state) && state.OnAim.Grip == Grip.None && hold.Grip == Grip.Turn && SoundHold(hold) && hold.Was == state.Cue && !IsBusy(state, hold.Hand)
    //@ ensures Sane(result)
    private static ControlState StartTurning(ControlState state, Hold hold) =>
        BackUnlessHeld(state) with { OnAim = hold with { Last = Vectors.Less(hold.From, state.Place) } };

    /// <summary>The cue goes round the ball as the finger does, unless that is too near the ball to tell.</summary>
    /// <param name="state">The controls as they are.</param>
    /// <param name="way">From the ball to the finger.</param>
    //@ requires Sane(state) && state.OnAim.Grip == Grip.Turn && NearBall(way)
    //@ ensures Sane(result)
    private static ControlState TurnWith(ControlState state, Vec way) =>
        Vectors.Length(way) < SteadyDistance ? state : state with { Cue = Swept(state.Cue, state.OnAim.Last, way), OnAim = state.OnAim with { Last = way } };

    /// <summary>The shot: sent just as the screen shows it, if the cue is pulled back at all.</summary>
    //@ requires Sane(state) && Ready(balls) && CueLies(state)
    //@ ensures Sane(result.0)
    private static (ControlState State, Sent Sent) Strike(ControlState state, in Balls balls)
    {
        var tip = TipOf(state.Cue, state.Pull);

        if (!Aiming.IsPulled(tip))
        {
            return (Back(state), Nothing());
        }

        return (LetGo(state) with { Stage = ControlStage.Struck }, Nothing() with
        {
            Kind = SentKind.Strike,
            Shot = state.Shot,
            Ball = state.Ball,
            At = tip,
            Spin = SpinOf(state.Mark),
            Hint = Aiming.Ahead(balls, state.Ball, tip).Ball,
        });
    }

    private static Sent Nothing() => new(SentKind.Nothing, 0, 0, new Vec(0, 0), new Vec(0, 0), NoBall, NoBall, NoView());

    /// <summary>A pocket is called, if one is to be.</summary>
    private static Sent Call(ControlState state, Lineup lineup, int pocket) =>
        lineup.Calls && pocket >= 0 && pocket < Pockets.Count ? Nothing() with { Kind = SentKind.CallPocket, Shot = state.Shot, Pocket = pocket } : Nothing();

    /// <summary>The cue and the mark as they stand, if the other screens haven't been told yet.</summary>
    //@ requires Sane(state)
    //@ ensures Sane(result.0)
    private static (ControlState State, Sent Sent) Tell(ControlState state) =>
        state.Stage != ControlStage.Aiming || ViewOf(state) == state.Told
            ? (state, Nothing())
            : (state with { Told = ViewOf(state) }, Nothing() with { Kind = SentKind.Show, Shot = state.Shot, View = ViewOf(state) });

    public static CueView ViewOf(ControlState state) => new(state.Shot, state.Ball, state.Cue, state.Pull, state.Mark);

    /// <summary>The cue and the mark that the server gives a screen: laid by itself as the shot begins, by the same code as the shooter's screen.</summary>
    //@ requires Ready(balls) && NoBall <= last < Table.Count
    public static CueView FirstView(Lineup lineup, in Balls balls, int last)
    {
        var ball = BallToStrike(last, lineup, balls);

        return new CueView(lineup.Shot, ball, ball == NoBall ? new Vec(-CueLength, 0) : FirstCue(lineup, balls, ball), 0, new Vec(0, 0));
    }

    /// <summary>What the server passes on: the shooter's latest, if it is for the shot that is on. (Each screen takes it by the same rule.)</summary>
    public static CueView Heard(CueView now, CueView told) => told.Shot == now.Shot ? told : now;

    // ---- the hand's geometry ----

    /// <summary>A cue of 150 px that lies along (x, y); <paramref name="otherwise"/> if that is no way at all.</summary>
    //@ requires Within(x, 0x4000_0000) && Within(y, 0x4000_0000) && IsCue(otherwise)
    //@ ensures IsCue(result)
    private static Vec CueAlong(long x, long y, Vec otherwise)
    {
        if (x == 0 && y == 0)
        {
            return otherwise;
        }

        // The root is a whole number, so a very short way is made longer first.
        return Abs(x) < 0x8_0000 && Abs(y) < 0x8_0000 ? CueOf(x * 1024, y * 1024) : CueOf(x, y);
    }

    //@ requires Within(x, 0x4000_0000) && Within(y, 0x4000_0000) && (Size(x) >= 1024 || Size(y) >= 1024)
    //@ ensures IsCue(result)
    private static Vec CueOf(long x, long y)
    {
        //@ by ProductWithin(x, x, 0x4000_0000, 0x4000_0000)
        //@ by ProductWithin(y, y, 0x4000_0000, 0x4000_0000)
        //@ by SquareMono(1024, if Size(x) >= 1024 then Size(x) else Size(y))
        var length = Fix.WholeRoot(x * x + y * y);

        //@ by LongEnough(x, y, length)
        //@ by BroughtTo150(x, y, length)
        return new Vec((int)(x * CueLength / length), (int)(y * CueLength / length));
    }

    //@ lemma LongEnough(x: int, y: int, length: int) requires IsRoot(length, x * x + y * y) && (Size(x) >= 1024 || Size(y) >= 1024) ensures length >= 1024 { assert Size(x) * Size(x) == x * x && Size(y) * Size(y) == y * y; if length < 1024 { SquareMono(length + 1, 1024); if Size(x) >= 1024 { SquareMono(1024, Size(x)); } else { SquareMono(1024, Size(y)); } assert false; } }
    //@ lemma CueWithin(v: Vec) requires IsCue(v) ensures Within(v.X, 151 * Unit) && Within(v.Y, 151 * Unit) { SideWithin(v.X, v.Y, 151 * Unit); SideWithin(v.Y, v.X, 151 * Unit); }
    //@ requires value > -0x8000_0000_0000_0000
    //@ ensures result == Size(value)
    private static long Abs(long value) => value < 0 ? -value : value;

    //@ requires Within(vector.X, 0x4000_0000) && Within(vector.Y, 0x4000_0000) && Within(other.X, 0x4000_0000) && Within(other.Y, 0x4000_0000)
    //@ ensures Within(result, 0x2000_0000_0000_0000) && result == vector.X * other.X + vector.Y * other.Y
    //@ by ProductWithin(vector.X, other.X, 0x4000_0000, 0x4000_0000)
    //@ by ProductWithin(vector.Y, other.Y, 0x4000_0000, 0x4000_0000)
    private static long Dot(Vec vector, Vec other) => (long)vector.X * other.X + (long)vector.Y * other.Y;

    //@ requires Within(vector.X, 0x4000_0000) && Within(vector.Y, 0x4000_0000) && Within(other.X, 0x4000_0000) && Within(other.Y, 0x4000_0000)
    //@ ensures Within(result, 0x2000_0000_0000_0000) && result == vector.X * other.Y - vector.Y * other.X
    //@ by ProductWithin(vector.X, other.Y, 0x4000_0000, 0x4000_0000)
    //@ by ProductWithin(vector.Y, other.X, 0x4000_0000, 0x4000_0000)
    private static long Cross(Vec vector, Vec other) => (long)vector.X * other.Y - (long)vector.Y * other.X;

    //@ lemma BothCues(first: Vec, second: Vec) requires IsCue(first) && IsCue(second) ensures Within(first.X, 151 * Unit) && Within(first.Y, 151 * Unit) && Within(second.X, 151 * Unit) && Within(second.Y, 151 * Unit) && Within(Dot(first, second), 2 * (151 * Unit) * (151 * Unit)) && Within(Cross(first, second), 2 * (151 * Unit) * (151 * Unit)) { CueWithin(first); CueWithin(second); ProductWithin(first.X, second.X, 151 * Unit, 151 * Unit); ProductWithin(first.Y, second.Y, 151 * Unit, 151 * Unit); ProductWithin(first.X, second.Y, 151 * Unit, 151 * Unit); ProductWithin(first.Y, second.X, 151 * Unit, 151 * Unit); }
    /// <summary>The cue turned by the angle from one way to another.</summary>
    //@ requires IsCue(cue) && NearBall(from) && NearBall(to)
    //@ ensures IsCue(result)
    private static Vec Swept(Vec cue, Vec from, Vec to)
    {
        var first = CueAlong(from.X, from.Y, new Vec(CueLength, 0));
        var second = CueAlong(to.X, to.Y, new Vec(CueLength, 0));

        //@ by BothCues(first, second)
        return Turned(cue, new Vec((int)(Dot(first, second) >> 18), (int)(Cross(first, second) >> 18)));
    }

    /// <summary>The cue turned as (1, 0) turns to <paramref name="turn"/>.</summary>
    //@ requires IsCue(cue) && Within(turn.X, 0x4800_0000) && Within(turn.Y, 0x4800_0000)
    //@ ensures IsCue(result)
    //@ by CueWithin(cue)
    //@ by ProductWithin(cue.X, turn.X, 151 * Unit, 0x4800_0000)
    //@ by ProductWithin(cue.Y, turn.Y, 151 * Unit, 0x4800_0000)
    //@ by ProductWithin(cue.X, turn.Y, 151 * Unit, 0x4800_0000)
    //@ by ProductWithin(cue.Y, turn.X, 151 * Unit, 0x4800_0000)
    private static Vec Turned(Vec cue, Vec turn) =>
        CueAlong(((long)cue.X * turn.X - (long)cue.Y * turn.Y) >> 26, ((long)cue.X * turn.Y + (long)cue.Y * turn.X) >> 26, cue);

    /// <summary>
    /// The cue turned a step by an arrow key. The game adds the turned cue to the tip, 10 px from the ball, where the tip is before
    /// the turn: so the step comes out a sixteenth shorter.
    /// </summary>
    /// <param name="cue">From the cue's tip to its butt.</param>
    /// <param name="way">Which way it turns: 1 or -1.</param>
    /// <param name="angle">The step, in 2^-30 radians.</param>
    //@ requires IsCue(cue) && (way == 1 || way == -1) && 0 <= angle <= MostAngle
    //@ ensures IsCue(result)
    private static Vec TurnedBy(Vec cue, int way, long angle) => Turned(cue, new Vec((int)(Cosine(angle) + (1 << 30) / 15), (int)(way * Sine(angle))));

    /// <summary>The largest step: 140 units, 20 times over, or 0.7 radians.</summary>
    private const long MostAngle = 140L * 20 * 268435456 / 1000;

    /// <summary>How far an arrow key that has been down for <paramref name="held"/> milliseconds turns the cue in a step, in 2^-30 radians.</summary>
    //@ requires 0 <= held
    //@ ensures 0 <= result <= MostAngle
    private static long Angle(TurnSpeed speed, long held, bool fast)
    {
        var tap = Fix.Most(1, Fix.Least(speed.Tap, 40));
        var most = Fix.Most(tap, Fix.Least(speed.Most, 140));
        var units = Units(tap, most, Faster(held, Fix.Most(0, Fix.Least(speed.Delay, 3000)), Fix.Most(100, Fix.Least(speed.Ramp, 5000))));

        return (units * (fast ? 20 : 1) * 268435456 / 1000) >> 20;
    }

    /// <summary>How many units a step is, in 2^-20, for <paramref name="part"/> of the way to the most.</summary>
    //@ requires 1 <= tap <= most <= 140 && 0 <= part <= 0x10_0000
    //@ ensures 0 <= result <= 140 * 0x10_0000
    //@ by ProductWithin(most - tap, part, most - tap, 0x10_0000)
    //@ by SignOfProduct(most - tap, part)
    private static long Units(int tap, int most, long part) => tap * (1L << 20) + (most - tap) * part;

    /// <summary>How much of the way to its most a key's turning has come, in 2^-20.</summary>
    //@ requires 0 <= held && 0 <= delay <= 3000 && 100 <= ramp <= 5000
    //@ ensures 0 <= result <= 0x10_0000
    private static long Faster(long held, int delay, int ramp)
    {
        if (held <= delay)
        {
            return 0;
        }

        if (held - delay >= ramp)
        {
            return 1 << 20;
        }

        //@ by CutWithin((held - delay) * 0x10_0000, ramp, 0x10_0000)
        //@ by CutBounds((held - delay) * 0x10_0000, ramp)
        return (held - delay) * (1 << 20) / ramp;
    }

    /// <summary>The sine of an angle under 0.71, to 2^-30, all three in 2^-30.</summary>
    //@ requires 0 <= angle <= MostAngle
    //@ ensures 0 <= result <= 0x3000_0000
    //@ by ProductWithin(angle, angle, MostAngle, MostAngle)
    //@ by SignOfProduct(angle, angle)
    private static long Sine(long angle)
    {
        var square = angle * angle >> 30;

        var series = Rest(square, 6, Rest(square, 20, Rest(square, 42, 1 << 30)));

        //@ by ProductWithin(angle, series, MostAngle, 0x4000_0000)
        //@ by SignOfProduct(angle, series)
        return angle * series >> 30;
    }

    //@ requires 0 <= angle <= MostAngle
    //@ ensures 0 <= result <= 0x4000_0000
    //@ by ProductWithin(angle, angle, MostAngle, MostAngle)
    //@ by SignOfProduct(angle, angle)
    private static long Cosine(long angle)
    {
        var square = angle * angle >> 30;

        return Rest(square, 2, Rest(square, 12, Rest(square, 30, Rest(square, 56, 1 << 30))));
    }

    /// <summary>One step of the two series: 1 - square / part x rest.</summary>
    //@ requires 0 <= square <= 0x2000_0000 && 2 <= part <= 56 && 0 <= rest <= 0x4000_0000
    //@ ensures 0 <= result <= 0x4000_0000
    //@ by SeriesStep(square, part, rest)
    private static long Rest(long square, int part, long rest) => (1 << 30) - (square * rest >> 30) / part;

    /// <summary>How far a drag has pulled the cue: as far as it has gone along the cue, a finger's drag a quarter more.</summary>
    //@ requires IsCue(cue) && Near(at) && Near(hold.From)
    //@ ensures 0 <= result <= Aiming.FullPull
    //@ by CueWithin(cue)
    private static int PullTo(Hold hold, Vec at, Vec cue)
    {
        var along = Dot(Vectors.Less(at, hold.From), cue) / CueLength;

        return Clamped(hold.Finger ? along * 5 / 4 : along);
    }

    /// <summary>The power bar: 110 px of it pull the cue all the way.</summary>
    //@ requires Near(at) && Near(hold.From) && 0 <= hold.Pull <= Aiming.FullPull
    //@ ensures 0 <= result <= Aiming.FullPull
    private static int BarPull(Hold hold, Vec at) => Clamped(hold.Pull + ((long)at.Y - hold.From.Y) * 12 / 11);

    //@ ensures 0 <= result <= Aiming.FullPull
    private static int Clamped(long pull) => pull <= 0 ? 0 : pull >= Aiming.FullPull ? Aiming.FullPull : (int)pull;

    /// <summary>
    /// Where a carried ball is: as far from where it was as the hand is from where it took hold of it. For a break it stops a hair
    /// short of the line.
    /// </summary>
    //@ requires Near(at) && Near(hold.From) && Near(hold.Was)
    //@ ensures Within(result.X, 0x3000_0000) && Within(result.Y, 0x3000_0000)
    private static Vec Carry(Hold hold, Vec at, bool behindLine)
    {
        var x = hold.Was.X + (at.X - hold.From.X);
        var y = hold.Was.Y + (at.Y - hold.From.Y);

        return new Vec(behindLine ? Fix.Least(x, BreakLine - 1) : x, y);
    }

    /// <summary>The mouse puts the spin mark at the pointer. In half pixels, from the centre.</summary>
    //@ requires Near(at)
    //@ ensures NearMark(result)
    private static Vec Doubled(Vec at) => new((at.X >> 16) * 2, (at.Y >> 16) * 2);

    /// <summary>A finger moves it half as far as it goes itself.</summary>
    //@ requires Near(at) && Near(hold.From) && IsMark(hold.Was)
    //@ ensures NearMark(result)
    private static Vec HalfWay(Hold hold, Vec at) => new(hold.Was.X + (at.X >> 16) - (hold.From.X >> 16), hold.Was.Y + (at.Y >> 16) - (hold.From.Y >> 16));

    //@ ghost predicate NearMark(v: Vec) { Within(v.X, 0x4000) && Within(v.Y, 0x4000) }
    //@ lemma InReach(mark: Vec, square: int) requires NearMark(mark) && square == mark.X * mark.X + mark.Y * mark.Y && square <= 0x2000_0000 ensures square > 676 ==> IsMark(Vec(AtEdge(mark.X, square, 13), AtEdge(mark.Y, square, 13))) ensures square <= 676 ==> IsMark(mark) { if square > 676 { WithinReach(AtEdge(mark.X, square, 13), AtEdge(mark.Y, square, 13), mark.X, mark.Y, square, 676); } else { SideWithin(mark.X, mark.Y, 26); SideWithin(mark.Y, mark.X, 26); } }
    /// <summary>
    /// The mark kept within its reach: beyond that it is where the line from the centre crosses the edge, cut to whole pixels towards
    /// the centre.
    /// </summary>
    //@ requires NearMark(mark)
    //@ ensures IsMark(result)
    private static Vec Reached(Vec mark)
    {
        //@ by ProductWithin(mark.X, mark.X, 0x4000, 0x4000)
        //@ by ProductWithin(mark.Y, mark.Y, 0x4000, 0x4000)
        var square = mark.X * mark.X + mark.Y * mark.Y;

        //@ by InReach(mark, square)
        return square <= Reach * Reach ? mark : new Vec(AtEdge(mark.X, square, Reach / 2), AtEdge(mark.Y, square, Reach / 2));
    }

    /// <summary>The largest whole number of pixels, in halves, with <paramref name="part"/>'s share of the reach or less.</summary>
    //@ requires Within(part, 0x4000) && Reach * Reach < square <= 0x2000_0000 && 0 <= most <= Reach / 2
    //@ ensures Size(result) <= 2 * most && result * result * square <= Reach * Reach * part * part
    //@ decreases most
    //@ by ProductWithin(part, part, 0x4000, 0x4000)
    //@ by SquareMono(most, 13)
    //@ by ProductWithin(4 * most * most, square, 676, 0x2000_0000)
    //@ assert Reach * Reach * part * part == Reach * Reach * (part * part) && part * part >= 0
    //@ assert 4 * most * most == 4 * (most * most) && (2 * most) * (2 * most) == 4 * most * most && (-2 * most) * (-2 * most) == 4 * most * most
    private static int AtEdge(int part, long square, int most) =>
        most == 0 ? 0
        : 4L * most * most * square <= (long)Reach * Reach * part * part ? (part < 0 ? -2 * most : 2 * most)
        : AtEdge(part, square, most - 1);

    //@ lemma AtLeastOne(cue: Vec, length: int) requires IsCue(cue) && IsRoot(length, cue.X * cue.X + cue.Y * cue.Y) ensures length >= 1 { if length < 1 { SquareMono(length + 1, 149 * Unit); } }
    /// <summary>Where the cue's tip is, from the ball's centre: what the screen shows, and what a strike sends.</summary>
    //@ requires IsCue(cue) && 0 <= pull <= Aiming.FullPull
    //@ ensures Within(result.X, TipGap + pull) && Within(result.Y, TipGap + pull)
    //@ by CueWithin(cue)
    //@ by AtLeastOne(cue, Fix.WholeRoot(Dot(cue, cue)))
    public static Vec TipOf(Vec cue, int pull) => OutAlong(cue, TipGap + pull, Fix.WholeRoot(Dot(cue, cue)));

    //@ requires 1 <= length && IsRoot(length, cue.X * cue.X + cue.Y * cue.Y) && 0 <= far <= 130 * Unit
    //@ ensures Within(result.X, far) && Within(result.Y, far)
    private static Vec OutAlong(Vec cue, int far, long length) => new(SideOf(cue.X, cue.Y, far, length), SideOf(cue.Y, cue.X, far, length));

    //@ requires 1 <= length && IsRoot(length, side * side + other * other) && 0 <= far <= 130 * Unit
    //@ ensures Within(result, far)
    //@ by ProductWithin(side, far, 0x8000_0000, 130 * Unit)
    //@ by AlongIt(side, other, length, far)
    private static int SideOf(int side, int other, int far, long length) => (int)((long)side * far / length);

    //@ lemma Quarter(part: int32) requires Within(part, Reach) ensures var step := Div32(part, 4); -6 <= step <= 6 && 16 * (step * step) <= part * part { var step := Div32(part, 4); if part < 0 { assert 0 <= -4 * step <= -part; SquareMono(-4 * step, -part); assert (-4 * step) * (-4 * step) == 16 * (step * step); assert (-part) * (-part) == part * part; } else { assert 0 <= 4 * step <= part; SquareMono(4 * step, part); assert (4 * step) * (4 * step) == 16 * (step * step); } }
    //@ lemma WholeStep(step: int32) requires -6 <= step <= 6 ensures Mul32(step, 65536) == step * 65536 && step * 65536 / 65536 == step && Mul32(step, step) == step * step && 0 <= step * step <= 36 {}
    /// <summary>The spin the mark gives: halved, and cut to whole pixels towards the centre.</summary>
    //@ requires IsMark(mark)
    //@ ensures Aiming.IsSpin(result)
    //@ by Quarter(mark.X)
    //@ by Quarter(mark.Y)
    //@ by WholeStep(Div32(mark.X, 4))
    //@ by WholeStep(Div32(mark.Y, 4))
    public static Vec SpinOf(Vec mark) => new((mark.X / 4) << 16, (mark.Y / 4) << 16);
}
