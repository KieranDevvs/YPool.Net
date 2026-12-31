namespace YPool.Common.Pool.Kernel;

/// <summary>
/// All that the rules go by, and all that they change. Seats are 0 and 1. A set of balls is a bit for each, by index.
/// </summary>
/// <param name="Kind">Which rules the game goes by.</param>
/// <param name="Training">One player practises alone.</param>
/// <param name="Phase">Where the game stands.</param>
/// <param name="Turn">The seat whose shot it is.</param>
/// <param name="Group0">Seat 0's group; seat 1 has the other one, so they can't be the same.</param>
/// <param name="BallInHand">The shooter may place the cue ball.</param>
/// <param name="CalledPocket">The pocket the 8 must go in for the shot to win, or -1 when the 8 isn't the ball to hit.</param>
/// <param name="Fouls0">Seat 0's fouls in a row (9-ball).</param>
/// <param name="Fouls1">The same for seat 1.</param>
/// <param name="OnTable">The balls not in a pocket.</param>
/// <param name="Break">The shot being played is a break: every other ball was where it was racked.</param>
/// <param name="FoulBeforeChoice">The shot that potted both kinds was a foul: the turn passes once a group is chosen.</param>
/// <param name="Winner">Who won, or -1.</param>
public readonly record struct RulesState(
    GameKind Kind,
    bool Training,
    RulesPhase Phase,
    int Turn,
    BallGroup Group0,
    bool BallInHand,
    int CalledPocket,
    int Fouls0,
    int Fouls1,
    uint OnTable,
    bool Break,
    bool FoulBeforeChoice,
    int Winner);
