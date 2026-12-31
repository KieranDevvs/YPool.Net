namespace YPool.Common.Pool.Kernel;

/// <summary>
/// The rules of 8-ball, 9-ball and training: what each move and each shot makes of a game. Pure functions, proved equal to
/// the rules as written in docs/physics-verification-plan.md (T18 to T28 and T38; the proofs are in the proofs folder).
/// A move that isn't allowed gives back the game as it was.
/// </summary>
public static class PoolRules
{
    public const int CueBall = 0;

    /// <summary>The index of the 8.</summary>
    public const int EightBall = 6;

    public const int NineBall = 9;

    /// <summary>The pocket an 8 is called in until the shooter calls another: the top middle one.</summary>
    public const int UsualPocket = 1;

    public const int PocketCount = 6;

    /// <summary>A player's foul in a row that loses at 9-ball.</summary>
    public const int LosingFoul = 3;

    public const uint CueBallSet = 1u << CueBall;
    public const uint EightBallSet = 1u << EightBall;
    public const uint NineBallSet = 1u << NineBall;
    public const uint SolidsSet = (1u << 1) | (1u << 3) | (1u << 5) | (1u << 7) | (1u << 8) | (1u << 11) | (1u << 13);
    public const uint StripesSet = (1u << 2) | (1u << 4) | (1u << 9) | (1u << 10) | (1u << 12) | (1u << 14) | (1u << 15);
    public const uint ColouredSet = SolidsSet | StripesSet;
    public const uint EightBallRack = 0xFFFFu;
    public const uint NineBallRack = 0x3FFu;

    public static uint BallsOf(BallGroup group) => group switch
    {
        BallGroup.Solids => SolidsSet,
        BallGroup.Stripes => StripesSet,
        _ => BallSet.None,
    };

    public static BallGroup OtherGroup(BallGroup group) => group switch
    {
        BallGroup.Solids => BallGroup.Stripes,
        BallGroup.Stripes => BallGroup.Solids,
        _ => BallGroup.None,
    };

    public static BallGroup GroupOf(RulesState state, int seat) => seat == 0 ? state.Group0 : OtherGroup(state.Group0);

    public static int OtherSeat(int seat) => seat == 0 ? 1 : 0;

    /// <summary>The balls the shooter may hit first.</summary>
    public static uint RightBalls(RulesState state)
    {
        if (state.Kind == GameKind.NineBall)
        {
            return BallSet.Lowest(BallSet.Without(state.OnTable, CueBallSet));
        }

        var group = GroupOf(state, state.Turn);
        var own = BallSet.Both(state.OnTable, BallsOf(group));

        if (!BallSet.IsEmpty(own))
        {
            return own;
        }

        var coloured = BallSet.Both(state.OnTable, ColouredSet);

        return group == BallGroup.None && !BallSet.IsEmpty(coloured) ? coloured : BallSet.Both(state.OnTable, EightBallSet);
    }

    /// <summary>The 8 is the ball to hit, so a pocket is called for it.</summary>
    public static bool CallsPocket(RulesState state) =>
        !state.Training && state.Kind == GameKind.EightBall && BallSet.Same(RightBalls(state), EightBallSet);

    //@ requires -1 <= shot.FirstHit < 32
    public static bool IsFoul(RulesState state, Shot shot) =>
        shot.FirstHit < 0
        || !BallSet.Has(RightBalls(state), shot.FirstHit)
        || BallSet.Has(shot.Potted, CueBall)
        || (state.Kind == GameKind.NineBall && !shot.Cushion && BallSet.IsEmpty(shot.Potted));

    /// <summary>A game as it starts: racked, waiting for both tables to be ready.</summary>
    public static RulesState Start(GameKind kind, bool training, int firstTurn) => new(
        kind,
        training,
        training ? RulesPhase.Aiming : RulesPhase.Confirming,
        training ? 0 : firstTurn,
        BallGroup.None,
        true,
        -1,
        0,
        0,
        kind == GameKind.NineBall ? NineBallRack : EightBallRack,
        false,
        false,
        -1);

    /// <summary>Both tables are ready: the first shot can be played.</summary>
    public static RulesState Confirm(RulesState state) =>
        state.Phase == RulesPhase.Confirming ? state with { Phase = RulesPhase.Aiming } : state;

    /// <summary>Whether <paramref name="seat"/> may move now, in <paramref name="phase"/>.</summary>
    public static bool MayMove(RulesState state, int seat, RulesPhase phase) => state.Phase == phase && state.Turn == seat;

