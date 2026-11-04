using YPool.Common.Games;
using YPool.Common.Numerics;
using YPool.Common.Protocol.Wire;

namespace YPool.Common.Pool;

/// <summary>
/// Port of <c>common.po.PoolHandler</c>: callbacks from the game/engine to the table (client UI or server).
/// The Java getters (<c>getBounceArea</c>, <c>getLinearFriction</c>, …) were never called by the shared
/// code and are omitted. Original names are given for each callback.
/// </summary>
public interface IPoolHandler : IGameHandler
{
    /// <summary>Java <c>Ad</c>: the shooter ran out of time.</summary>
    void OnTurnTimeElapsed();

    /// <summary>Java <c>Bd</c>: groups were assigned; <paramref name="group0"/> is seat 0's group.</summary>
    void OnGroupsAssigned(BallGroup group0);

    /// <summary>Java <c>handleColl</c>: 0 hard ball hit, 1 soft ball hit, 2 cushion, 3 cue strike (sounds).</summary>
    void HandleCollision(CollisionKind kind);

    /// <summary>Java <c>handleFirtsColl</c>.</summary>
    void HandleFirstContact(PoolBall ball);

    void HandleIterate();

    /// <summary>Java <c>handleSetPos</c>: ball moved; <paramref name="kind"/> 0 reset, 1 moved, 2 pocketed, 3 stopped.</summary>
    void HandleSetPosition(int index, BallPositionKind kind, Fixed x, Fixed y, YIVector? roll, Vel? spin);

    void HandleShiftFromIntersect();

    /// <summary>All balls have stopped: the table should apply the rules for the shot.</summary>
    void HandleStopMoving();

    void HandleUpdateCue(int turn);

    void HandleUpdateEnglish(int turn);

    /// <summary>Java <c>kd</c>: <paramref name="turn"/> must choose a group.</summary>
    void OnChooseGroup(int turn);

    void LogState(string message);

    /// <summary>Java <c>nd</c>: the game is over; <paramref name="result"/> is a per-seat <see cref="ByteArrayData"/>.</summary>
    void OnGameOver(IWireSerializable result);

    /// <summary>Java <c>qd</c>: a ball was placed (ball in hand).</summary>
    void OnBallPlaced(PoolBall ball);

    /// <summary>Java <c>rd</c>: the game state was (re)loaded or set up.</summary>
    void OnStateLoaded();

    /// <summary>Java <c>Sc</c>: a new game started.</summary>
    void OnGameStarted();

    /// <summary>Java <c>selectSlot</c>: a pocket was called.</summary>
    void OnPocketSelected(int pocket);

    /// <summary>Java <c>td</c>: the training table was reset.</summary>
    void OnTableReset();

    /// <summary>Java <c>Xc</c>: display name of a seat (null if empty).</summary>
    string? GetSeatName(int seat);

    /// <summary>Java <c>xd</c>: <paramref name="turn"/> struck the ball.</summary>
    void OnStrike(int turn);

    /// <summary>Java <c>zd</c>: it is <paramref name="turn"/>'s shot; <paramref name="ballInHand"/> is the aim-state-init flag.</summary>
    void OnTurnChanged(int turn, bool ballInHand);
}
