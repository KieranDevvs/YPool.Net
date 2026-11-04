using YPool.Common.Games;
using YPool.Common.Numerics;
using YPool.Common.Protocol.Wire;

namespace YPool.Common.Pool;

/// <summary>
/// Callbacks from the game/engine to the table (client UI or server).
/// The original's table-parameter getters (bounce area, linear friction, …) were never called by the shared
/// code and are omitted.
/// </summary>
public interface IPoolHandler : IGameHandler
{
    /// <summary>The shooter ran out of time.</summary>
    void OnTurnTimeElapsed();

    /// <summary>Groups were assigned; <paramref name="group0"/> is seat 0's group.</summary>
    void OnGroupsAssigned(BallGroup group0);

    /// <summary>0 hard ball hit, 1 soft ball hit, 2 cushion, 3 cue strike (sounds).</summary>
    void HandleCollision(CollisionKind kind);

    void HandleFirstContact(PoolBall ball);

    void HandleIterate();

    /// <summary>Ball moved; <paramref name="kind"/> 0 reset, 1 moved, 2 pocketed, 3 stopped.</summary>
    void HandleSetPosition(int index, BallPositionKind kind, Fixed x, Fixed y, YIVector? roll, Vel? spin);

    void HandleShiftFromIntersect();

    /// <summary>All balls have stopped: the table should apply the rules for the shot.</summary>
    void HandleStopMoving();

    void HandleUpdateCue(int turn);

    void HandleUpdateEnglish(int turn);

    /// <summary><paramref name="turn"/> must choose a group.</summary>
    void OnChooseGroup(int turn);

    void LogState(string message);

    /// <summary>The game is over; <paramref name="result"/> is a per-seat <see cref="ByteArrayData"/>.</summary>
    void OnGameOver(IWireSerializable result);

    /// <summary>A ball was placed (ball in hand).</summary>
    void OnBallPlaced(PoolBall ball);

    /// <summary>The game state was (re)loaded or set up.</summary>
    void OnStateLoaded();

    /// <summary>A new game started.</summary>
    void OnGameStarted();

    /// <summary>A pocket was called.</summary>
    void OnPocketSelected(int pocket);

    /// <summary>The training table was reset.</summary>
    void OnTableReset();

    /// <summary>Display name of a seat (null if empty).</summary>
    string? GetSeatName(int seat);

    /// <summary><paramref name="turn"/> struck the ball.</summary>
    void OnStrike(int turn);

    /// <summary>It is <paramref name="turn"/>'s shot; <paramref name="ballInHand"/> is the aim-state-init flag.</summary>
    void OnTurnChanged(int turn, bool ballInHand);
}