    /// <summary>Whether <paramref name="seat"/> may strike <paramref name="ball"/> now.</summary>
    //@ requires 0 <= ball < 32
    public static bool MayStrike(RulesState state, int seat, int ball) =>
        MayMove(state, seat, RulesPhase.Aiming) && (state.Training ? BallSet.Has(state.OnTable, ball) : ball == CueBall);

    /// <summary>Whether <paramref name="seat"/> may move <paramref name="ball"/> to another spot now.</summary>
    //@ requires 0 <= ball < 32
    public static bool MayPlace(RulesState state, int seat, int ball) =>
        MayMove(state, seat, RulesPhase.Aiming)
        && (state.Training ? BallSet.Has(state.Kind == GameKind.NineBall ? NineBallRack : EightBallRack, ball) : state.BallInHand && ball == CueBall);

    /// <summary>The balls the shooter may move before they strike.</summary>
    public static uint Movable(RulesState state) =>
        state.Training ? (state.Kind == GameKind.NineBall ? NineBallRack : EightBallRack) : state.BallInHand ? CueBallSet : BallSet.None;

    /// <summary>Whether <paramref name="seat"/> may call <paramref name="pocket"/> now.</summary>
    public static bool MayCall(RulesState state, int seat, int pocket) =>
        MayMove(state, seat, RulesPhase.Aiming) && CallsPocket(state) && pocket >= 0 && pocket < PocketCount;

    /// <summary>Whether <paramref name="seat"/> may choose <paramref name="group"/> now.</summary>
    public static bool MayChoose(RulesState state, int seat, BallGroup group) =>
        MayMove(state, seat, RulesPhase.ChoosingGroup) && (group == BallGroup.Solids || group == BallGroup.Stripes);

    /// <summary>The shooter strikes <paramref name="ball"/>; <paramref name="isBreak"/>: every other ball is where it was racked.</summary>
    //@ requires 0 <= ball < 32
    public static RulesState Strike(RulesState state, int seat, int ball, bool isBreak) =>
        MayStrike(state, seat, ball) ? state with { Phase = RulesPhase.Moving, BallInHand = state.Training, Break = isBreak } : state;

    /// <summary>The shooter puts <paramref name="ball"/> somewhere (where is for the table to check): a potted one comes back.</summary>
    //@ requires 0 <= ball < 32
    public static RulesState Place(RulesState state, int seat, int ball) =>
        MayPlace(state, seat, ball) ? state with { OnTable = BallSet.Either(state.OnTable, BallSet.Only(ball)) } : state;

    public static RulesState CallPocket(RulesState state, int seat, int pocket) =>
        MayCall(state, seat, pocket) ? state with { CalledPocket = pocket } : state;

    public static RulesState ChooseGroup(RulesState state, int seat, BallGroup group)
    {
        if (!MayChoose(state, seat, group))
        {
            return state;
        }

        var chosen = state with { Group0 = state.Turn == 0 ? group : OtherGroup(group) };

        return NextShot(chosen, state.FoulBeforeChoice ? OtherSeat(state.Turn) : state.Turn, state.FoulBeforeChoice);
    }

    /// <summary>The shooter's time ran out.</summary>
    public static RulesState TimeOut(RulesState state) =>
        !state.Training && (state.Phase == RulesPhase.Aiming || state.Phase == RulesPhase.ChoosingGroup)
            ? NextShot(state, OtherSeat(state.Turn), true)
            : state;

    /// <summary>The player in <paramref name="seat"/> resigns, or is forfeited.</summary>
    public static RulesState Resign(RulesState state, int seat) =>
        state.Phase == RulesPhase.Over ? state : End(state, state.Training ? -1 : OtherSeat(seat));

    /// <summary>The game is called off: nobody wins.</summary>
    public static RulesState Cancel(RulesState state) => state.Phase == RulesPhase.Over ? state : End(state, -1);

    /// <summary>Training: the balls are racked again.</summary>
    public static RulesState Rerack(RulesState state) =>
        state.Training && state.Phase != RulesPhase.Over ? Start(state.Kind, true, 0) : state;

