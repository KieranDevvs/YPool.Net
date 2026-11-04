using YPool.Common.Protocol.Wire;

namespace YPool.Common.Games;

/// <summary>Port of <c>common.yutils.GameHandler</c>: callbacks from a game to its table.</summary>
public interface IGameHandler
{
    void HandleStart();

    void HandleStartTick(int time);

    void HandleStop(IWireSerializable? data);

    void HandleStopTick();

    void HandleUpdateStatus(bool allSeatsStarted);
}
