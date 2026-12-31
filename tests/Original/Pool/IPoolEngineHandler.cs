namespace YPool.Original.Pool;

public interface IPoolEngineHandler
{
    void HandleBallCollision(PoolBall ball, PoolBall other);

    void HandleIterate();

    void HandlePocket(PoolBall ball);

    void HandleShiftFromIntersect();

    void HandleSideCollision(PoolBall ball);

    void HandleStop();
}
