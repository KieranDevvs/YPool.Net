namespace YPool.Server.Rooms;

/// <summary>Something with output to send once the game loop has finished its current burst of work.</summary>
public interface IGameFlush
{
    void Flush();
}
