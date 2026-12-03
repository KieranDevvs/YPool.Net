namespace YPool.Server.Rooms;

/// <summary>Work posted to the game thread without a closure (<see cref="IGameScheduler.Post(IGameWork, int, object)"/>).</summary>
public interface IGameWork
{
    void Run(int argument, object? state);
}
