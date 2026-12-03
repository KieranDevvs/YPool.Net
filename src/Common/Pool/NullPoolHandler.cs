using YPool.Common.Numerics;
using YPool.Common.Protocol.Wire;

namespace YPool.Common.Pool;

/// <summary>Handler that ignores every callback (what the original server's stub implementations amounted to).</summary>
public class NullPoolHandler : IPoolHandler
{
    public virtual void HandleStart() { }

    public virtual void HandleStartTick(int time) { }

    public virtual void HandleStop(IWireSerializable? data) { }

    public virtual void HandleStopTick() { }

    public virtual void HandleUpdateStatus(bool allSeatsStarted) { }

    public virtual void OnTurnTimeElapsed() { }

    public virtual void OnGroupsAssigned(BallGroup group0) { }

    public virtual void HandleCollision(CollisionKind kind) { }

    public virtual void HandleFirstContact(PoolBall ball) { }

    public virtual void HandleIterate() { }

    public virtual void HandleSetPosition(int index, BallPositionKind kind, Fixed x, Fixed y, YIVector? roll, Vel? spin) { }

    public virtual void HandleShiftFromIntersect() { }

    public virtual void HandleStopMoving() { }

    public virtual void HandleUpdateCue(int turn) { }

    public virtual void HandleUpdateEnglish(int turn) { }

    public virtual void OnChooseGroup(int turn) { }

    public virtual void LogState(string message) { }

    public virtual void OnGameOver(IWireSerializable result) { }

    public virtual void OnBallPlaced(PoolBall ball) { }

    public virtual void OnStateLoaded() { }

    public virtual void OnGameStarted() { }

    public virtual void OnPocketSelected(int pocket) { }

    public virtual void OnTableReset() { }

    public virtual string? GetSeatName(int seat) => null;

    public virtual void OnStrike(int turn) { }

    public virtual void OnTurnChanged(int turn, bool ballInHand) { }
}