    /// <summary>Judges the shot being played, once every ball is still.</summary>
    //@ requires -1 <= shot.FirstHit < 32
    //@ requires state.Phase == RulesPhase.Moving ==> 0 <= state.Fouls0 < LosingFoul && 0 <= state.Fouls1 < LosingFoul
    public static Judgement Judge(RulesState state, Shot shot)
    {
        if (state.Phase != RulesPhase.Moving)
        {
            return new Judgement(state, BallSet.None);
        }

        var left = state with { OnTable = BallSet.Without(state.OnTable, shot.Potted), Break = false };

        if (state.Training)
        {
            return new Judgement(left with { Phase = RulesPhase.Aiming }, BallSet.None);
        }

        return state.Kind == GameKind.NineBall ? JudgeNineBall(state, shot, left) : JudgeEightBall(state, shot, left);
    }

    //@ requires -1 <= shot.FirstHit < 32
    private static Judgement JudgeEightBall(RulesState state, Shot shot, RulesState left)
    {
        var foul = IsFoul(state, shot);

        if (BallSet.Has(shot.Potted, EightBall))
        {
            var wins = !foul && CallsPocket(state) && shot.EightPocket == state.CalledPocket;

            return new Judgement(End(left, wins ? state.Turn : OtherSeat(state.Turn)), BallSet.None);
        }

        var respot = foul && (BallSet.Has(shot.Potted, CueBall) || (state.Break && shot.RackUntouched)) ? CueBallSet : BallSet.None;
        var after = left with { OnTable = BallSet.Either(left.OnTable, respot) };
        var solids = BallSet.Meet(shot.Potted, SolidsSet);
        var stripes = BallSet.Meet(shot.Potted, StripesSet);

        if (state.Group0 != BallGroup.None)
        {
            var own = BallSet.Meet(shot.Potted, BallsOf(GroupOf(state, state.Turn)));

            return new Judgement(NextShot(after, !foul && own ? state.Turn : OtherSeat(state.Turn), foul), respot);
        }

        if (solids && stripes)
        {
            return new Judgement(after with { Phase = RulesPhase.ChoosingGroup, FoulBeforeChoice = foul }, respot);
        }

        if ((solids || stripes) && !state.Break && shot.FirstHit != EightBall)
        {
            var group = solids ? BallGroup.Solids : BallGroup.Stripes;
            after = after with { Group0 = state.Turn == 0 ? group : OtherGroup(group) };
        }

        return new Judgement(NextShot(after, !foul && (solids || stripes) ? state.Turn : OtherSeat(state.Turn), foul), respot);
    }

    //@ requires -1 <= shot.FirstHit < 32
    //@ requires 0 <= state.Fouls0 < LosingFoul && 0 <= state.Fouls1 < LosingFoul
    private static Judgement JudgeNineBall(RulesState state, Shot shot, RulesState left)
    {
        var nine = BallSet.Has(shot.Potted, NineBall);

        if (!IsFoul(state, shot))
        {
            var cleared = SetFouls(left, state.Turn, 0);

            return new Judgement(nine ? End(cleared, state.Turn) : NextShot(cleared, !BallSet.IsEmpty(shot.Potted) ? state.Turn : OtherSeat(state.Turn), false), BallSet.None);
        }

        var fouls = (state.Turn == 0 ? state.Fouls0 : state.Fouls1) + 1;
        var counted = SetFouls(left, state.Turn, fouls);

        if (fouls == LosingFoul)
        {
            return new Judgement(End(counted, OtherSeat(state.Turn)), BallSet.None);
        }

        var respot = BallSet.Either(
            nine ? NineBallSet : BallSet.None,
            BallSet.Has(shot.Potted, CueBall) || (state.Break && shot.RackUntouched) ? CueBallSet : BallSet.None);

        return new Judgement(NextShot(counted with { OnTable = BallSet.Either(counted.OnTable, respot) }, OtherSeat(state.Turn), true), respot);
    }

    private static RulesState SetFouls(RulesState state, int seat, int fouls) =>
        seat == 0 ? state with { Fouls0 = fouls } : state with { Fouls1 = fouls };

    /// <summary>The next shot is <paramref name="seat"/>'s.</summary>
    private static RulesState NextShot(RulesState state, int seat, bool ballInHand)
    {
        var next = state with { Phase = RulesPhase.Aiming, Turn = seat, BallInHand = ballInHand, FoulBeforeChoice = false };

        return next with { CalledPocket = CallsPocket(next) ? UsualPocket : -1 };
    }

    private static RulesState End(RulesState state, int winner) =>
        state with { Phase = RulesPhase.Over, Winner = winner, BallInHand = false, CalledPocket = -1, FoulBeforeChoice = false };
}
